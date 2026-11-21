using FluentValidation;

namespace RelayFox.Api.Shared.Pagination;

public sealed record PageQuery(string? Cursor, int? Limit)
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    public int EffectiveLimit => Limit ?? DefaultLimit;
}

public sealed class PageQueryValidator : AbstractValidator<PageQuery>
{
    public PageQueryValidator()
    {
        RuleFor(query => query.Limit)
            .InclusiveBetween(1, PageQuery.MaxLimit)
            .When(query => query.Limit.HasValue);
        RuleFor(query => query.Cursor)
            .Must(cursor => KeysetCursor.TryDecode(cursor, out _))
            .When(query => query.Cursor is not null)
            .WithMessage("The cursor is invalid.");
    }
}

public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);
