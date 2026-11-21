using System.Text;
using System.Text.Json;

namespace RelayFox.Api.Shared.Http;

public static class BodyRenderer
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static string? Render(BodyFormat format, byte[] body) => format switch
    {
        BodyFormat.Binary => null,
        BodyFormat.Empty => string.Empty,
        BodyFormat.Json => IndentJson(body),
        _ => Encoding.UTF8.GetString(body),
    };

    private static string IndentJson(byte[] body)
    {
        using var document = JsonDocument.Parse(body);
        return JsonSerializer.Serialize(document.RootElement, Indented);
    }
}
