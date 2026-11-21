using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.UnitTests.Shared;

public sealed class ValidationFilterTests
{
    private sealed record SampleRequest(int Value);

    private sealed class SampleValidator : AbstractValidator<SampleRequest>
    {
        public SampleValidator() => RuleFor(r => r.Value).GreaterThan(0);
    }

    private static readonly ValidationFilter<SampleRequest> Filter = new(new SampleValidator());

    private static EndpointFilterInvocationContext ContextWith(params object?[] arguments) =>
        new DefaultEndpointFilterInvocationContext(new DefaultHttpContext(), arguments);

    [Fact]
    public async Task Invalid_request_short_circuits_with_validation_problem()
    {
        var nextCalled = false;

        var result = await Filter.InvokeAsync(ContextWith(new SampleRequest(0)), _ =>
        {
            nextCalled = true;
            return ValueTask.FromResult<object?>(null);
        });

        Assert.False(nextCalled);
        var problem = Assert.IsType<ValidationProblem>(result);
        Assert.Contains("Value", problem.ProblemDetails.Errors.Keys);
    }

    [Fact]
    public async Task Valid_request_calls_next()
    {
        var result = await Filter.InvokeAsync(ContextWith(new SampleRequest(1)), _ => ValueTask.FromResult<object?>("next"));

        Assert.Equal("next", result);
    }

    [Fact]
    public async Task Missing_argument_calls_next()
    {
        var result = await Filter.InvokeAsync(ContextWith("other"), _ => ValueTask.FromResult<object?>("next"));

        Assert.Equal("next", result);
    }
}
