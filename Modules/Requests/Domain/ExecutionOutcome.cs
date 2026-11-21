namespace RelayFox.Api.Modules.Requests.Domain;

public enum ExecutionOutcome
{
    Success,
    Timeout,
    Dns,
    ConnectionRefused,
    Tls,
    BlockedDestination,
    TooManyRedirects,
    Network,
}

public static class ExecutionOutcomeWire
{
    private static readonly Dictionary<ExecutionOutcome, string> ToWireMap = new()
    {
        [ExecutionOutcome.Success] = "success",
        [ExecutionOutcome.Timeout] = "timeout",
        [ExecutionOutcome.Dns] = "dns",
        [ExecutionOutcome.ConnectionRefused] = "connection_refused",
        [ExecutionOutcome.Tls] = "tls",
        [ExecutionOutcome.BlockedDestination] = "blocked_destination",
        [ExecutionOutcome.TooManyRedirects] = "too_many_redirects",
        [ExecutionOutcome.Network] = "network",
    };

    private static readonly Dictionary<string, ExecutionOutcome> FromWireMap =
        ToWireMap.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public static string ToWire(this ExecutionOutcome outcome) => ToWireMap[outcome];

    public static ExecutionOutcome Parse(string wire) => FromWireMap[wire];
}
