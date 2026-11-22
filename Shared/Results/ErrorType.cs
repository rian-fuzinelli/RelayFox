namespace RelayFox.Api.Shared.Results;

public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
    Gone,
    PayloadTooLarge,
    Unauthorized,
    Forbidden,
}
