# Data model — 003 Environment Manager

## VariableSet (`environments.variable_sets`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | sem FK entre módulos |
| Kind | `VariableSetKind` | `varchar(16)` | `global` \| `environment` |
| Name | `string?` | `varchar(100)` | null para Global; 1 a 100 caracteres para Environment |
| NormalizedName | `string?` | `varchar(100)` | `Name.ToUpperInvariant()` |
| Variables | `List<Variable>` | `jsonb` | no máximo 500 itens |
| CreatedAt / UpdatedAt | `DateTimeOffset` | `timestamptz` | |

**Índices**
- `ux_variable_sets_global`: único `(WorkspaceId)` WHERE `Kind = 'global'`.
- `ux_variable_sets_env_name`: único `(WorkspaceId, NormalizedName)` WHERE `Kind = 'environment'`.

## Variable (record dentro do jsonb)
| Campo | Tipo | Regras |
|---|---|---|
| Name | `string` | `^[A-Za-z_][A-Za-z0-9_.-]{0,99}$`, único na camada (sem diferenciar maiúsculas) |
| Value | `string` | texto de até 16 KB; **ciphertext do Data Protection** quando `Secret` |
| Secret | `bool` | |

## Data Protection keys (`public.data_protection_keys`)
É a tabela padrão do `IDataProtectionKeyContext` (`Id`, `FriendlyName`, `Xml`).

## Alterações em `requests`
- `HttpRequestSpec.BodyEncoding` (`text` \| `base64`, `varchar(8)`, default `'text'`) em `saved_requests` (`Spec_BodyEncoding`) e em `request_executions` (`Request_BodyEncoding`).
- `RequestExecution.EnvironmentName` (`varchar(100)`, nullable).
- `RequestExecution.Template` (complex type `HttpRequestSpec`, colunas `Template_*`, nullable): o request antes da resolução. Fica null quando o template não tinha placeholders.

## Contrato `IVariableScopeProvider`
```csharp
public sealed record ScopedVariable(string Value, bool Secret);
public sealed record VariableScope(string? EnvironmentName, IReadOnlyDictionary<string, ScopedVariable> Variables);
Task<Result<VariableScope>> GetAsync(Guid workspaceId, string? environmentName, CancellationToken ct);
```
O dicionário vem já mesclado (environment sobre globais) e com os segredos decifrados. Ele só existe em memória durante a execução e nunca é serializado.

## Erros
`EnvironmentErrors`: `NotFound`, `NameConflict`, `UnresolvedVariables(IReadOnlyCollection<string>)`, `SecretUnavailable(string)`, `SecretValueRequired(string)`.

## Evento
`RequestExecuted` ganha `string? EnvironmentName`.
