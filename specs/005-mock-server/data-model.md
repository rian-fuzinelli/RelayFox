# Data model — 005 Mock Server

## MockServer (`mocks.mock_servers`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | índice único `(WorkspaceId, NormalizedName)` |
| Name / NormalizedName | `string` | `varchar(100)` | |
| Token | `MockToken` (SecureToken) | `varchar(64)` | único |
| EnvironmentName | `string?` | `varchar(100)` | nome do environment associado |
| RulesVersion | `int` | `integer` | incrementado a cada mudança de regra |
| CreatedAt / UpdatedAt | `DateTimeOffset` | `timestamptz` | |

## MockRule (`mocks.mock_rules`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| MockServerId | `Guid` | `uuid` FK (cascade) | índice `(MockServerId, Priority)` |
| Name | `string` | `varchar(100)` | |
| Enabled | `bool` | `boolean` | |
| Method | `string` | `varchar(16)` | `GET` … `OPTIONS` ou `ANY` |
| PathPattern | `string` | `varchar(2048)` | validado pelo `RoutePattern` |
| Conditions | `MockConditions` | `jsonb` | `{ headers: {nome: valor}, query: {nome: valor} }` |
| Response | `MockResponse` (complex) | colunas `Response_*` | StatusTemplate `varchar(64)`, Headers `jsonb`, Body `bytea`, BodyEncoding `varchar(8)`, ContentType `varchar(256)` |
| DelayMs | `int` | `integer` | de 0 a 30.000 |
| Priority | `int` | `integer` | menor vence |
| CreatedAt / UpdatedAt | `DateTimeOffset` | `timestamptz` | |

## MockCall (`mocks.mock_calls`)
| Campo | Tipo C# | Coluna |
|---|---|---|
| Id | `Guid` (v7) | `uuid` PK |
| MockServerId | `Guid` | `uuid` FK (cascade); índice `(MockServerId, ReceivedAt DESC, Id DESC)` |
| ReceivedAt | `DateTimeOffset` | `timestamptz` |
| Request | `CapturedRequest` (o mesmo record do Webhooks, movido para `Shared/Http`) | colunas `Request_*` (method, path, queryString, query/headers jsonb, sourceIp, contentType, body bytea, metadata jsonb) |
| RequestSizeBytes | `long` | `bigint` |
| Outcome | `MockCallOutcome` | `varchar(24)`: `matched` \| `unmatched` \| `payload_too_large` \| `cancelled` |
| RuleId / RuleName | `Guid?` / `string?` | snapshot |
| ResponseStatus | `int` | |
| ResponseHeaders | `Dictionary<string,string[]>` | `jsonb` |
| ResponseBody | `byte[]` | `bytea` |
| ResponseContentType | `string?` | `varchar(256)` |
| MissingVariables | `string[]` | `jsonb` |
| Notes | `string?` | `varchar(512)` (ex.: "status template inválido", "body omitido para 204") |
| DelayMs / DurationMs | `int` / `long` | |

## Contratos
```csharp
// Environments (novo método)
Task<VariableScope> GetPublicAsync(Guid workspaceId, string? environmentName, CancellationToken ct);
// Mocks
public sealed record MockCallReceived(Guid CallId, Guid MockServerId, Guid WorkspaceId, string Method, string Path,
    string Outcome, int Status, Guid? RuleId, DateTimeOffset ReceivedAt);
```
O `GetPublicAsync` devolve só as variáveis não secretas e ignora um environment inexistente.

## Notas da implementação
- `MockRule.Response` e `Conditions` ficaram em colunas `jsonb` (o body vai em base64 dentro do JSON), em vez de colunas `Response_*`.
- Em `mock_calls`, os campos da requisição foram gravados em colunas próprias (method, path, query, headers, body, metadata), como em `captured_events`.
- `Outcome` é gravado como texto (`Matched`, `PayloadTooLarge`…); a API e o evento usam `matched`/`payload_too_large`.
- `RulesVersion` é incrementado com um `UPDATE … SET rules_version = rules_version + 1` na mesma transação da mudança de regra, para que duas edições simultâneas nunca compartilhem a mesma versão de cache.
