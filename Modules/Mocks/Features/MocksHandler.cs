using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Modules.Workspaces.Contracts;
using RelayFox.Api.Shared.Pagination;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Mocks.Features;

public sealed class MocksHandler(IWorkspaceAccess workspaces, RelayFoxDbContext db, TimeProvider timeProvider, IOptions<MocksOptions> options)
{
    private const string UniqueViolation = "23505";

    private string BaseUrl => options.Value.PublicBaseUrl;

    public async Task<Result<MockServerResponse>> CreateAsync(string token, MockServerBody body, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var servers = db.Set<MockServer>().Where(s => s.WorkspaceId == workspace.Value.Id);
        if (await servers.CountAsync(cancellationToken) >= MockServer.MaxPerWorkspace)
        {
            return MockErrors.LimitExceeded("mock servers per workspace", MockServer.MaxPerWorkspace);
        }

        var normalized = MockServer.Normalize(body.Name);
        if (await servers.AnyAsync(s => s.NormalizedName == normalized, cancellationToken))
        {
            return MockErrors.NameConflict;
        }

        var server = MockServer.Create(workspace.Value.Id, body.Name, body.Environment, timeProvider);
        db.Add(server);
        return await SaveServerAsync(server, cancellationToken);
    }

    public async Task<Result<MockServerList>> ListAsync(string token, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var workspaceId = workspace.Value.Id;
        var rows = await db.Set<MockServer>()
            .AsNoTracking()
            .Where(s => s.WorkspaceId == workspaceId)
            .OrderBy(s => s.NormalizedName)
            .Select(s => new { s.Id, s.Name, s.Token, s.EnvironmentName, s.UpdatedAt, Rules = db.Set<MockRule>().Count(r => r.MockServerId == s.Id) })
            .ToListAsync(cancellationToken);

        return new MockServerList(rows.Select(r => new MockServerSummary(r.Id, r.Name, MockMapping.UrlFor(BaseUrl, r.Token), r.Rules, r.EnvironmentName, r.UpdatedAt)).ToList());
    }

