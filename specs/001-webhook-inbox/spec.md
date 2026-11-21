# Spec 001 — Webhook Inbox + Event Inspector

**Status:** Implementada · **Data:** 2026-11-21 · **Constituição:** 1.0.0 · **Módulo:** `Webhooks`

## Contexto
Quem integra com provedores externos (pagamentos, Git, mensageria) precisa ver exatamente o que chega: os headers, o corpo e quando a requisição veio. Hoje isso pede ferramentas de terceiros ou um túnel até a máquina local. O Webhook Inbox gera uma URL temporária que aceita qualquer requisição e grava tudo o que chegou. O Event Inspector mostra esses eventos em tempo real e em detalhe. Esta é a base sobre a qual Replay e Timeline vão funcionar depois.

## User stories

### P1 — Criar uma inbox e receber webhooks
Como desenvolvedor, quero gerar uma URL única e temporária para apontar um provedor de webhooks para ela e capturar o que ele envia.

- **Dado** que não tenho inbox, **quando** peço uma nova, **então** recebo uma URL `/in/{token}` com token imprevisível e a data de expiração.
- **Dado** uma inbox ativa, **quando** qualquer cliente envia uma requisição com qualquer método, sub-rota, header ou payload para `/in/{token}[/qualquer/coisa]`, **então** a requisição é gravada e o cliente recebe `200 OK` na hora.
- **Dado** um token que não existe, **quando** chega uma requisição, **então** a resposta é `404`.
- **Dado** uma inbox expirada, **quando** chega uma requisição, **então** a resposta é `410 Gone` e nada é gravado.

### P2 — Ver eventos em tempo real
Como desenvolvedor, quero ver cada webhook aparecer na tela assim que ele chega, sem recarregar a página.

- **Dado** que estou inscrito em uma inbox ativa, **quando** um evento é capturado, **então** ele aparece na minha tela em tempo real com método, path, horário e tamanho.
- **Dado** que estou inscrito na inbox A, **quando** chega um evento na inbox B, **então** não recebo nada.

### P3 — Inspecionar eventos
Como desenvolvedor, quero listar os eventos de uma inbox e abrir cada um para ver todos os detalhes.

- **Dado** uma inbox com eventos, **quando** abro a listagem, **então** vejo os eventos do mais recente para o mais antigo, com paginação.
- **Dado** um evento, **quando** abro o detalhe, **então** vejo IP de origem, timestamp em UTC, método, path, query params, headers (incluindo os duplicados), content-type, tamanho em bytes e body.
- **Dado** um body JSON, XML ou form-data, **quando** inspeciono, **então** ele aparece formatado de acordo com o content-type; texto puro aparece como está; binário aparece em representação segura (por exemplo, base64 ou hex) junto com o tamanho.

## Requisitos funcionais
- **FR-001** O sistema MUST criar uma inbox com token imprevisível (resistente a adivinhação e enumeração) e uma data de expiração.
- **FR-002** O endpoint de captura MUST aceitar os métodos GET, POST, PUT, DELETE e PATCH, além de qualquer sub-rota sob `/in/{token}`.
- **FR-003** O endpoint de captura MUST aceitar qualquer content-type e qualquer header, incluindo payload vazio.
- **FR-004** Para cada requisição aceita, o sistema MUST gravar: IP de origem, timestamp em UTC, método, path, query params, headers, body bruto, tamanho em bytes e content-type.
- **FR-005** O body bruto MUST ser preservado byte a byte, sem conversão.
- **FR-006** Headers repetidos MUST ser preservados com todos os valores, na ordem em que chegaram.
- **FR-007** O sistema MUST responder `200 OK` assim que gravar o evento, seja qual for o payload.
- **FR-008** Token inexistente → `404`. Inbox expirada → `410`. Body acima do limite configurado → `413`, sem gravar nada.
- **FR-009** Cada evento capturado MUST ser transmitido em tempo real apenas para os clientes inscritos naquela inbox.
- **FR-010** O sistema MUST listar os eventos de uma inbox do mais recente para o mais antigo, com paginação.
- **FR-011** O sistema MUST mostrar o detalhe completo de um evento.
- **FR-012** O sistema MUST indicar como o body deve ser exibido (JSON, XML, form, texto ou binário) de acordo com o content-type.
- **FR-013** O acesso à inbox (inscrição, listagem, detalhe) MUST exigir apenas o token da inbox; não há login de usuário.
- **FR-014** O sistema MUST publicar um evento de integração `WebhookReceived` para outros módulos consumirem (por exemplo, Timeline).

## Entidades-chave
- **Inbox**: token, data de criação, data de expiração. O estado (ativa ou expirada) é calculado a partir do horário atual.
- **WebhookEvent**: pertence a uma Inbox; IP de origem, momento do recebimento, método, path, query params, headers (com múltiplos valores), content-type, tamanho e body bruto.

## Premissas (padrões configuráveis)
- A inbox expira em 24 h por padrão.
- O limite de body é 1 MB por padrão.
- Os eventos ficam guardados enquanto a inbox existir. A limpeza de inboxes expiradas fica para uma feature futura.

## Critérios de sucesso
- **SC-001** 100% das requisições válidas (dentro do limite e com inbox ativa) são gravadas sem perder nenhum byte do body.
- **SC-002** O p95 entre a chegada da requisição e a resposta `200` fica abaixo de 200 ms em ambiente local.
- **SC-003** O p95 entre a captura e a entrega do evento ao cliente inscrito fica abaixo de 1 s.
- **SC-004** Todos os cenários Given/When/Then e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Token inexistente → 404. Inbox expirada → 410. Body acima do limite → 413.
- Payload vazio → gravado com tamanho 0 e `200`.
- Headers duplicados → todos os valores preservados.
- Content-type ausente ou inconsistente com o body → gravado como está; a exibição cai para texto ou binário.
- Body declarado como JSON mas inválido → gravado; exibido como texto.
- Requisições simultâneas na mesma inbox → todas gravadas, nenhuma perdida.
- Inbox que expira enquanto o cliente está inscrito → as novas requisições recebem 410.

## Fora de escopo
- Login ou contas de usuário.
- Replay de eventos (feature `Replay`).
- Respostas customizadas pela inbox (status, headers e corpo configuráveis ficam com `Mocks`).
- Exclusão manual ou limpeza automática de inboxes e eventos.

## Checklist de qualidade
- [x] Sem detalhes de implementação (frameworks, tipos de banco).
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente (as dúvidas viraram premissas configuráveis).
- [x] Alinhada à constituição 1.0.0 (módulo `Webhooks`, comunicação entre módulos por eventos).
