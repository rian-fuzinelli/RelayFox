# Spec 005 — Mock Server

**Status:** Implementada · **Data:** 2026-11-21 · **Constituição:** 1.1.0 · **Módulo:** `Mocks`

## Contexto
Quem integra com uma API que ainda não existe, que é instável ou que cobra por chamada precisa de um substituto que responda o que ele quiser, na hora que quiser. O **Mock Server** permite criar, dentro de um workspace, um ou mais **mock servers**, cada um com uma URL pública própria (`/mock/{token}/…`) e um conjunto de **regras**. Cada regra casa método e rota (com parâmetros, como `/orders/{id}`, e curinga) e, opcionalmente, headers e query. Ela responde com status, headers e body configurados.

A resposta pode ser **dinâmica**: usa `{{variáveis}}` do workspace (spec 003) e valores da própria requisição (`{{request.path.id}}`, `{{request.query.page}}`), além de um **atraso** configurável para simular lentidão. Toda chamada recebida fica **registrada**, com a regra que casou e a resposta enviada, e pode ser inspecionada como no Event Inspector.

## User stories

### P1 — Criar um mock e receber a resposta configurada
Como desenvolvedor, quero definir "GET /orders/{id} responde 200 com este JSON" e apontar meu cliente para a URL do mock.

- **Dado** um workspace, **quando** crio o mock server "Pagamentos", **então** recebo uma URL `/mock/{token}` com token imprevisível.
- **Dado** a regra `GET /orders/{id}` → 200 `{"id":"{{request.path.id}}","status":"paid"}`, **quando** chamo `GET /mock/{token}/orders/42`, **então** recebo 200 com `{"id":"42","status":"paid"}` e os headers configurados.
- **Dado** nenhuma regra que case, **quando** chamo `/mock/{token}/nao-existe`, **então** recebo 404 com um corpo explicando que nenhuma regra casou e o header `X-RelayFox-Mock: unmatched`.
- **Dado** um token inexistente, **quando** chamo `/mock/{token}/x`, **então** recebo 404.

### P2 — Regras específicas e condicionais
Como desenvolvedor, quero ter várias regras para a mesma rota e que a mais específica responda.

- **Dado** `GET /orders/{id}` e `GET /orders/special`, **quando** chamo `GET /orders/special`, **então** responde a regra literal (mais específica).
- **Dado** `POST /charges` com a condição `header X-Scenario = declined` → 402 e `POST /charges` sem condição → 201, **quando** chamo com o header, **então** recebo 402; sem o header, recebo 201.
- **Dado** `GET /files/*`, **quando** chamo `GET /files/a/b/c.txt`, **então** a regra casa e `{{request.path.*}}` vale `a/b/c.txt`.
- **Dado** duas regras igualmente específicas, **quando** ambas casam, **então** vence a de menor `priority` (a ordem definida pelo usuário).
- **Dado** uma regra desativada, **quando** ela seria a escolhida, **então** é ignorada.

### P3 — Simular lentidão e respostas dinâmicas
Como desenvolvedor, quero testar como meu cliente lida com respostas lentas e com dados variáveis.

- **Dado** a regra com `delayMs = 2000`, **quando** chamo, **então** a resposta chega depois de cerca de 2 s.
- **Dado** o body com `{{baseUrl}}` (variável global) e `{{request.query.page}}`, **quando** chamo `?page=3`, **então** os dois são substituídos.
- **Dado** o mock server associado ao environment `staging`, **quando** chamo, **então** as variáveis seguem a precedência environment > globais.

### P4 — Inspecionar as chamadas recebidas
Como desenvolvedor, quero ver o que meu cliente mandou para o mock e o que o mock respondeu.

- **Dado** chamadas ao mock, **quando** listo o registro, **então** vejo as mais recentes primeiro, com método, caminho, a regra que casou (ou "nenhuma"), o status respondido e a duração.
- **Dado** uma chamada, **quando** abro o detalhe, **então** vejo a requisição completa (headers, query, body formatado) e a resposta enviada (status, headers, body).

## Requisitos funcionais
- **FR-001** O sistema MUST permitir criar, listar, obter, renomear e excluir mock servers por workspace (nome único sem diferenciar maiúsculas, de 1 a 100 caracteres, no máximo 20 por workspace). Cada um tem um token imprevisível e uma URL pública `/mock/{token}`.
- **FR-002** Um mock server MAY estar associado a um environment do workspace (pelo nome). Se o environment for excluído, a associação deixa de valer e só as globais são usadas.
- **FR-003** O sistema MUST permitir criar, listar, obter, editar, ativar e desativar, reordenar e excluir regras de um mock server (no máximo 200 por mock server).
- **FR-004** Uma regra MUST ter: método (um específico ou `ANY`), padrão de caminho, condições opcionais (headers e query com igualdade exata, nomes de header sem diferenciar maiúsculas), resposta (status de 100 a 599, headers, body texto ou base64, content-type), `delayMs` (de 0 a 30.000) e `priority`.
- **FR-005** O padrão de caminho MUST aceitar segmentos literais, parâmetros `{nome}` (um segmento) e um curinga final `*` (o resto do caminho). Padrões inválidos (`{}`, `*` no meio, parâmetro repetido) → 400.
- **FR-006** O endpoint `/mock/{token}/{**path}` MUST aceitar os métodos GET, POST, PUT, PATCH, DELETE, HEAD e OPTIONS e escolher a regra **ativa** que casa, nesta ordem de especificidade:
  1. mais segmentos literais;
  2. menos curingas;
  3. mais condições;
  4. método específico antes de `ANY`;
  5. menor `priority`;
  6. regra mais antiga.
