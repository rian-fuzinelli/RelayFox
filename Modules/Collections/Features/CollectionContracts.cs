using FluentValidation;
using RelayFox.Api.Modules.Collections.Domain;

namespace RelayFox.Api.Modules.Collections.Features;

public sealed record CollectionBody(string Name);

public sealed record FolderBody(string Name, Guid? ParentFolderId, int? Position);

public sealed record RenameFolderBody(string Name);

public sealed record MoveFolderBody(Guid? ParentFolderId, int? Position);

public sealed record PlacementBody(Guid CollectionId, Guid? FolderId, int? Position);

public sealed record CollectionResponse(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record CollectionSummary(Guid Id, string Name, int RequestCount, int FolderCount, DateTimeOffset UpdatedAt);

public sealed record CollectionList(IReadOnlyList<CollectionSummary> Items);

public sealed record FolderResponse(Guid Id, string Name, Guid? ParentFolderId, int Position);

public sealed record PlacementResponse(Guid CollectionId, Guid? FolderId, int Position);

internal static class NameRules
{
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .Must(name => name.Trim().Length is > 0 and <= Collection.MaxNameLength)
            .WithMessage($"Name must have 1 to {Collection.MaxNameLength} characters.");
}

public sealed class CollectionBodyValidator : AbstractValidator<CollectionBody>
{
    public CollectionBodyValidator() => RuleFor(body => body.Name).ValidName();
}

public sealed class FolderBodyValidator : AbstractValidator<FolderBody>
{
    public FolderBodyValidator() => RuleFor(body => body.Name).ValidName();
}

public sealed class RenameFolderBodyValidator : AbstractValidator<RenameFolderBody>
{
    public RenameFolderBodyValidator() => RuleFor(body => body.Name).ValidName();
}

public sealed class PlacementBodyValidator : AbstractValidator<PlacementBody>
{
    public PlacementBodyValidator() => RuleFor(body => body.CollectionId).NotEmpty();
}

internal static class CollectionMapper
{
    public static CollectionResponse ToResponse(this Collection collection) =>
        new(collection.Id, collection.Name, collection.CreatedAt, collection.UpdatedAt);

    public static FolderResponse ToResponse(this Folder folder) =>
        new(folder.Id, folder.Name, folder.ParentFolderId, folder.Position);
}
