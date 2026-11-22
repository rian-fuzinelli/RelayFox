using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Mocks.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Mocks.Persistence;

internal static class MocksSchema
{
    public const string Name = "mocks";
}

internal sealed class MockServerConfiguration : IEntityTypeConfiguration<MockServer>
{
    public void Configure(EntityTypeBuilder<MockServer> builder)
    {
        builder.ToTable("mock_servers", MocksSchema.Name);
        builder.HasKey(server => server.Id);
        builder.Property(server => server.Id).ValueGeneratedNever();
        builder.Property(server => server.Name).HasMaxLength(MockServer.MaxNameLength).IsRequired();
        builder.Property(server => server.NormalizedName).HasMaxLength(MockServer.MaxNameLength).IsRequired();
        builder.Property(server => server.Token).HasMaxLength(64).IsRequired();
        builder.Property(server => server.EnvironmentName).HasMaxLength(100);
        builder.HasIndex(server => server.Token).IsUnique();
        builder.HasIndex(server => new { server.WorkspaceId, server.NormalizedName }).IsUnique();
    }
}

internal sealed class MockRuleConfiguration : IEntityTypeConfiguration<MockRule>
{
    public void Configure(EntityTypeBuilder<MockRule> builder)
    {
        builder.ToTable("mock_rules", MocksSchema.Name);
        builder.HasKey(rule => rule.Id);
        builder.Property(rule => rule.Id).ValueGeneratedNever();
        builder.HasOne<MockServer>().WithMany().HasForeignKey(rule => rule.MockServerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(rule => new { rule.MockServerId, rule.Priority });

        builder.Property(rule => rule.Name).HasMaxLength(MockRule.MaxNameLength).IsRequired();
        builder.Property(rule => rule.Method).HasMaxLength(16).IsRequired();
        builder.Property(rule => rule.PathPattern).HasMaxLength(RoutePattern.MaxLength).IsRequired();
        builder.Property(rule => rule.Conditions).HasJsonConversion();
        builder.Property(rule => rule.Response).HasJsonConversion();
    }
}

internal sealed class MockCallConfiguration : IEntityTypeConfiguration<MockCall>
{
    public void Configure(EntityTypeBuilder<MockCall> builder)
    {
        builder.ToTable("mock_calls", MocksSchema.Name);
        builder.HasKey(call => call.Id);
        builder.Property(call => call.Id).ValueGeneratedNever();
        builder.HasOne<MockServer>().WithMany().HasForeignKey(call => call.MockServerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(call => new { call.MockServerId, call.ReceivedAt, call.Id }).IsDescending(false, true, true);
        builder.HasIndex(call => call.ReceivedAt);

        builder.Property(call => call.Method).HasMaxLength(16).IsRequired();
        builder.Property(call => call.Path).HasMaxLength(2048).IsRequired();
        builder.Property(call => call.QueryString).HasMaxLength(4096).IsRequired();
        builder.Property(call => call.SourceIp).HasMaxLength(45);
        builder.Property(call => call.ContentType).HasMaxLength(256);
        builder.Property(call => call.Body).HasColumnType("bytea").IsRequired();
        builder.Property(call => call.Query).HasJsonConversion();
        builder.Property(call => call.Headers).HasJsonConversion();
        builder.Property(call => call.Metadata).HasJsonConversion();

        builder.Property(call => call.Outcome).HasConversion<string>().HasMaxLength(24);
        builder.Property(call => call.RuleName).HasMaxLength(MockRule.MaxNameLength);
        builder.Property(call => call.ResponseHeaders).HasJsonConversion();
        builder.Property(call => call.ResponseBody).HasColumnType("bytea").IsRequired();
        builder.Property(call => call.ResponseContentType).HasMaxLength(256);
        builder.Property(call => call.MissingVariables).HasJsonConversion();
        builder.Property(call => call.Notes).HasMaxLength(MockCall.MaxNotesLength);
    }
}
