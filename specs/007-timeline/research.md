# Research — 007 Timeline

## R1 — Timeline como consumidora de eventos
- **Decisão:** gravar a partir dos eventos de integração que já existem.
- **Alternativa:** uma view SQL unindo as tabelas dos módulos (leria as tabelas de outros módulos, o que viola o princípio II, e o filtro e a paginação sobre um `UNION` ficariam lentos).

## R2 — Escopo próprio para gravar
- **Decisão:** o `TimelineRecorder` cria um escopo de DI e um `DbContext` próprios, e captura as próprias exceções.
- **Motivo:** o publisher in-process roda os handlers no mesmo escopo da operação de origem. Um erro de unicidade (evento duplicado) deixaria uma entidade inválida rastreada no `DbContext` compartilhado e poderia quebrar o `SaveChanges` seguinte da origem. Além disso, uma exceção não tratada interromperia os demais handlers.
- **Alternativa:** outbox com worker em background (mais robusto a quedas, mas é mais infraestrutura; fica para quando houver retenção e reprocessamento).

## R3 — Idempotência
- **Decisão:** índice único `(Kind, SourceId)`, e a violação de unicidade é tratada como "já gravado".
- **Alternativa:** consultar antes de inserir (há corrida entre duas entregas simultâneas).

## R4 — Vínculos em tabela própria
- **Decisão:** `entry_links(EntryId, TargetKind, TargetId)`, com índice no alvo.
- **Alternativa:** um array `jsonb` na entrada com índice GIN (a busca reversa funciona, mas a consulta e o mapeamento no EF ficam mais complicados).

## R5 — Vínculo de inbox no Webhooks
- **Decisão:** uma tabela `webhooks.inbox_links` no módulo dono da inbox. O workspace vigente vai no `WebhookReceived`.
- **Alternativa:** a Timeline guardar o vínculo (ela teria de conhecer inboxes e tokens, e o Webhooks não saberia a quem pertence a inbox).

## R6 — Links de detalhe montados na leitura
- **Decisão:** guardar tipo e ids, e montar a URL com o token da requisição.
- **Alternativa:** gravar a URL pronta (o token do workspace ficaria gravado em cada entrada).
