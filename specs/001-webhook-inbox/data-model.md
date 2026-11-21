# Data model — 001 Webhook Inbox

## Inbox (`webhooks.inboxes`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | `Guid.CreateVersion7()` |
| Token | `InboxToken` (value object) | `varchar(64)` | único (`ix_inboxes_token`) e não nulo |
| CreatedAt | `DateTimeOffset` | `timestamptz` | UTC, via `TimeProvider` |
| ExpiresAt | `DateTimeOffset` | `timestamptz` | > CreatedAt |

Comportamento: `static Inbox Create(TimeSpan ttl, TimeProvider)` e `bool IsExpired(TimeProvider)` (`now >= ExpiresAt`).

## CapturedEvent (`webhooks.captured_events`)
| Campo | Tipo C# | Coluna | Regras |
|---|---|---|---|
| Id | `Guid` (v7) | `uuid` PK | |
| InboxId | `Guid` | `uuid` FK → inboxes (cascade) | |
| ReceivedAt | `DateTimeOffset` | `timestamptz` | UTC |
| Method | `string` | `varchar(16)` | |
| Path | `string` | `varchar(2048)` | sub-rota depois de `/in/{token}`, ou `/` |
| QueryString | `string` | `varchar(4096)` | bruta, incluindo o `?` |
| Query | `Dictionary<string,string[]>` | `jsonb` | |
| Headers | `Dictionary<string,string[]>` | `jsonb` | valores repetidos preservados na ordem |
| SourceIp | `string?` | `varchar(45)` | IPv4 ou IPv6 |
| ContentType | `string?` | `varchar(256)` | |
| SizeBytes | `long` | `bigint` | ≥ 0 e ≤ `MaxBodyBytes` |
| Body | `byte[]` | `bytea` | bruto, vazio se não houver body |
| Metadata | `EventMetadata` (record) | `jsonb` | `Protocol`, `Scheme`, `Host`, `UserAgent` |

**Índices:** `ix_captured_events_inbox_received (InboxId, ReceivedAt DESC, Id DESC)`.

## Value objects e enums
- `InboxToken(string Value)`: `New()` gera 43 caracteres em Base64Url; `TryParse` aceita apenas `[A-Za-z0-9_-]{43}`. Um token malformado é tratado como 404, sem consultar o banco.
- `BodyFormat`: `Empty | Json | Xml | Form | Text | Binary`, definido por `BodyFormatDetector.Detect(contentType, body)`. JSON e XML inválidos caem para `Text`; bytes que não são UTF-8 válido caem para `Binary`.

## Erros (`WebhookErrors`)
`InboxNotFound` (NotFound), `InboxExpired` (Gone), `PayloadTooLarge` (PayloadTooLarge), `EventNotFound` (NotFound).

`ErrorType` em `Shared`: `Validation, NotFound, Conflict, Gone, PayloadTooLarge, Failure`.

## Evento de integração
```csharp
public sealed record WebhookReceived(Guid EventId, Guid InboxId, string InboxToken, string Method, string Path, long SizeBytes, DateTimeOffset ReceivedAt);
```
