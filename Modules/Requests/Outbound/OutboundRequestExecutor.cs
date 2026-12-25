using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Authentication;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Requests.Domain;

namespace RelayFox.Api.Modules.Requests.Outbound;

public sealed record OutboundResult(
    ExecutionOutcome Outcome,
    string? ErrorMessage,
    ResponseSnapshot? Response,
    IReadOnlyList<RedirectHop> Redirects,
    long DurationMs);

public sealed partial class OutboundRequestExecutor(
    IHttpClientFactory httpClientFactory,
    IOptions<OutboundHttpOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboundRequestExecutor> logger)
{
    public const string ClientName = "RelayFox.Outbound";

    /// <summary>Never sent to another origin: the well-known credentials plus the configured sensitive headers.</summary>
    private readonly HashSet<string> _credentialHeaders =
        new(options.Value.SensitiveHeaders.Concat(["Authorization", "Cookie", "Proxy-Authorization"]), StringComparer.OrdinalIgnoreCase);

    private static readonly int[] RedirectStatuses = [301, 302, 303, 307, 308];

    public async Task<OutboundResult> ExecuteAsync(HttpRequestSpec spec, CancellationToken clientToken)
    {
        var startedAt = timeProvider.GetTimestamp();
        var timeout = TimeSpan.FromMilliseconds(spec.TimeoutMs ?? options.Value.DefaultTimeoutMs);
        using var timeoutSource = new CancellationTokenSource(timeout, timeProvider);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(clientToken, timeoutSource.Token);
        var redirects = new List<RedirectHop>();

        var result = await SendFollowingRedirectsAsync(spec, redirects, timeoutSource, clientToken, linkedSource.Token);
        var duration = (long)timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;
        var final = result with { DurationMs = duration };
        LogExecuted(spec.Method, spec.BuildUri().Host, final.Outcome.ToWire(), final.Response?.StatusCode, duration);
        return final;
    }

    private async Task<OutboundResult> SendFollowingRedirectsAsync(
        HttpRequestSpec spec,
        List<RedirectHop> redirects,
        CancellationTokenSource timeoutSource,
        CancellationToken clientToken,
        CancellationToken token)
    {
        var client = httpClientFactory.CreateClient(ClientName);
        var method = new HttpMethod(spec.Method);
        var uri = spec.BuildUri();
        var body = spec.Body;
        var headers = spec.Headers;

        try
        {
            while (true)
            {
                using var request = BuildMessage(method, uri, headers, body, spec.ContentType);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                var status = (int)response.StatusCode;

                if (!spec.FollowRedirects || !RedirectStatuses.Contains(status) || response.Headers.Location is not { } location)
                {
                    return Succeeded(await ReadSnapshotAsync(response, uri, token), redirects);
                }

                if (redirects.Count >= options.Value.MaxRedirects)
                {
                    return Failed(ExecutionOutcome.TooManyRedirects, $"More than {options.Value.MaxRedirects} redirects.", redirects);
                }

                var next = location.IsAbsoluteUri ? location : new Uri(uri, location);
                redirects.Add(new RedirectHop(status, uri.AbsoluteUri, next.AbsoluteUri));
                if (next.Scheme != Uri.UriSchemeHttp && next.Scheme != Uri.UriSchemeHttps)
                {
                    return Failed(ExecutionOutcome.BlockedDestination, $"Redirect to unsupported scheme '{next.Scheme}'.", redirects);
                }

                if (status == 303 || (status is 301 or 302 && method == HttpMethod.Post))
                {
                    method = HttpMethod.Get;
                    body = [];
                }

                if (!IsSameOrigin(uri, next))
                {
                    headers = headers
                        .Where(pair => !_credentialHeaders.Contains(pair.Key))
                        .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
                }

                uri = next;
            }
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !clientToken.IsCancellationRequested)
        {
            return Failed(ExecutionOutcome.Timeout, $"No complete response within {spec.TimeoutMs ?? options.Value.DefaultTimeoutMs} ms.", redirects);
        }
        catch (HttpRequestException exception)
        {
            return Failed(Classify(exception), exception.GetBaseException().Message, redirects);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // The connection dropped halfway through the body, or the body does not match its Content-Encoding.
            return Failed(ExecutionOutcome.Network, $"The response body could not be read: {exception.GetBaseException().Message}", redirects);
        }
    }

    /// <summary>Scheme, host and port: a redirect from https to http, or to another port, must not carry credentials.</summary>
    private static bool IsSameOrigin(Uri current, Uri next) =>
        Uri.Compare(current, next, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private static HttpRequestMessage BuildMessage(HttpMethod method, Uri uri, Dictionary<string, string[]> headers, byte[] body, string? contentType)
    {
        var request = new HttpRequestMessage(method, uri);
        if (body.Length > 0 || contentType is not null)
        {
            request.Content = new ByteArrayContent(body);
            if (contentType is not null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
            }
        }

        foreach (var (name, values) in headers)
        {
            if (!request.Headers.TryAddWithoutValidation(name, values))
            {
                request.Content ??= new ByteArrayContent([]);
                request.Content.Headers.Remove(name);
                request.Content.Headers.TryAddWithoutValidation(name, values);
            }
        }

        return request;
    }

    private async Task<ResponseSnapshot> ReadSnapshotAsync(HttpResponseMessage response, Uri finalUri, CancellationToken token)
    {
        var contentEncoding = response.Content.Headers.ContentEncoding.LastOrDefault();
        await using var raw = await response.Content.ReadAsStreamAsync(token);
        await using var decoded = Decode(raw, contentEncoding);
        var (body, truncated) = await ReadLimitedAsync(decoded, options.Value.MaxResponseBodyBytes, token);

        return new ResponseSnapshot(
            (int)response.StatusCode,
            response.ReasonPhrase,
            response.Version.ToString(),
            MergeHeaders(response.Headers, response.Content.Headers),
            response.Content.Headers.ContentType?.ToString(),
            contentEncoding,
            body,
            body.Length,
            truncated,
            finalUri.AbsoluteUri);
    }

    private static Stream Decode(Stream raw, string? contentEncoding) => contentEncoding?.ToLowerInvariant() switch
    {
        "gzip" => new GZipStream(raw, CompressionMode.Decompress),
        "deflate" => new ZLibStream(raw, CompressionMode.Decompress),
        "br" => new BrotliStream(raw, CompressionMode.Decompress),
        _ => raw,
    };

    private static async Task<(byte[] Body, bool Truncated)> ReadLimitedAsync(Stream source, int maxBytes, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await source.ReadAsync(chunk, token)) > 0)
        {
            var remaining = maxBytes - (int)buffer.Length;
            if (read > remaining)
            {
                buffer.Write(chunk, 0, remaining);
                return (buffer.ToArray(), true);
            }

            buffer.Write(chunk, 0, read);
        }

        return (buffer.ToArray(), false);
    }

    private static Dictionary<string, string[]> MergeHeaders(HttpResponseHeaders headers, HttpContentHeaders contentHeaders) =>
        headers.Concat(contentHeaders)
            .GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.SelectMany(pair => pair.Value).ToArray(), StringComparer.OrdinalIgnoreCase);

    private static ExecutionOutcome Classify(HttpRequestException exception)
    {
        var chain = Unwrap(exception).ToList();
        if (chain.OfType<BlockedDestinationException>().Any())
        {
            return ExecutionOutcome.BlockedDestination;
        }

        if (chain.OfType<AuthenticationException>().Any() || exception.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return ExecutionOutcome.Tls;
        }

        if (exception.HttpRequestError == HttpRequestError.NameResolutionError)
        {
            return ExecutionOutcome.Dns;
        }

        return chain.OfType<SocketException>().FirstOrDefault()?.SocketErrorCode switch
        {
            SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => ExecutionOutcome.Dns,
            SocketError.ConnectionRefused => ExecutionOutcome.ConnectionRefused,
            _ => ExecutionOutcome.Network,
        };
    }

    private static IEnumerable<Exception> Unwrap(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
    }

    private static OutboundResult Succeeded(ResponseSnapshot response, List<RedirectHop> redirects) =>
        new(ExecutionOutcome.Success, null, response, redirects, 0);

    private static OutboundResult Failed(ExecutionOutcome outcome, string message, List<RedirectHop> redirects) =>
        new(outcome, message, null, redirects, 0);

    [LoggerMessage(Level = LogLevel.Information, Message = "Executed {Method} to {Host}: {Outcome} (status {StatusCode}) in {DurationMs} ms")]
    private partial void LogExecuted(string method, string host, string outcome, int? statusCode, long durationMs);
}
