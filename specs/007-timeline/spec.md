# Spec 007 — Timeline

**Status:** Implementada · **Data:** 2026-11-22 · **Constituição:** 1.1.0 · **Módulo:** `Timeline`

## Contexto
Cada módulo do RelayFox tem o seu próprio histórico: eventos da inbox, execuções, chamadas ao mock, replays e runs. Para entender **o que aconteceu, em que ordem**, o desenvolvedor hoje precisa abrir cada um separadamente.

A **Timeline** junta tudo numa linha do tempo única por workspace:
- **gravada:** dá para consultar o passado, com filtros;
- **ao vivo:** as novas entradas chegam pelo SignalR enquanto a tela está aberta;
- **correlacionada:** um replay aponta para o webhook que o originou e para a execução que gerou, e um run aponta para as execuções dos seus itens.

Hoje as inboxes de webhook não pertencem a nenhum workspace. Para os webhooks entrarem na Timeline, esta spec permite **vincular uma inbox a um workspace**.

## User stories

### P1 — Ver tudo o que aconteceu no workspace, em ordem
Como desenvolvedor, quero uma lista única e cronológica da atividade do workspace.

- **Dado** um workspace com execuções, chamadas ao mock, replays e runs, **quando** abro a Timeline, **então** vejo uma entrada por acontecimento, mais recentes primeiro, com tipo, horário, um resumo (método, caminho ou URL, status, resultado) e um link para o detalhe no módulo de origem.
- **Dado** a Timeline, **quando** filtro por tipo (ex.: só `mock_call`), por período ou por resultado (só falhas), **então** vejo apenas as entradas que atendem aos filtros, ainda paginadas.
- **Dado** outro workspace, **quando** listo a Timeline dele, **então** não vejo nenhuma entrada do primeiro.

### P2 — Receber a atividade ao vivo
Como desenvolvedor, quero ver os acontecimentos chegando enquanto testo.

- **Dado** que me inscrevi na Timeline do workspace pelo SignalR, **quando** uma execução termina, **então** recebo a nova entrada em até 1 s, com o mesmo formato da listagem.
- **Dado** um token de workspace inválido, **quando** tento me inscrever, **então** a inscrição é recusada.

### P3 — Trazer os webhooks para o workspace
Como desenvolvedor, quero que os webhooks da minha inbox apareçam na Timeline do workspace.

- **Dado** uma inbox e um workspace, **quando** vinculo a inbox ao workspace (informando o token dos dois), **então** os webhooks capturados **a partir desse momento** aparecem na Timeline do workspace.
- **Dado** uma inbox vinculada, **quando** desvinculo, **então** os novos webhooks deixam de aparecer; as entradas já gravadas continuam.
- **Dado** uma inbox já vinculada a outro workspace, **quando** tento vinculá-la a um segundo, **então** recebo 409.

### P4 — Seguir a cadeia de um acontecimento
Como desenvolvedor, quero ver o que um acontecimento originou e de onde ele veio.

- **Dado** um webhook capturado e depois reenviado por replay, **quando** abro a cadeia da entrada do replay, **então** vejo o webhook de origem, o replay e a execução gerada.
- **Dado** um run de collection, **quando** abro a cadeia da entrada do run, **então** vejo o run e as execuções de cada item.
- **Dado** uma entrada sem vínculos, **quando** abro a cadeia, **então** vejo só ela.

## Requisitos funcionais
- **FR-001** O sistema MUST gravar uma entrada de Timeline para cada um destes acontecimentos:
  - `webhook` (webhook capturado numa inbox vinculada);
  - `execution` (execução do Request Studio, inclusive as geradas por replay e runs);
  - `mock_call` (chamada recebida por um mock server);
  - `replay` (replay concluído);
  - `run` (run de collection concluído).
