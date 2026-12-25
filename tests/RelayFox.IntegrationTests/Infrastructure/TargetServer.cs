using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace RelayFox.IntegrationTests.Infrastructure;

public sealed record EchoResponse(string Method, string Path, string Query, Dictionary<string, string[]> Headers, string BodyBase64, string? ContentType);

public sealed class TargetServer : IAsyncLifetime
{
    private WebApplication? _app;

    public Uri BaseAddress { get; private set; } = null!;

    private int _echoHits;

    public SemaphoreSlim DelayEntered { get; } = new(0);

    public int EchoHits => Volatile.Read(ref _echoHits);

    public string Url(string pathAndQuery) => new Uri(BaseAddress, pathAndQuery).AbsoluteUri;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        _app = builder.Build();
        MapEndpoints(_app);
        await _app.StartAsync();

        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        BaseAddress = new Uri(address);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private void MapEndpoints(WebApplication app)
    {
        app.Map("/echo/{**rest}", async (HttpContext context) =>
        {
            Interlocked.Increment(ref _echoHits);
            using var buffer = new MemoryStream();
            await context.Request.Body.CopyToAsync(buffer, context.RequestAborted);
            return Results.Json(new EchoResponse(
                context.Request.Method,
                context.Request.Path.Value ?? string.Empty,
                context.Request.QueryString.Value ?? string.Empty,
                context.Request.Headers.ToDictionary(pair => pair.Key, pair => pair.Value.Select(value => value ?? string.Empty).ToArray()),
                Convert.ToBase64String(buffer.ToArray()),
                context.Request.ContentType));
        });

        app.Map("/status/{code:int}", (int code) =>
            code == StatusCodes.Status204NoContent ? Results.StatusCode(code) : Results.Text($"status {code}", statusCode: code));

        app.Map("/delay/{ms:int}", async (int ms, CancellationToken cancellationToken) =>
        {
            DelayEntered.Release();
            await Task.Delay(ms, cancellationToken);
            return Results.Text("late");
        });

        app.Map("/redirect", (HttpContext context, string to, int? status) =>
        {
            context.Response.StatusCode = status ?? StatusCodes.Status302Found;
            context.Response.Headers.Location = to;
            return Task.CompletedTask;
        });

        app.Map("/chain/{remaining:int}", (HttpContext context, int remaining) =>
        {
            if (remaining == 0)
            {
                return context.Response.WriteAsync("end of chain");
            }

            context.Response.StatusCode = StatusCodes.Status302Found;
            context.Response.Headers.Location = $"/chain/{remaining - 1}";
            return Task.CompletedTask;
        });

        app.MapGet("/bytes/{count:int}", (int count) =>
            Results.Bytes(Enumerable.Repeat((byte)'a', count).ToArray(), "application/octet-stream"));

        app.MapGet("/corrupt-gzip", (HttpContext context) =>
        {
            context.Response.Headers.ContentEncoding = "gzip";
            return context.Response.WriteAsync("this is not gzip");
        });

        app.MapGet("/cut-off", async (HttpContext context) =>
        {
            context.Response.ContentLength = 1_000;
            await context.Response.WriteAsync("partial");
            await context.Response.Body.FlushAsync();
            context.Abort();
        });

        app.MapGet("/gzip", async (HttpContext context) =>
        {
            using var compressed = new MemoryStream();
            await using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                await gzip.WriteAsync(Encoding.UTF8.GetBytes("hello gzip"));
            }

            context.Response.ContentType = "text/plain";
            context.Response.Headers.ContentEncoding = "gzip";
            await context.Response.Body.WriteAsync(compressed.ToArray());
        });
    }
}
