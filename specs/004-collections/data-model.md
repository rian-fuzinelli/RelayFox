# Data model — 004 Collections

## Collection (`collections.collections`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | índice único `(WorkspaceId, NormalizedName)` |
| Name / NormalizedName | `string` | `varchar(100)` | 1 a 100 caracteres |
| CreatedAt / UpdatedAt | `DateTimeOffset` | `timestamptz` | |

## Folder (`collections.folders`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| CollectionId | `Guid` | `uuid` FK → collections (cascade) | |
| ParentFolderId | `Guid?` | `uuid` FK → folders (restrict) | null = raiz |
| Name / NormalizedName | `string` | `varchar(100)` | único entre irmãs: índice único `(CollectionId, ParentFolderId, NormalizedName)` com `NULLS NOT DISTINCT` |
| Position | `int` | `integer` | ≥ 0 |

## CollectionItem (`collections.collection_items`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| SavedRequestId | `Guid` | `uuid` PK | uma requisição em no máximo uma collection (FR-003) |
| CollectionId | `Guid` | `uuid` FK → collections (cascade) | |
| FolderId | `Guid?` | `uuid` FK → folders (cascade) | |
| Position | `int` | `integer` | compartilha a sequência com as pastas irmãs |
| WorkspaceId | `Guid` | `uuid` | para `ListPlacementsAsync` sem join |

**Índice:** `(CollectionId, FolderId)`.

## Alterações em `environments.variable_sets`
- `Kind` aceita `collection`.
- Nova coluna `OwnerId uuid null` (= CollectionId quando `Kind = collection`).
- Índice único parcial `ux_variable_sets_collection (OwnerId) WHERE "Kind" = 'collection'`.

## Alterações em `requests.request_executions`
- `CollectionId uuid null` e `CollectionName varchar(100) null` (snapshot).

## Contratos
```csharp
// Collections
public sealed record Placement(Guid CollectionId, string CollectionName, Guid? FolderId);
public interface ICollectionPlacement
{
    Task<Placement?> GetPlacementAsync(Guid savedRequestId, CancellationToken ct);
    Task<IReadOnlyDictionary<Guid, Placement>> ListPlacementsAsync(Guid workspaceId, CancellationToken ct);
}

// Requests
public sealed record SavedRequestSummaryRef(Guid Id, string Name, string Method, string Url);
public interface ISavedRequestCatalog
{
    Task<IReadOnlyDictionary<Guid, SavedRequestSummaryRef>> GetAsync(Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task DeleteManyAsync(Guid workspaceId, IReadOnlyCollection<Guid> ids, CancellationToken ct);
}
public sealed record SavedRequestDeleted(Guid SavedRequestId, Guid WorkspaceId);

// Environments
public interface ICollectionVariables
{
    Task<IReadOnlyList<VariableView>> GetAsync(Guid workspaceId, Guid collectionId, CancellationToken ct);
    Task<Result<IReadOnlyList<VariableView>>> ReplaceAsync(Guid workspaceId, Guid collectionId, IEnumerable<VariableInputRef> variables, CancellationToken ct);
    Task DeleteAsync(Guid collectionId, CancellationToken ct);
}
// IVariableScopeProvider.GetAsync(Guid workspaceId, string? environmentName, Guid? collectionId, CancellationToken ct)
```
O `VariableView` é a versão mascarada (`Name`, `Value` com `***` quando secreta, `Secret`). O `VariableInputRef` é a entrada (`Name`, `Value?`, `Secret`).
