namespace RelayFox.Api.Shared.Retention;

/// <summary>
/// Purges a single module's expired data. Each module registers one implementation that
/// deletes only rows from its own schema; parents are deleted and children follow by FK cascade.
/// </summary>
public interface IRetentionTask
{
    string Name { get; }

    Task<int> PurgeAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