    public async Task<Result<MockServerResponse>> GetAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var server = await FindAsync(token, id, cancellationToken);
        return server.IsFailure ? server.Error : server.Value.ToResponse(BaseUrl);
    }

    public async Task<Result<MockServerResponse>> UpdateAsync(string token, Guid id, MockServerBody body, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var server = found.Value;
        var normalized = MockServer.Normalize(body.Name);
        if (await db.Set<MockServer>().AnyAsync(s => s.WorkspaceId == server.WorkspaceId && s.NormalizedName == normalized && s.Id != id, cancellationToken))
        {
            return MockErrors.NameConflict;
        }

        server.Update(body.Name, body.Environment, timeProvider);
        return await SaveServerAsync(server, cancellationToken);
    }

    public async Task<Result<bool>> DeleteAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        db.Remove(found.Value);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<Result<RuleResponse>> CreateRuleAsync(string token, Guid id, RuleBody body, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        if (await db.Set<MockRule>().CountAsync(r => r.MockServerId == id, cancellationToken) >= MockServer.MaxRules)
        {
            return MockErrors.LimitExceeded("rules per mock server", MockServer.MaxRules);
        }

        var rule = MockRule.Create(id, body.ToDefinition(), timeProvider);
        if (rule.IsFailure)
        {
            return rule.Error;
        }

        db.Add(rule.Value);
        await SaveRulesAsync(found.Value, cancellationToken);
        return rule.Value.ToResponse();
    }

    public async Task<Result<RuleList>> ListRulesAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var rules = await db.Set<MockRule>().AsNoTracking()
            .Where(r => r.MockServerId == id)
            .OrderBy(r => r.Priority).ThenBy(r => r.CreatedAt).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        return new RuleList(rules.Select(r => r.ToResponse()).ToList());
    }

    public async Task<Result<RuleResponse>> GetRuleAsync(string token, Guid id, Guid ruleId, CancellationToken cancellationToken)
    {
        var rule = await FindRuleAsync(token, id, ruleId, cancellationToken);
        return rule.IsFailure ? rule.Error : rule.Value.Rule.ToResponse();
    }

    public async Task<Result<RuleResponse>> UpdateRuleAsync(string token, Guid id, Guid ruleId, RuleBody body, CancellationToken cancellationToken)
    {
        var found = await FindRuleAsync(token, id, ruleId, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (server, rule) = found.Value;
        var updated = rule.Update(body.ToDefinition(), timeProvider);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await SaveRulesAsync(server, cancellationToken);
        return rule.ToResponse();
    }

    public async Task<Result<bool>> DeleteRuleAsync(string token, Guid id, Guid ruleId, CancellationToken cancellationToken)
    {
        var found = await FindRuleAsync(token, id, ruleId, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        db.Remove(found.Value.Rule);
        await SaveRulesAsync(found.Value.Server, cancellationToken);
        return true;
    }

    public async Task<Result<Page<CallSummary>>> ListCallsAsync(string token, Guid id, PageQuery query, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var limit = query.EffectiveLimit;
        var calls = db.Set<MockCall>().AsNoTracking().Where(c => c.MockServerId == id);
        if (KeysetCursor.TryDecode(query.Cursor, out var cursor))
        {
            calls = calls.Where(c => c.ReceivedAt < cursor.Timestamp || (c.ReceivedAt == cursor.Timestamp && c.Id < cursor.Id));
        }

        var page = await calls
            .OrderByDescending(c => c.ReceivedAt).ThenByDescending(c => c.Id)
            .Take(limit + 1)
            .Select(c => new CallSummary(c.Id, c.ReceivedAt, c.Method, c.Path, c.Outcome, c.RuleId, c.RuleName, c.ResponseStatus, c.DurationMs))
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > limit;
        var items = hasMore ? page[..limit] : page;
        return new Page<CallSummary>(items, hasMore ? new KeysetCursor(items[^1].ReceivedAt, items[^1].Id).Encode() : null);
    }

    public async Task<Result<CallDetail>> GetCallAsync(string token, Guid id, Guid callId, CancellationToken cancellationToken)
    {
        var found = await FindAsync(token, id, cancellationToken);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var call = await db.Set<MockCall>().AsNoTracking().SingleOrDefaultAsync(c => c.Id == callId && c.MockServerId == id, cancellationToken);
        return call is null ? MockErrors.CallNotFound : call.ToDetail();
    }

    private async Task<Result<MockServer>> FindAsync(string token, Guid id, CancellationToken cancellationToken)
    {
        var workspace = await workspaces.ResolveAsync(token, cancellationToken);
        if (workspace.IsFailure)
        {
            return workspace.Error;
        }

        var server = await db.Set<MockServer>().SingleOrDefaultAsync(s => s.Id == id && s.WorkspaceId == workspace.Value.Id, cancellationToken);
        return server is null ? MockErrors.NotFound : server;
    }

    private async Task<Result<(MockServer Server, MockRule Rule)>> FindRuleAsync(string token, Guid id, Guid ruleId, CancellationToken cancellationToken)
    {
        var server = await FindAsync(token, id, cancellationToken);
        if (server.IsFailure)
        {
            return server.Error;
        }

        var rule = await db.Set<MockRule>().SingleOrDefaultAsync(r => r.Id == ruleId && r.MockServerId == id, cancellationToken);
        return rule is null ? MockErrors.RuleNotFound : (server.Value, rule);
    }

    private async Task SaveRulesAsync(MockServer server, CancellationToken cancellationToken)
    {
        server.Touch(timeProvider);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await db.Set<MockServer>()
            .Where(s => s.Id == server.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.RulesVersion, s => s.RulesVersion + 1), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<Result<MockServerResponse>> SaveServerAsync(MockServer server, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return server.ToResponse(BaseUrl);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            return MockErrors.NameConflict;
        }
    }
}
