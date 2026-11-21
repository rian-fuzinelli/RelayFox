# Eventos — 002 Request Studio

## SignalR
Nenhum hub nesta feature: a execução é síncrona e a spec não pede tempo real.

## Evento de integração (in-process, via `IIntegrationEventPublisher`)
### `RequestExecuted`
Publicado depois de gravar cada execução, em todos os outcomes, em modo best-effort (uma falha só gera log).
```json
{ "executionId": "…", "workspaceId": "…", "savedRequestId": null, "method": "GET", "url": "https://…", "outcome": "success", "statusCode": 200, "durationMs": 132, "startedAt": "…" }
```
Consumidores futuros: Timeline (transmissão em tempo real) e Replay.
