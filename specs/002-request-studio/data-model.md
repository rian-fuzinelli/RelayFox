# Data model — 002 Request Studio

## Workspace (`workspaces.workspaces`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| Token | `WorkspaceToken` | `varchar(64)` | único; 43 caracteres Base64Url (via `Shared/Security/SecureToken`) |
| CreatedAt | `DateTimeOffset` | `timestamptz` | |

## SavedRequest (`requests.saved_requests`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | sem FK entre schemas de módulos diferentes; índice `(WorkspaceId, Name)` |
| Name | `string` | `varchar(200)` | obrigatório |
| Spec | `HttpRequestSpec` | colunas próprias (complex type) | ver abaixo |
| CreatedAt / UpdatedAt | `DateTimeOffset` | `timestamptz` | |

## HttpRequestSpec (value object, complex type)
| Campo | Tipo C# | Coluna |
|---|---|---|
| Method | `string` | `varchar(16)` |
| Url | `string` | `varchar(4096)` |
| Headers | `Dictionary<string,string[]>` | `jsonb` |
| Query | `Dictionary<string,string[]>` | `jsonb` (mesclada à query da URL na execução) |
| Body | `byte[]` | `bytea` |
| ContentType | `string?` | `varchar(256)` |
| FollowRedirects | `bool` | `boolean` (padrão true) |
| TimeoutMs | `int?` | `integer` |

## RequestExecution (`requests.request_executions`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| WorkspaceId | `Guid` | `uuid` | índice `(WorkspaceId, StartedAt DESC, Id DESC)` |
| SavedRequestId | `Guid?` | `uuid` | sem FK (a execução sobrevive à exclusão da requisição salva) |
| Request | `HttpRequestSpec` | complex type, prefixo `request_` | headers sensíveis mascarados |
| Outcome | `ExecutionOutcome` | `varchar(32)` | enum armazenado como string |
| ErrorMessage | `string?` | `varchar(1024)` | |
| Response | `ResponseSnapshot?` | complex type nullable, prefixo `response_` | null quando não houve resposta |
| Redirects | `List<RedirectHop>` | `jsonb` | |
| StartedAt | `DateTimeOffset` | `timestamptz` | |
| DurationMs | `long` | `bigint` | |

## ResponseSnapshot
`StatusCode` (int), `ReasonPhrase` (string?), `HttpVersion` (string), `Headers` (jsonb), `ContentType` (string?), `ContentEncoding` (string?), `Body` (bytea), `SizeBytes` (long), `Truncated` (bool), `FinalUrl` (string).

## RedirectHop
`record RedirectHop(int StatusCode, string FromUrl, string ToUrl)`.

## ExecutionOutcome
`Success | Timeout | Dns | ConnectionRefused | Tls | BlockedDestination | TooManyRedirects | Network`, serializado como snake_case (`blocked_destination`).

## Erros
- `WorkspaceErrors.NotFound`
- `RequestErrors.SavedRequestNotFound`
- `RequestErrors.ExecutionNotFound`

## Evento de integração
```csharp
public sealed record RequestExecuted(Guid ExecutionId, Guid WorkspaceId, Guid? SavedRequestId, string Method, string Url, string Outcome, int? StatusCode, long DurationMs, DateTimeOffset StartedAt);
```
