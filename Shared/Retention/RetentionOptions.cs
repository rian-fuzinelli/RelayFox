using System.ComponentModel.DataAnnotations;

namespace RelayFox.Api.Shared.Retention;

public sealed class RetentionOptions
{
    public const string SectionName = "Retention";

    public bool Enabled { get; init; } = true;

    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(1);

    [Range(1, 100_000)]
    public int BatchSize { get; init; } = 1_000;

    [Range(1, 3650)]
    public int ExpiredInboxDays { get; init; } = 7;

    [Range(1, 3650)]
    public int ExecutionDays { get; init; } = 30;

    [Range(1, 3650)]
    public int MockCallDays { get; init; } = 30;

    [Range(1, 3650)]
    public int ReplayDays { get; init; } = 30;

    [Range(1, 3650)]
    public int CollectionRunDays { get; init; } = 30;

    [Range(1, 3650)]
    public int TimelineDays { get; init; } = 30;
}
