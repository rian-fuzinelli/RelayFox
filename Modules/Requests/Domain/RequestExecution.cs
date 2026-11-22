namespace RelayFox.Api.Modules.Requests.Domain;

public sealed record ExecutionInput(
    Guid WorkspaceId,
    Guid? SavedRequestId,
    HttpRequestSpec Request,
    DateTimeOffset StartedAt,
    HttpRequestSpec? Template = null,
    string? EnvironmentName = null,
    Guid? CollectionId = null,
    string? CollectionName = null);

public sealed class RequestExecution
{
    private RequestExecution()
    {
        Request = null!;
    }

    public Guid Id { get; private set; }

    public Guid WorkspaceId { get; private set; }

    public Guid? SavedRequestId { get; private set; }

    public HttpRequestSpec Request { get; private set; }

    public HttpRequestSpec? Template { get; private set; }

    public string? EnvironmentName { get; private set; }

    public Guid? CollectionId { get; private set; }

    public string? CollectionName { get; private set; }

    public ExecutionOutcome Outcome { get; private set; }

    public string? ErrorMessage { get; private set; }

    public ResponseSnapshot? Response { get; private set; }

    public List<RedirectHop> Redirects { get; private set; } = [];

    public DateTimeOffset StartedAt { get; private set; }

    public long DurationMs { get; private set; }

    public static RequestExecution Succeeded(
        ExecutionInput input, SensitiveHeaderMasker masker, ResponseSnapshot response, IEnumerable<RedirectHop> redirects, long durationMs) =>
        Build(input, masker, ExecutionOutcome.Success, errorMessage: null, response, redirects, durationMs);

    public static RequestExecution Failed(
        ExecutionInput input, SensitiveHeaderMasker masker, ExecutionOutcome outcome, string errorMessage, IEnumerable<RedirectHop> redirects, long durationMs)
    {
        if (outcome == ExecutionOutcome.Success)
        {
            throw new ArgumentException("A failed execution needs a failure outcome.", nameof(outcome));
        }

        return Build(input, masker, outcome, errorMessage, response: null, redirects, durationMs);
    }

    private static RequestExecution Build(
        ExecutionInput input,
        SensitiveHeaderMasker masker,
        ExecutionOutcome outcome,
        string? errorMessage,
        ResponseSnapshot? response,
        IEnumerable<RedirectHop> redirects,
        long durationMs) => new()
        {
            Id = Guid.CreateVersion7(input.StartedAt),
            WorkspaceId = input.WorkspaceId,
            SavedRequestId = input.SavedRequestId,
            Request = input.Request.WithHeaders(masker.Mask(input.Request.Headers)),
            Template = input.Template is null ? null : input.Template.WithHeaders(masker.Mask(input.Template.Headers)),
            EnvironmentName = input.EnvironmentName,
            CollectionId = input.CollectionId,
            CollectionName = input.CollectionName,
            Outcome = outcome,
            ErrorMessage = errorMessage,
            Response = response,
            Redirects = [.. redirects],
            StartedAt = input.StartedAt,
            DurationMs = durationMs,
        };
}
