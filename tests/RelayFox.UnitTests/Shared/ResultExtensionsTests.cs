using Microsoft.AspNetCore.Http.HttpResults;
using RelayFox.Api.Shared.Results;

namespace RelayFox.UnitTests.Shared;

public sealed class ResultExtensionsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.Forbidden, 403)]
    [InlineData(ErrorType.Gone, 410)]
    [InlineData(ErrorType.PayloadTooLarge, 413)]
    [InlineData(ErrorType.Failure, 500)]
    public void ToProblem_maps_error_type_to_status(ErrorType type, int expectedStatus)
    {
        var error = new Error("module.code", "Description.", type);

        var problem = Assert.IsType<ProblemHttpResult>(error.ToProblem());

        Assert.Equal(expectedStatus, problem.StatusCode);
        Assert.Equal("Description.", problem.ProblemDetails.Detail);
        Assert.Equal("module.code", problem.ProblemDetails.Extensions["code"]);
    }

    [Fact]
    public void Match_returns_success_result_when_successful()
    {
        Result<int> result = 7;

        var http = result.Match(value => TypedResults.Ok(value));

        Assert.Equal(7, Assert.IsType<Ok<int>>(http).Value);
    }

    [Fact]
    public void Match_returns_problem_when_failed()
    {
        Result<int> result = Error.Gone("x.gone", "Gone.");

        var http = result.Match(value => TypedResults.Ok(value));

        Assert.Equal(410, Assert.IsType<ProblemHttpResult>(http).StatusCode);
    }

    [Fact]
    public void ToProblem_includes_metadata_as_extensions()
    {
        var error = Error.Validation("module.missing", "Missing.").WithMetadata("missing", new[] { "a", "b" });

        var problem = Assert.IsType<ProblemHttpResult>(error.ToProblem());

        Assert.Equal("module.missing", problem.ProblemDetails.Extensions["code"]);
        Assert.Equal(new[] { "a", "b" }, problem.ProblemDetails.Extensions["missing"]);
    }

    [Fact]
    public void Error_without_metadata_has_only_code_extension()
    {
        var problem = Assert.IsType<ProblemHttpResult>(Error.NotFound("x.y", "z").ToProblem());

        Assert.Equal(["code"], problem.ProblemDetails.Extensions.Keys);
    }
}
