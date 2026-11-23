namespace RelayFox.Api.Shared.Results;

public sealed record Error(string Code, string Description, ErrorType Type, IReadOnlyDictionary<string, object?>? Metadata = null)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);

    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);

    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);

    public static Error Gone(string code, string description) => new(code, description, ErrorType.Gone);

    public static Error PayloadTooLarge(string code, string description) => new(code, description, ErrorType.PayloadTooLarge);

    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);

    public Error WithMetadata(string key, object? value) =>
        this with { Metadata = new Dictionary<string, object?>(Metadata ?? new Dictionary<string, object?>()) { [key] = value } };
}
