using System.Text.RegularExpressions;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Mocks.Domain;

public sealed record RouteMatch(IReadOnlyDictionary<string, string> Parameters, string? Wildcard);

public sealed partial class RoutePattern
{
    public const int MaxLength = 2048;

    private readonly IReadOnlyList<PatternSegment> _segments;

    private RoutePattern(string text, IReadOnlyList<PatternSegment> segments, bool hasWildcard)
    {
        Text = text;
        _segments = segments;
        HasWildcard = hasWildcard;
        LiteralCount = segments.Count(segment => segment.Kind == SegmentKind.Literal);
    }

    public string Text { get; }

    public bool HasWildcard { get; }

    public int LiteralCount { get; }

    public static Result<RoutePattern> Parse(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern) || pattern.Length > MaxLength || !pattern.StartsWith('/'))
        {
            return MockErrors.InvalidPattern(pattern, "it must start with '/' and have at most 2048 characters.");
        }

        var raw = SplitPath(pattern);
        var segments = new List<PatternSegment>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var hasWildcard = false;

        for (var index = 0; index < raw.Count; index++)
        {
            var text = raw[index];
            if (text == "*")
            {
                if (index != raw.Count - 1)
                {
                    return MockErrors.InvalidPattern(pattern, "'*' is only allowed as the last segment.");
                }

                hasWildcard = true;
                continue;
            }

            if (text.StartsWith('{') && text.EndsWith('}'))
            {
                var name = text[1..^1];
                if (!ParameterName().IsMatch(name))
                {
                    return MockErrors.InvalidPattern(pattern, $"'{text}' is not a valid parameter.");
                }

                if (!names.Add(name))
                {
                    return MockErrors.InvalidPattern(pattern, $"the parameter '{name}' is repeated.");
                }

                segments.Add(new PatternSegment(SegmentKind.Parameter, name));
                continue;
            }

            if (text.Contains('{') || text.Contains('}') || text.Contains('*'))
            {
                return MockErrors.InvalidPattern(pattern, $"the segment '{text}' mixes literal text with '{{', '}}' or '*'.");
            }

            segments.Add(new PatternSegment(SegmentKind.Literal, text));
        }

        return new RoutePattern(pattern, segments, hasWildcard);
    }

    /// <summary>Splits a path into segments, ignoring empty ones (so a trailing slash does not matter).</summary>
    public static List<string> SplitPath(string path) =>
        path.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();

    public RouteMatch? Match(IReadOnlyList<string> path)
    {
        if (HasWildcard ? path.Count < _segments.Count : path.Count != _segments.Count)
        {
            return null;
        }

        var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < _segments.Count; index++)
        {
            var segment = _segments[index];
            if (segment.Kind == SegmentKind.Literal)
            {
                if (!string.Equals(segment.Value, path[index], StringComparison.Ordinal))
                {
                    return null;
                }

                continue;
            }

            parameters[segment.Value] = path[index];
        }

        var wildcard = HasWildcard ? string.Join('/', path.Skip(_segments.Count)) : null;
        return new RouteMatch(parameters, wildcard);
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,63}$")]
    private static partial Regex ParameterName();

    private enum SegmentKind
    {
        Literal,
        Parameter,
    }

    private sealed record PatternSegment(SegmentKind Kind, string Value);
}
