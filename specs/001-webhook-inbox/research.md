# Research — 001 Webhook Inbox

## R1 — Onde fica o projeto
- **Decisão:** manter `RelayFox.API.csproj` na raiz e colocar os testes em `tests/`, excluídos da compilação do projeto web (`<Compile Remove="tests/**" />`, e o mesmo para `Content`/`None`).
- **Alternativas:** mover para `src/RelayFox.Api` (layout clássico, mas obriga a mexer no Dockerfile, no `.csproj.user` e nas configurações do VS sem ganho real agora); colocar os testes fora deste diretório (ficariam fora do workspace).

## R2 — Token da inbox
- **Decisão:** 32 bytes de `RandomNumberGenerator`, codificados em Base64Url (43 caracteres), com índice único.
- **Alternativas:** Guid v4 (122 bits, mas com formato previsível e menos entropia); IDs sequenciais (permitem enumeração e foram descartados).

## R3 — Armazenamento do body
- **Decisão:** coluna `bytea` no mesmo registro, limitada por `MaxBodyBytes` (padrão 1 MB).
- **Alternativas:** blob storage (nova tecnologia, exigiria emenda à constituição); `text` (corrompe binário e viola a FR-005).

## R4 — Headers e query
- **Decisão:** `jsonb` com `Dictionary<string, string[]>`, que preserva valores repetidos e a ordem de chegada. Uso de `OwnsOne`/`ToJson` ou de um value converter.
- **Alternativas:** tabela filha de headers (mais joins, sem necessidade de consulta relacional); string concatenada (perde informação).

## R5 — Paginação
- **Decisão:** cursor (keyset) sobre `(ReceivedAt desc, Id desc)` usando o índice composto.
- **Alternativas:** offset/limit (fica lento e instável com inserções em tempo real).

## R6 — Tempo real e escala
- **Decisão:** SignalR com grupos por inbox; o backplane Redis é opcional e ativado pela connection string. O `IInboxNotifier` desacopla o handler do `IHubContext`.
- **Alternativas:** Server-Sent Events (sem ganho, e SignalR é a stack definida); polling (contraria a P2).

## R7 — Ordem: gravar ou notificar primeiro
- **Decisão:** gravar primeiro, notificar depois em modo best-effort. Uma falha na notificação não muda o `200`.
- **Alternativas:** outbox via Redis (complexidade desnecessária no MVP; a evolução natural é a feature Timeline).

## R8 — Evento de integração `WebhookReceived`
- **Decisão:** `IIntegrationEventPublisher` em `Shared/Messaging` com implementação in-process (dispatch para `IIntegrationEventHandler<T>` registrados). Por enquanto, nenhum consumidor.
- **Alternativas:** MediatR (dependência nova); Redis Streams (fica para quando houver consumidor em outro processo).

## R9 — IP de origem
- **Decisão:** `UseForwardedHeaders` com `KnownProxies`/`KnownNetworks` configuráveis; `HttpContext.Connection.RemoteIpAddress` depois do middleware.
- **Alternativas:** ler `X-Forwarded-For` direto (permite spoofing).

## R10 — Migrations
- **Decisão:** `dotnet ef migrations add InitialWebhookInbox`; `Database.MigrateAsync()` no startup apenas em Development; nos testes, a factory aplica as migrations no `InitializeAsync`.
