namespace RelayFox.Api.Modules.Mocks.Domain;

/// <summary>An enabled rule, ready for matching.</summary>
public sealed record CompiledRule(
    Guid Id,
    string Name,
    string Method,
    RoutePattern Pattern,
    MockConditions Conditions,
    MockResponse Response,
    int DelayMs,
    int Priority,
    DateTimeOffset CreatedAt)
{
    public static CompiledRule? From(MockRule rule)
    {
        var pattern = RoutePattern.Parse(rule.PathPattern);
        return rule.Enabled && pattern.IsSuccess
            ? new CompiledRule(rule.Id, rule.Name, rule.Method, pattern.Value, rule.Conditions, rule.Response, rule.DelayMs, rule.Priority, rule.CreatedAt)
            : null;
    }
}

public sealed record IncomingRequest(
    string Method,
    IReadOnlyList<string> Segments,
    IReadOnlyDictionary<string, string[]> Headers,
    IReadOnlyDictionary<string, string[]> Query);

public sealed record RuleMatch(CompiledRule Rule, RouteMatch Route);

public static class RouteMatcher
{
    /// <summary>Picks the most specific matching rule (FR-006), or null when nothing matches.</summary>
    public static RuleMatch? Match(IEnumerable<CompiledRule> rules, IncomingRequest request)
    {
        RuleMatch? best = null;
        foreach (var rule in rules)
        {
            if (!MethodMatches(rule.Method, request.Method) || !ConditionsMatch(rule.Conditions, request))
            {
                continue;
            }

            var route = rule.Pattern.Match(request.Segments);
            if (route is not null && (best is null || Compare(rule, best.Rule) < 0))
            {
                best = new RuleMatch(rule, route);
            }
        }

        return best;
    }

    /// <summary>Negative when <paramref name="left"/> is more specific than <paramref name="right"/>.</summary>
    public static int Compare(CompiledRule left, CompiledRule right)
    {
        int[] keys =
        [
            right.Pattern.LiteralCount.CompareTo(left.Pattern.LiteralCount),
            left.Pattern.HasWildcard.CompareTo(right.Pattern.HasWildcard),
            right.Conditions.Count.CompareTo(left.Conditions.Count),
            IsAny(left).CompareTo(IsAny(right)),
            left.Priority.CompareTo(right.Priority),
            left.CreatedAt.CompareTo(right.CreatedAt),
            left.Id.CompareTo(right.Id),
        ];
        return keys.FirstOrDefault(key => key != 0);
    }

    private static bool IsAny(CompiledRule rule) => rule.Method == MockRule.AnyMethod;

    private static bool MethodMatches(string ruleMethod, string requestMethod) =>
        ruleMethod == MockRule.AnyMethod || string.Equals(ruleMethod, requestMethod, StringComparison.OrdinalIgnoreCase);

    private static bool ConditionsMatch(MockConditions conditions, IncomingRequest request)
    {
        foreach (var (name, expected) in conditions.Headers)
        {
            var values = request.Headers.FirstOrDefault(pair => string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)).Value;
            if (values is null || !values.Any(value => string.Equals(value, expected, StringComparison.Ordinal)))
            {
                return false;
            }
        }

        foreach (var (name, expected) in conditions.Query)
        {
            if (!request.Query.TryGetValue(name, out var values) || values.Length == 0 || !string.Equals(values[0], expected, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
