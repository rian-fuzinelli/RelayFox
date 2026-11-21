using RelayFox.Api.Shared.Results;

namespace RelayFox.UnitTests.Shared;

public sealed class ResultTests
{
    private static readonly Error SampleError = Error.NotFound("sample.not_found", "Not found.");

    [Fact]
    public void Success_has_no_error()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_carries_error()
    {
        Result result = SampleError;

        Assert.True(result.IsFailure);
        Assert.Equal(SampleError, result.Error);
    }

    [Fact]
    public void Generic_success_exposes_value()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Generic_failure_throws_when_value_is_read()
    {
        Result<int> result = SampleError;

        Assert.True(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Gone)]
    [InlineData(ErrorType.PayloadTooLarge)]
    [InlineData(ErrorType.Failure)]
    public void Error_factories_set_type(ErrorType type)
    {
        var error = type switch
        {
            ErrorType.Validation => Error.Validation("c", "d"),
            ErrorType.NotFound => Error.NotFound("c", "d"),
            ErrorType.Conflict => Error.Conflict("c", "d"),
            ErrorType.Gone => Error.Gone("c", "d"),
            ErrorType.PayloadTooLarge => Error.PayloadTooLarge("c", "d"),
            _ => Error.Failure("c", "d"),
        };

        Assert.Equal(type, error.Type);
    }
}
