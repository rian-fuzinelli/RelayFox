# Spec 006 — Replay Engine

**Status:** Implementada · **Data:** 2026-11-22 · **Constituição:** 1.1.0 · **Módulo:** `Replay`

## Contexto
Depurar uma integração quase sempre significa **repetir** algo que já aconteceu:
- um webhook que o provedor mandou uma vez e que agora você quer reenviar ao seu servidor local, depois de corrigir o handler;
- uma chamada do Request Studio que você quer refazer, talvez contra outro ambiente.

O **Replay Engine** reaproveita o que o RelayFox já gravou. Ele pega um **webhook capturado** (spec 001) ou uma **execução** (spec 002), permite editar método, URL, headers e body, e reenvia para uma URL de sua escolha. Cada reenvio fica num **histórico de replays** com a requisição enviada e a resposta recebida.

O Replay Engine também tem um **runner** simples: executa em ordem os requests salvos de uma collection ou pasta (spec 004), com um environment (spec 003), e mostra o resultado de cada um.

## User stories

### P1 — Reenviar um webhook capturado
Como desenvolvedor, quero reenviar um webhook recebido na inbox para o meu servidor, para testar meu handler sem depender do provedor.

- **Dado** um evento capturado na inbox, **quando** peço o replay para `https://meu-servidor/webhooks` sem edições, **então** o RelayFox envia o mesmo método, os mesmos headers (menos os de transporte) e o mesmo body para a URL informada, e devolve a resposta recebida.
- **Dado** o mesmo evento, **quando** edito um header e o body antes de enviar, **então** a requisição enviada usa os valores editados e o evento original fica intacto.
- **Dado** um replay, **quando** consulto o histórico de replays, **então** vejo a origem (inbox e evento), a requisição enviada, a resposta, a duração e o resultado.

### P2 — Repetir uma execução do Request Studio
Como desenvolvedor, quero refazer uma execução anterior, com ou sem mudanças.

- **Dado** uma execução no histórico, **quando** peço o replay sem edições, **então** a mesma requisição é enviada de novo e o resultado aparece no histórico de replays.
- **Dado** uma execução feita com o template `{{baseUrl}}/orders`, **quando** peço o replay com o environment `staging`, **então** o template é resolvido de novo com as variáveis de `staging`.
- **Dado** uma execução cujos headers foram mascarados no histórico (segredos), **quando** peço o replay, **então** os valores secretos vêm do template original, resolvido de novo, e nunca do valor mascarado `***`.

### P3 — Rodar uma collection
Como desenvolvedor, quero executar todos os requests de uma collection ou pasta em sequência, como um smoke test.

- **Dado** uma collection com pastas e requests, **quando** inicio um run com o environment `staging`, **então** os requests são executados um por vez, na ordem da árvore (em profundidade, respeitando as posições).
- **Dado** um run, **quando** um request falha (erro de rede ou status ≥ 400), **então** o run continua, a não ser que eu tenha pedido para parar na primeira falha.
- **Dado** um run concluído, **quando** consulto o run, **então** vejo cada item com nome, método, URL resolvida (com segredos mascarados), status, duração e resultado, além dos totais.

