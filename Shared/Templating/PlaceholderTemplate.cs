using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace RelayFox.Api.Shared.Templating;

public sealed record TemplateValue(string Value, bool Secret);

public sealed record TemplateRender(string Real, string Masked, IReadOnlySet<string> Used, IReadOnlySet<string> Missing);

public sealed partial class PlaceholderTemplate
{
    public const string MaskedValue = "***";

    private const int MaxCachedTemplates = 4096;
    private static readonly ConcurrentDictionary<string, PlaceholderTemplate> Cache = new(StringComparer.Ordinal);

    private readonly IReadOnlyList<Segment> _segments;

    private PlaceholderTemplate(IReadOnlyList<Segment> segments) => _segments = segments;

    public bool HasPlaceholders => _segments.Any(segment => segment.VariableName is not null);

    public static PlaceholderTemplate Parse(string text)
    {
        if (Cache.Count >= MaxCachedTemplates)
        {
            Cache.Clear();
        }

        return Cache.GetOrAdd(text, static value => new PlaceholderTemplate(Tokenize(value)));
    }

    public TemplateRender Render(Func<string, TemplateValue?> lookup)
    {
        var real = new StringBuilder();
        var masked = new StringBuilder();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var segment in _segments)
        {
            if (segment.VariableName is null)
            {
                real.Append(segment.Text);
                masked.Append(segment.Text);
                continue;
            }

            var value = lookup(segment.VariableName);
            if (value is null)
            {
                missing.Add(segment.VariableName);
                real.Append(segment.Text);
                masked.Append(segment.Text);
                continue;
            }

            used.Add(segment.VariableName);
            real.Append(value.Value);
            masked.Append(value.Secret ? MaskedValue : value.Value);
        }

        return new TemplateRender(real.ToString(), masked.ToString(), used, missing);
    }

    private static List<Segment> Tokenize(string text)
    {
        var segments = new List<Segment>();
        var literal = new StringBuilder();
        var index = 0;

        while (index < text.Length)
        {
            if (text[index] == '\\' && StartsWithBraces(text, index + 1))
            {
                literal.Append("{{");
                index += 3;
                continue;
            }

            if (StartsWithBraces(text, index) && TryReadPlaceholder(text, index, out var name, out var length))
            {
                Flush(literal, segments);
                segments.Add(new Segment(text.Substring(index, length), name));
                index += length;
                continue;
            }

            literal.Append(text[index]);
            index++;
        }

        Flush(literal, segments);
        return segments;
    }

    private static bool TryReadPlaceholder(string text, int start, out string name, out int length)
    {
        name = string.Empty;
        length = 0;
        var close = text.IndexOf("}}", start + 2, StringComparison.Ordinal);
        if (close < 0)
        {
            return false;
        }

        var inner = text[(start + 2)..close].Trim(' ');
        if (!PlaceholderName().IsMatch(inner))
        {
            return false;
        }

        name = inner;
        length = close + 2 - start;
        return true;
    }

    private static bool StartsWithBraces(string text, int index) =>
        index + 1 < text.Length && text[index] == '{' && text[index + 1] == '{';

    private static void Flush(StringBuilder literal, List<Segment> segments)
    {
        if (literal.Length > 0)
        {
            segments.Add(new Segment(literal.ToString(), VariableName: null));
            literal.Clear();
        }
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_.-]{0,99}$")]
    public static partial Regex VariableName();

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_.-]{0,99}(\.\*)?$")]
    private static partial Regex PlaceholderName();

    private sealed record Segment(string Text, string? VariableName);
}
