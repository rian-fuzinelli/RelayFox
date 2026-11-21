using System.Text.Json;
using System.Text.Unicode;
using System.Xml;

namespace RelayFox.Api.Shared.Http;

public enum BodyFormat
{
    Empty,
    Json,
    Xml,
    Form,
    Text,
    Binary,
}

public static class BodyFormatDetector
{
    private static readonly string[] BinaryMediaPrefixes =
        ["application/octet-stream", "image/", "audio/", "video/", "application/pdf", "application/zip"];

    public static BodyFormat Detect(string? contentType, byte[] body)
    {
        if (body.Length == 0)
        {
            return BodyFormat.Empty;
        }

        var mediaType = MediaTypeOf(contentType);
        if (!IsText(body) || BinaryMediaPrefixes.Any(prefix => mediaType.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return BodyFormat.Binary;
        }

        if (IsJsonMediaType(mediaType))
        {
            return IsValidJson(body) ? BodyFormat.Json : BodyFormat.Text;
        }

        if (IsXmlMediaType(mediaType))
        {
            return IsValidXml(body) ? BodyFormat.Xml : BodyFormat.Text;
        }

        return mediaType is "application/x-www-form-urlencoded" or "multipart/form-data"
            ? BodyFormat.Form
            : BodyFormat.Text;
    }

    private static string MediaTypeOf(string? contentType) =>
        (contentType ?? string.Empty).Split(';', 2)[0].Trim().ToLowerInvariant();

    private static bool IsText(byte[] body) => Utf8.IsValid(body) && !body.Contains((byte)0);

    private static bool IsJsonMediaType(string mediaType) =>
        mediaType is "application/json" or "text/json" || mediaType.EndsWith("+json", StringComparison.Ordinal);

    private static bool IsXmlMediaType(string mediaType) =>
        mediaType is "application/xml" or "text/xml" || mediaType.EndsWith("+xml", StringComparison.Ordinal);

    private static bool IsValidJson(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsValidXml(byte[] body)
    {
        using var stream = new MemoryStream(body);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        try
        {
            while (reader.Read())
            {
            }

            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