## Requisitos funcionais
- **FR-001** O sistema MUST permitir o replay de um **evento capturado** (identificado pelo token da inbox e pelo id do evento) para uma URL de destino informada pelo usuário, dentro de um workspace.
- **FR-002** O sistema MUST permitir o replay de uma **execução** do workspace (pelo id), reaproveitando a requisição original.
- **FR-003** Antes de enviar, o usuário MAY sobrescrever método, URL, headers (adicionar, trocar e remover), query, body (texto ou base64) e content-type. O que não for sobrescrito vem da origem.
- **FR-004** Os headers de transporte e de hop-by-hop da origem (`Host`, `Content-Length`, `Transfer-Encoding`, `Connection`, `Keep-Alive`, `Upgrade`, `TE`, `Trailer`, `Proxy-*`, `X-Forwarded-*`) MUST NOT ser copiados num replay de evento.
- **FR-005** Um replay MUST passar pelas mesmas regras de envio do Request Studio: proteção de destino (SSRF), timeout, redirecionamentos, limite de body e mascaramento de headers sensíveis no histórico.
- **FR-006** URL, headers, query e body de um replay MAY conter `{{variáveis}}`, resolvidas com o environment escolhido (precedência da spec 003). Um placeholder sem valor → 400, como no Request Studio.
- **FR-007** No replay de uma execução feita a partir de um template, o sistema MUST reenviar a partir do template original, resolvido de novo, e nunca a partir dos valores mascarados do histórico. Se a execução não tiver template e algum valor estiver mascarado, o replay MUST ser rejeitado com 400, explicando qual header precisa ser informado.
- **FR-008** Cada replay MUST ser registrado com: origem (tipo, id e, para eventos, a inbox), requisição enviada (com segredos mascarados), resposta ou erro, resultado, duração e horário. O registro MUST ser listável (paginado, mais recente primeiro) e consultável por id.
- **FR-009** O sistema MUST permitir iniciar um **run** de uma collection inteira ou de uma pasta, com environment opcional e a opção `stopOnFailure`.
- **FR-010** O run MUST executar os requests salvos em sequência, na ordem da árvore (pasta antes do conteúdo, posições crescentes, em profundidade), com no máximo 100 requests por run.
- **FR-011** Cada item do run MUST registrar: request salvo (id e nome), método, URL resolvida (mascarada), status, duração e resultado (`success`, `failed`, `skipped`). Um item é considerado falho com erro de envio ou com status ≥ 400.
- **FR-012** Um run MUST ter um estado (`running`, `completed`, `stopped`) e totais (executados, com sucesso, falhos, pulados). Um request com placeholder sem valor falha só aquele item, sem abortar o run.
- **FR-013** Os runs MUST ser listáveis por collection (mais recentes primeiro) e consultáveis por id, com os itens.
- **FR-014** O sistema MUST publicar o evento de integração `ReplayCompleted` a cada replay e `CollectionRunCompleted` ao fim de cada run, para a Timeline.
- **FR-015** Todas as operações MUST respeitar o isolamento por workspace (execução, collection, replay ou run de outro workspace → 404). O replay de um evento exige o token da inbox correto (o token é a credencial da inbox, como na spec 001).

## Entidades-chave
- **Replay**: pertence a um workspace; origem (evento ou execução), edições aplicadas, requisição enviada, resposta, resultado, duração e horário.
- **CollectionRun**: pertence a um workspace e a uma collection (opcionalmente a uma pasta); environment, `stopOnFailure`, estado, totais, início e fim.
- **CollectionRunItem**: pertence a um run; ordem, request salvo, requisição resolvida (mascarada), status, duração e resultado.

## Critérios de sucesso
- **SC-001** Um replay sem edições de um evento capturado chega ao destino com o mesmo método, path, query, body (byte a byte) e headers de aplicação do original (verificado por teste com um servidor de destino).
- **SC-002** Nenhum valor de variável secreta aparece no registro de replay nem no run (verificado por teste).
- **SC-003** Um run de 20 requests contra um destino local termina em até 5 s, sem contar a latência do próprio destino.
- **SC-004** 100% dos cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Inbox expirada → o replay de seus eventos continua possível enquanto o evento existir (a expiração impede novas capturas, não a leitura).
- Evento ou execução inexistente → 404; token de inbox errado → 404.
- Destino bloqueado pela proteção de SSRF → o replay é registrado como falho, com o motivo, como no Request Studio.
- Evento com body binário → reenviado byte a byte; edição de body em base64 continua possível.
- Evento capturado com `GET` e body → o body é reenviado como veio.
- Replay com destino na própria URL de captura do RelayFox (`/in/...`) → permitido só se a proteção de destino permitir; não há tratamento especial.
- Collection vazia ou pasta vazia → run concluído com 0 itens.
- Request removido da collection durante o run → o item é marcado `skipped`.
- Run com `stopOnFailure` → os itens restantes são marcados `skipped` e o estado vira `stopped`.
- Execução original feita sem environment e replay pedido sem environment → as variáveis globais e da collection se aplicam como na execução.

## Fora de escopo
- Replay de chamadas recebidas pelo Mock Server (fica para depois).
- Replay em lote, agendado ou com repetição (N vezes, intervalo).
- Asserções, scripts, extração de variáveis entre requests do run (encadeamento) e relatórios exportáveis.
- Runs em paralelo ou em background com cancelamento; o run é executado na própria requisição.
- Interface gráfica (diff entre original e replay fica para o frontend).

## Decisões de esclarecimento (2026-11-22)
- Origem: **webhooks capturados e execuções do Request Studio**.
- Destino: **URL livre com edição** de método, headers e body, pelas mesmas regras de envio do Request Studio.
- Runner: **sim, simples**, em sequência, sem asserções.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
- [x] Alinhada à constituição 1.1.0 (o módulo `Replay` já está previsto). **Atenção para o plano:** o Replay lê eventos (Webhooks), execuções (Requests) e a árvore (Collections) só por contratos, e envia pelo executor do Requests via contrato. Não há acesso direto às tabelas desses módulos.
