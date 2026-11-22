# Research — 006 Replay Engine

## R1 — Reaproveitar o envio do Request Studio
- **Decisão:** um contrato `IRequestDispatcher` no Requests, que embrulha o `RequestRunner`. Todo replay e todo item de run vira uma execução no histórico.
- **Alternativas:**
  - um executor próprio no Replay (duplicaria a proteção contra SSRF, os templates, o mascaramento e a redação, e as regras poderiam divergir);
  - chamar o endpoint HTTP interno (acoplamento por rede dentro do mesmo processo).

## R2 — Onde fica o detalhe do envio
- **Decisão:** o `Replay` e o `CollectionRunItem` guardam um resumo (método, URL mascarada, status, outcome, duração) e o `executionId`. O detalhe completo é lido em `GET /executions/{id}`.
- **Alternativa:** copiar request e response no Replay (dados duplicados e mais um lugar onde um segredo poderia vazar).

## R3 — Valores capturados vs. templates
- **Decisão:** escapar `{{` nos valores vindos de um evento que o usuário não editou; o que o usuário editou continua sendo template.
- **Alternativa:** tratar tudo como template (um payload capturado com `{{` seria alterado ou falharia com variável ausente, quebrando o SC-001).

## R4 — Execução com valores mascarados
- **Decisão:** usar o `Template` quando existir; sem ele, recusar com `replay.masked_value` se algum header continuar `***`.
- **Alternativa:** guardar os segredos reais da execução para o replay (violaria a regra de nunca persistir segredos em texto).

## R5 — Run síncrono
- **Decisão:** executar os itens em sequência na própria requisição, com no máximo 100 itens.
- **Alternativa:** fila e worker em background com polling do estado (mais infraestrutura; fica para quando houver agendamento).

## R6 — Ordem do run
- **Decisão:** um contrato `ICollectionTraversal` no Collections, que devolve a lista já ordenada (em profundidade, por `Position`).
- **Alternativa:** o Replay consumir a árvore do endpoint `GET /tree` e achatá-la (a regra de ordem ficaria fora do módulo dono da árvore).
