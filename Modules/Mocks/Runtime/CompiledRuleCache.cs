using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Mocks.Runtime;

public sealed class CompiledRuleCache(IMemoryCache cache, RelayFoxDbContext db)
{
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromMinutes(10);

    public static string KeyFor(Guid mockServerId, int rulesVersion) => $"mock-rules:{mockServerId}:{rulesVersion}";

    public async Task<IReadOnlyList<CompiledRule>> GetAsync(Guid mockServerId, int rulesVersion, CancellationToken cancellationToken)
    {
        var key = KeyFor(mockServerId, rulesVersion);
        if (cache.TryGetValue(key, out IReadOnlyList<CompiledRule>? cached) && cached is not null)
        {
            return cached;
        }

        var rules = await db.Set<MockRule>().AsNoTracking()
            .Where(rule => rule.MockServerId == mockServerId && rule.Enabled)
            .ToListAsync(cancellationToken);
        IReadOnlyList<CompiledRule> compiled = rules.Select(CompiledRule.From).OfType<CompiledRule>().ToList();

        cache.Set(key, compiled, new MemoryCacheEntryOptions { SlidingExpiration = SlidingExpiration });
        return compiled;
    }
}
