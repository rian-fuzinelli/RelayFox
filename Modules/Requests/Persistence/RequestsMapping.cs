using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Persistence;

namespace RelayFox.Api.Modules.Requests.Persistence;

internal static class RequestsMapping
{
    public const string Schema = "requests";

    public static void ConfigureSpec(ComplexPropertyBuilder<HttpRequestSpec> spec)
    {
        spec.Property(s => s.Method).HasMaxLength(16).IsRequired();
        spec.Property(s => s.Url).HasMaxLength(4096).IsRequired();
        spec.Property(s => s.Headers).HasJsonConversion().IsRequired();
        spec.Property(s => s.Query).HasJsonConversion().IsRequired();
        spec.Property(s => s.Body).HasColumnType("bytea").IsRequired();
        spec.Property(s => s.ContentType).HasMaxLength(256);
        spec.Property(s => s.BodyEncoding).HasMaxLength(8).HasDefaultValue(HttpRequestSpec.TextEncoding).IsRequired();
    }

    public static void ConfigureOptionalSpec(ComplexPropertyBuilder<HttpRequestSpec> spec)
    {
        spec.Property(s => s.Method).HasMaxLength(16);
        spec.Property(s => s.Url).HasMaxLength(4096);
        spec.Property(s => s.Headers).HasJsonConversion();
        spec.Property(s => s.Query).HasJsonConversion();
        spec.Property(s => s.Body).HasColumnType("bytea");
        spec.Property(s => s.ContentType).HasMaxLength(256);
        spec.Property(s => s.BodyEncoding).HasMaxLength(8);
    }
}

internal sealed class SavedRequestConfiguration : IEntityTypeConfiguration<SavedRequest>
{
    public void Configure(EntityTypeBuilder<SavedRequest> builder)
    {
        builder.ToTable("saved_requests", RequestsMapping.Schema);
        builder.HasKey(saved => saved.Id);
        builder.Property(saved => saved.Id).ValueGeneratedNever();
        builder.Property(saved => saved.Name).HasMaxLength(SavedRequest.MaxNameLength).IsRequired();
        builder.HasIndex(saved => new { saved.WorkspaceId, saved.Name });
        builder.ComplexProperty(saved => saved.Spec, RequestsMapping.ConfigureSpec);
    }
}

internal sealed class RequestExecutionConfiguration : IEntityTypeConfiguration<RequestExecution>
{
    public void Configure(EntityTypeBuilder<RequestExecution> builder)
    {
        builder.ToTable("request_executions", RequestsMapping.Schema);
        builder.HasKey(execution => execution.Id);
        builder.Property(execution => execution.Id).ValueGeneratedNever();
        builder.HasIndex(execution => new { execution.WorkspaceId, execution.StartedAt, execution.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(execution => execution.StartedAt);

        builder.ComplexProperty(execution => execution.Request, RequestsMapping.ConfigureSpec);
        builder.ComplexProperty(execution => execution.Template, RequestsMapping.ConfigureOptionalSpec);
        builder.Property(execution => execution.EnvironmentName).HasMaxLength(100);
        builder.Property(execution => execution.CollectionName).HasMaxLength(100);
        builder.Property(execution => execution.Outcome)
            .HasConversion(outcome => outcome.ToWire(), wire => ExecutionOutcomeWire.Parse(wire))
            .HasMaxLength(32);
        builder.Property(execution => execution.ErrorMessage).HasMaxLength(1024);
        builder.Property(execution => execution.Redirects).HasJsonConversion().IsRequired();

        builder.ComplexProperty(execution => execution.Response, response =>
        {
            response.Property(r => r.ReasonPhrase).HasMaxLength(256);
            response.Property(r => r.HttpVersion).HasMaxLength(8);
            response.Property(r => r.Headers).HasJsonConversion();
            response.Property(r => r.ContentType).HasMaxLength(256);
            response.Property(r => r.ContentEncoding).HasMaxLength(64);
            response.Property(r => r.Body).HasColumnType("bytea");
            response.Property(r => r.FinalUrl).HasMaxLength(4096);
        });
    }
}
