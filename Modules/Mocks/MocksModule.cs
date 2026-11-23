using RelayFox.Api.Modules.Mocks.Features;
using RelayFox.Api.Modules.Mocks.Runtime;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Mocks;

public static class MocksModule
{
    private static readonly string[] PublicMethods =
        [HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete, HttpMethods.Head, HttpMethods.Options];

    public static IServiceCollection AddMocksModule(this IServiceCollection services)
    {
        services.AddScoped<RelayFox.Api.Shared.Retention.IRetentionTask, RelayFox.Api.Modules.Mocks.Persistence.MocksRetentionTask>();
        services.AddMemoryCache();
        services.AddOptions<MocksOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.PublicBaseUrl = configuration[$"{MocksOptions.SectionName}:PublicBaseUrl"]
                ?? configuration["Webhooks:PublicBaseUrl"]
                ?? options.PublicBaseUrl;
            options.MaxBodyBytes = configuration.GetValue<int?>($"{MocksOptions.SectionName}:MaxBodyBytes")
                ?? configuration.GetValue<int?>("Webhooks:MaxBodyBytes")
                ?? MocksOptions.DefaultMaxBodyBytes;
        });
        services.AddScoped<MocksHandler>();
        services.AddScoped<CompiledRuleCache>();
        services.AddScoped<MockRequestHandler>();
        return services;
    }

    public static IEndpointRouteBuilder MapMocksModule(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapMethods("/mock/{token}/{**path}", PublicMethods, async (string token, HttpContext context, MockRequestHandler handler) =>
            {
                await handler.HandleAsync(context, token);
                return Results.Empty;
            })
            .WithName("MockEndpoint").WithTags("Mocks").AllowAnonymous().DisableAntiforgery().ExcludeFromDescription();

        var mocks = endpoints.MapGroup("/api/workspaces/{token}/mocks").WithTags("Mocks");

        mocks.MapPost("/", async (string token, MockServerBody body, MocksHandler handler, CancellationToken ct) =>
                (await handler.CreateAsync(token, body, ct)).Match(m => TypedResults.Created($"/api/workspaces/{token}/mocks/{m.Id}", m)))
            .WithName("CreateMockServer").WithValidation<MockServerBody>()
            .Produces<MockServerResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);

        mocks.MapGet("/", async (string token, MocksHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListMockServers").Produces<MockServerList>();

        mocks.MapGet("/{id:guid}", async (string token, Guid id, MocksHandler handler, CancellationToken ct) =>
                (await handler.GetAsync(token, id, ct)).Match(m => TypedResults.Ok(m)))
            .WithName("GetMockServer").Produces<MockServerResponse>();

        mocks.MapPut("/{id:guid}", async (string token, Guid id, MockServerBody body, MocksHandler handler, CancellationToken ct) =>
                (await handler.UpdateAsync(token, id, body, ct)).Match(m => TypedResults.Ok(m)))
            .WithName("UpdateMockServer").WithValidation<MockServerBody>()
            .Produces<MockServerResponse>().ProducesProblem(StatusCodes.Status409Conflict);

        mocks.MapDelete("/{id:guid}", async (string token, Guid id, MocksHandler handler, CancellationToken ct) =>
                (await handler.DeleteAsync(token, id, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteMockServer").Produces(StatusCodes.Status204NoContent);

        var rules = mocks.MapGroup("/{id:guid}/rules");

        rules.MapPost("/", async (string token, Guid id, RuleBody body, MocksHandler handler, CancellationToken ct) =>
                (await handler.CreateRuleAsync(token, id, body, ct)).Match(r => TypedResults.Created($"/api/workspaces/{token}/mocks/{id}/rules/{r.Id}", r)))
            .WithName("CreateMockRule").WithValidation<RuleBody>()
            .Produces<RuleResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status400BadRequest);

        rules.MapGet("/", async (string token, Guid id, MocksHandler handler, CancellationToken ct) =>
                (await handler.ListRulesAsync(token, id, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListMockRules").Produces<RuleList>();

        rules.MapGet("/{ruleId:guid}", async (string token, Guid id, Guid ruleId, MocksHandler handler, CancellationToken ct) =>
                (await handler.GetRuleAsync(token, id, ruleId, ct)).Match(r => TypedResults.Ok(r)))
            .WithName("GetMockRule").Produces<RuleResponse>();

        rules.MapPut("/{ruleId:guid}", async (string token, Guid id, Guid ruleId, RuleBody body, MocksHandler handler, CancellationToken ct) =>
                (await handler.UpdateRuleAsync(token, id, ruleId, body, ct)).Match(r => TypedResults.Ok(r)))
            .WithName("UpdateMockRule").WithValidation<RuleBody>()
            .Produces<RuleResponse>().ProducesProblem(StatusCodes.Status400BadRequest);

        rules.MapDelete("/{ruleId:guid}", async (string token, Guid id, Guid ruleId, MocksHandler handler, CancellationToken ct) =>
                (await handler.DeleteRuleAsync(token, id, ruleId, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("DeleteMockRule").Produces(StatusCodes.Status204NoContent);

        var calls = mocks.MapGroup("/{id:guid}/calls");

        calls.MapGet("/", async (string token, Guid id, [AsParameters] PageQuery query, MocksHandler handler, CancellationToken ct) =>
                (await handler.ListCallsAsync(token, id, query, ct)).Match(page => TypedResults.Ok(page)))
            .WithName("ListMockCalls").WithValidation<PageQuery>().Produces<Page<CallSummary>>();

        calls.MapGet("/{callId:guid}", async (string token, Guid id, Guid callId, MocksHandler handler, CancellationToken ct) =>
                (await handler.GetCallAsync(token, id, callId, ct)).Match(c => TypedResults.Ok(c)))
            .WithName("GetMockCall").Produces<CallDetail>();

        mocks.ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }
}
