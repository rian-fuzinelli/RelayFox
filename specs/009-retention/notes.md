# 009 — Retenção de dados

Job em background (`Shared/Retention`) que apaga dados antigos. Feature pequena: sem ciclo completo de spec.

## Regras (padrões, seção `Retention:*`)

| Opção | Padrão | O que apaga |
|---|---|---|
| `Enabled` | `true` | Desliga o hosted service quando `false` (as tasks continuam registradas, mas nada roda). |
| `Interval` | `01:00:00` | Intervalo do `PeriodicTimer` (mínimo 1 min, validado no start). |
| `BatchSize` | `1000` | Linhas por `DELETE` (1–100 000). |
| `ExpiredInboxDays` | `7` | Inboxes com `ExpiresAt` < agora − 7 dias; eventos e links vão por cascade. |
| `ExecutionDays` | `30` | `requests.request_executions` por `StartedAt`. |
| `MockCallDays` | `30` | `mocks.mock_calls` por `ReceivedAt` (mock servers e regras ficam). |
| `ReplayDays` | `30` | `replay.replays` por `CreatedAt`. |
| `CollectionRunDays` | `30` | `replay.collection_runs` por `StartedAt`; itens por cascade. |
| `TimelineDays` | `30` | `timeline.entries` por `OccurredAt`; links por cascade. |

## Desenho

- `IRetentionTask` (Shared) — cada módulo registra **uma** implementação em `Persistence/` que só apaga as próprias tabelas.
- Exclusão em lotes: `DELETE ... WHERE id IN (SELECT id ... ORDER BY ts LIMIT n)` via `ExecuteDeleteAsync`, repetido até um lote vir incompleto.
- `RetentionRunner` resolve todas as tasks num scope novo; falha de uma é logada e as outras seguem.
- `RetentionService` (`BackgroundService` + `PeriodicTimer` com `TimeProvider`) chama o runner a cada intervalo.
- Migration `AddRetentionIndexes`: índices simples nas colunas de data usadas nos predicados.
- Testes desligam o timer (`Retention:Enabled=false`) e chamam o runner/tasks diretamente.