- **FR-002** Cada entrada MUST ter: tipo, horário do acontecimento, workspace, referência ao item de origem (tipo e id), um resumo (método, caminho ou URL mascarada, status, resultado, duração quando houver) e um link para o detalhe no módulo de origem.
- **FR-003** A entrada de um acontecimento MUST ser gravada uma única vez, mesmo que o evento seja entregue mais de uma vez.
- **FR-004** O sistema MUST listar as entradas de um workspace, mais recentes primeiro, com paginação por cursor e filtros combináveis por tipo (um ou mais), período (`from`/`to`) e resultado (`success`/`failure`).
- **FR-005** Uma entrada é considerada **falha** quando o envio falhou, quando o status é ≥ 400, quando a chamada ao mock não casou com nenhuma regra ou foi cancelada, ou quando o run teve algum item falho.
- **FR-006** O sistema MUST transmitir cada nova entrada, em tempo real, para os clientes inscritos na Timeline do workspace pelo SignalR. A inscrição exige o token do workspace.
- **FR-007** O sistema MUST permitir vincular uma inbox a um workspace (com o token da inbox e o do workspace), consultar o vínculo e desvincular. Uma inbox pertence a no máximo um workspace; vincular uma inbox já vinculada a outro → 409. Vincular de novo ao mesmo workspace não muda nada.
- **FR-008** Os webhooks capturados numa inbox vinculada MUST gerar entradas no workspace do vínculo **vigente no momento da captura**. Webhooks anteriores ao vínculo não são trazidos retroativamente.
- **FR-009** Cada entrada MUST guardar os vínculos diretos que o acontecimento conhece:
  - replay → origem (webhook ou execução) e execução gerada;
  - run → execuções dos seus itens.
- **FR-010** O sistema MUST devolver a **cadeia** de uma entrada: as entradas ligadas a ela por vínculos diretos, nos dois sentidos, até 2 níveis, em ordem cronológica. Um vínculo para um item que não tem entrada (ex.: webhook capturado antes do vínculo da inbox) aparece como referência sem resumo.
- **FR-011** A Timeline MUST NOT conter valores de variáveis secretas (as URLs vêm já mascaradas dos módulos de origem).
- **FR-012** Todas as operações MUST respeitar o isolamento por workspace.
- **FR-013** Uma falha ao gravar ou transmitir uma entrada MUST NOT afetar a operação que a originou (captura, execução, mock, replay ou run).

## Entidades-chave
- **TimelineEntry**: pertence a um workspace; tipo, horário, referência de origem, resumo, falha (sim ou não) e vínculos.
- **InboxLink**: liga uma inbox a um workspace; datas.

## Critérios de sucesso
- **SC-001** Uma entrada aparece para um cliente inscrito em até 1 s depois do acontecimento (verificado por teste com um cliente SignalR).
- **SC-002** A listagem da Timeline com filtros responde em menos de 100 ms (p95) com 10.000 entradas no workspace, em ambiente local.
- **SC-003** 100% dos acontecimentos dos cinco tipos geram exatamente uma entrada (verificado por teste, inclusive com evento duplicado).
- **SC-004** Nenhum valor secreto aparece na Timeline (verificado por teste).
- **SC-005** Todos os cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Inbox apagada ou expirada com vínculo → o vínculo continua; uma inbox expirada simplesmente para de receber.
- Workspace inexistente ao vincular → 404; token de inbox errado → 404.
- Execução de outro workspace referenciada num replay → impossível por construção (o replay é sempre do mesmo workspace).
- Filtro com `from` depois de `to` → 400.
- Evento entregue duas vezes (retry) → uma única entrada.
- Run com 0 itens → entrada sem vínculos de execução.
- Mock server apagado → as entradas `mock_call` continuam; o link de detalhe passa a dar 404.
- Cliente SignalR inscrito em dois workspaces → recebe as entradas de ambos, cada uma com o seu workspace.

## Fora de escopo
- Backfill: trazer para a Timeline o histórico anterior a esta feature ou anterior ao vínculo da inbox.
- Retenção e limpeza automática de entradas.
- Busca textual no conteúdo (headers, body).
- Correlação por heurística (mesmo id de pedido no body, mesmo header de correlação).
- Exportação e notificações externas (e-mail, Slack).

## Decisões de esclarecimento (2026-11-22)
- Webhooks: **vincular inbox ao workspace**; inboxes avulsas continuam funcionando como hoje.
- Persistência: **histórico gravado + ao vivo** via SignalR.
- Correlação: **vínculos diretos** entre as entradas.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
- [x] Alinhada à constituição 1.1.0 (o módulo `Timeline` já está previsto). **Atenção para o plano:**
  - a Timeline só consome os eventos de integração (`WebhookReceived`, `RequestExecuted`, `MockCallReceived`, `ReplayCompleted`, `CollectionRunCompleted`), que podem precisar de campos novos: workspace no webhook e execuções no run;
  - o vínculo de inbox muda o módulo Webhooks.