- **FR-007** Sem nenhuma regra que case, a resposta MUST ser 404 com um corpo JSON explicativo e o header `X-RelayFox-Mock: unmatched`. Uma resposta de regra casada MUST incluir `X-RelayFox-Mock: matched` e `X-RelayFox-Mock-Rule: {ruleId}`.
- **FR-008** Status, headers e body da resposta MUST suportar placeholders `{{…}}` numa única passada (mesmo motor da spec 003):
  - variáveis do workspace: globais, sobrescritas pelo environment associado;
  - `{{request.method}}`, `{{request.path}}`, `{{request.path.<param>}}`, `{{request.path.*}}`;
  - `{{request.query.<nome>}}` (primeiro valor) e `{{request.header.<nome>}}`;
  - `{{request.body}}` (só quando a requisição tem body de texto).
- **FR-009** Variáveis **secretas** MUST NOT ser expostas pela resposta do mock (a URL é pública). Um placeholder que aponta para uma variável secreta é tratado como ausente.
- **FR-010** Um placeholder ausente MUST ser mantido literalmente na resposta e registrado na chamada (`missingVariables`). A chamada não falha.
- **FR-011** O atraso MUST ser aplicado antes de responder e MUST respeitar o cancelamento do cliente (uma conexão fechada interrompe a espera).
- **FR-012** O body da requisição recebida MUST ser lido até o limite configurado (o mesmo da spec 001). Acima dele → 413, também registrado.
- **FR-013** Toda chamada (casada, não casada ou rejeitada com 413) MUST ser registrada com: requisição (método, caminho, query, headers, body, tamanho, IP, horário), regra casada (id e nome no momento) ou nenhuma, resposta enviada (status, headers, body), atraso aplicado e duração total.
- **FR-014** O sistema MUST listar as chamadas de um mock server paginadas (mais recentes primeiro) e mostrar o detalhe, com o body formatado conforme o content-type.
- **FR-015** O sistema MUST publicar um evento de integração `MockCallReceived` a cada chamada, para Timeline e Replay.
- **FR-016** Todas as operações de gestão MUST respeitar o isolamento por workspace (recurso de outro workspace → 404). A URL pública depende só do token do mock server.

## Entidades-chave
- **MockServer**: pertence a um Workspace; nome, token, environment associado (opcional), datas.
- **MockRule**: pertence a um MockServer; nome, ativa, método, padrão de caminho, condições, resposta, atraso, prioridade, datas.
- **MockCall**: pertence a um MockServer; requisição recebida, regra casada (id e nome, ou nenhuma), resposta enviada, variáveis ausentes, atraso e duração, horário.

## Critérios de sucesso
- **SC-001** O overhead do mock (sem o atraso configurado) tem p95 abaixo de 30 ms em ambiente local, com 200 regras no mock server.
- **SC-002** 100% dos casos da tabela de especificidade (FR-006) escolhem a regra esperada (verificado por teste).
- **SC-003** O atraso aplicado fica entre `delayMs` e `delayMs + 100 ms` em 95% das chamadas.
- **SC-004** Nenhum valor de variável secreta aparece em resposta de mock (verificado por teste).
- **SC-005** Todos os cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Caminho com barra final (`/orders/` vs. `/orders`) → tratados como iguais. Comparação de segmentos literais sensível a maiúsculas (como URLs).
- Segmentos codificados (`/files/a%20b`) → decodificados antes de casar; `{{request.path.x}}` devolve o valor decodificado.
- `HEAD` sem regra `HEAD` → não casa com `GET` (só `ANY` cobre outros métodos).
- Condição de query com chave repetida → compara com o primeiro valor.
- Body da resposta em base64 → enviado como binário, sem substituição de placeholders.
- Header de resposta inválido (`Content-Length`, `Transfer-Encoding`) → rejeitado na criação da regra (400).
- Status que não aceita body (204, 304) com body configurado → o body é ignorado e o fato fica registrado.
- Atraso maior que o timeout do cliente → o cliente desiste; a chamada é registrada como cancelada (status 499).
- Mock server excluído → URL 404 imediato; o registro de chamadas é apagado junto.
- Duas regras idênticas → a de menor `priority` vence; empate → a mais antiga.

## Fora de escopo
- Casar pelo conteúdo do body (JSONPath, regex).
- Sequência de respostas por chamada (1ª 500, 2ª 200), respostas aleatórias ou estado entre chamadas.
- Proxy ou gravação a partir de uma API real ("record & playback").
- Importar mocks de OpenAPI.
- Expiração automática de mock servers e limpeza do registro de chamadas.

## Decisões de esclarecimento (2026-11-21)
- Matching: **método + rota com parâmetros e curinga**, mais condições por header e query; a regra mais específica vence.
- Resposta: **template com variáveis e valores da requisição, mais atraso**.
- Registro: **toda chamada é gravada com a resposta enviada**.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
- [x] Alinhada à constituição 1.1.0 (o módulo `Mocks` já está previsto). **Atenção para o plano:** o Mocks consome variáveis do Environments só por contrato, e o FR-009 exige que esse contrato permita excluir segredos.
