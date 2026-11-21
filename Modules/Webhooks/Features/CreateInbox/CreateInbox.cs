using FluentValidation;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Modules.Webhooks.Options;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.CreateInbox;

public sealed record CreateInboxRequest(int? TtlMinutes);

public sealed record CreateInboxResponse(string Token, string Url, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed class CreateInboxValidator : AbstractValidator<CreateInboxRequest>
{
    public const int MinTtlMinutes = 5;

    public CreateInboxValidator(IOptions<WebhookInboxOptions> options) =>
        RuleFor(request => request.TtlMinutes)
            .InclusiveBetween(MinTtlMinutes, options.Value.MaxTtlMinutes)
            .When(request => request.TtlMinutes.HasValue);
}

public sealed class CreateInboxHandler(RelayFoxDbContext db, TimeProvider timeProvider, IOptions<WebhookInboxOptions> options)
{
    public async Task<Result<CreateInboxResponse>> HandleAsync(CreateInboxRequest? request, CancellationToken cancellationToken)
    {
        var ttlMinutes = request?.TtlMinutes ?? options.Value.DefaultTtlMinutes;
        var inbox = Inbox.Create(TimeSpan.FromMinutes(ttlMinutes), timeProvider);

        db.Add(inbox);
        await db.SaveChangesAsync(cancellationToken);

        return new CreateInboxResponse(inbox.Token.Value, InboxUrl.For(options.Value, inbox.Token), inbox.CreatedAt, inbox.ExpiresAt);
    }
}

internal static class InboxUrl
{
    public static string For(WebhookInboxOptions options, InboxToken token) =>
        $"{options.PublicBaseUrl.TrimEnd('/')}/in/{token.Value}";
}
