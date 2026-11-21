using Microsoft.Extensions.Primitives;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.CaptureWebhook;

internal static class RawRequestReader
{
    private const int BufferSize = 16 * 1024;

    public static async Task<Result<CapturedRequest>> ReadAsync(HttpRequest request, string? subPath, int maxBodyBytes, CancellationToken cancellationToken)
    {
        if (request.ContentLength > maxBodyBytes)
        {
            return WebhookErrors.PayloadTooLarge(maxBodyBytes);
        }

        var body = await ReadBodyAsync(request.Body, maxBodyBytes, cancellationToken);
        if (body is null)
        {
            return WebhookErrors.PayloadTooLarge(maxBodyBytes);
        }

        return new CapturedRequest(
            Method: request.Method,
            Path: "/" + (subPath ?? string.Empty),
            QueryString: request.QueryString.Value ?? string.Empty,
            Query: ToMultiValue(request.Query),
            Headers: ToMultiValue(request.Headers),
            SourceIp: request.HttpContext.Connection.RemoteIpAddress?.ToString(),
            ContentType: request.ContentType,
            Body: body,
            Metadata: new EventMetadata(request.Protocol, request.Scheme, request.Host.Value ?? string.Empty, request.Headers.UserAgent.ToString()));
    }

    private static async Task<byte[]?> ReadBodyAsync(Stream source, int maxBodyBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[BufferSize];
        int read;
        while ((read = await source.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBodyBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static Dictionary<string, string[]> ToMultiValue(IEnumerable<KeyValuePair<string, StringValues>> values) =>
        values.ToDictionary(pair => pair.Key, pair => pair.Value.Select(value => value ?? string.Empty).ToArray(), StringComparer.OrdinalIgnoreCase);
}
