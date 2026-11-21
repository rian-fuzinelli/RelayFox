# Spec 002 — Request Studio

**Status:** Implementada · **Data:** 2026-11-21 · **Constituição:** 1.0.0 · **Módulo:** `Requests`

## Contexto
O desenvolvedor precisa montar uma requisição HTTP (método, URL, headers, query e body), disparar e ver a resposta completa: status, headers, body, tempo e tamanho. Isso é o que ferramentas como o Postman fazem, mas aqui a execução acontece pelo servidor do RelayFox, e cada execução fica guardada como histórico. Esse histórico é a matéria-prima do Event Inspector para requisições e, depois, do Replay e da Timeline.

Como não há login, um **workspace**, identificado por um token imprevisível, é dono das requisições salvas e das execuções. É o mesmo modelo de acesso da inbox (spec 001), e servirá de base para Collections e Environments.

Como quem dispara é o servidor, a execução **só pode alcançar endereços públicos**, para evitar SSRF contra a rede interna onde o RelayFox estiver hospedado.

## User stories

### P1 — Executar uma requisição avulsa
Como desenvolvedor, quero montar uma requisição e executá-la para ver a resposta completa.

- **Dado** um workspace válido, **quando** envio método, URL, headers, query e body e mando executar, **então** recebo status, headers, body, tempo total (ms) e tamanho da resposta.
- **Dado** um destino que não responde dentro do timeout, **quando** executo, **então** recebo um resultado de falha do tipo `timeout`, com o tempo decorrido.
- **Dado** um host que não resolve ou recusa a conexão, **quando** executo, **então** recebo um resultado de falha com o tipo do erro (`dns`, `connection_refused`, `tls`…), e não um erro genérico.
- **Dado** uma URL que aponta para um endereço privado, de loopback, link-local ou de metadata de nuvem (diretamente, via DNS ou via redirect), **quando** executo, **então** a execução é bloqueada antes de qualquer conexão e eu recebo o motivo.

### P2 — Histórico de execuções
Como desenvolvedor, quero rever as execuções anteriores com request e response completos.

- **Dado** um workspace com execuções, **quando** listo o histórico, **então** vejo as execuções da mais recente para a mais antiga, com método, URL, status, duração e tamanho, com paginação.
- **Dado** uma execução, **quando** abro o detalhe, **então** vejo exatamente o request enviado e a response recebida (ou a falha), com o body formatado conforme o content-type, como no Event Inspector.

### P3 — Salvar requisições para reutilizar
Como desenvolvedor, quero salvar requisições com um nome para executá-las de novo sem remontá-las.

- **Dado** um workspace, **quando** salvo uma requisição com nome, **então** ela aparece na lista de requisições salvas do workspace.
- **Dado** uma requisição salva, **quando** a edito ou a excluo, **então** a mudança vale apenas dali em diante; as execuções antigas não mudam.
- **Dado** uma requisição salva, **quando** mando executá-la, **então** a execução é gravada no histórico com referência à requisição de origem.

## Requisitos funcionais
- **FR-001** O sistema MUST criar um workspace com token imprevisível (resistente a adivinhação e enumeração).
- **FR-002** Todo acesso ao Request Studio MUST exigir o token do workspace. Workspace inexistente → 404. Recursos de outro workspace MUST NOT ser visíveis (→ 404).
- **FR-003** O sistema MUST executar requisições com os métodos GET, POST, PUT, PATCH, DELETE, HEAD e OPTIONS, com headers arbitrários, query params e body (texto ou binário em base64) com content-type.
- **FR-004** A URL MUST ser absoluta, com esquema `http` ou `https`. Caso contrário → erro de validação.
- **FR-005** Antes de conectar, o sistema MUST resolver o host e bloquear a execução se **qualquer** endereço resolvido for loopback, rede privada (RFC 1918, ULA IPv6), link-local, CGNAT, multicast, não especificado ou de metadata de nuvem. A conexão MUST usar o endereço que foi validado, o que evita DNS rebinding.
- **FR-006** O sistema MUST seguir redirects (no máximo 5, configurável) e validar cada destino pela regra da FR-005. A opção "não seguir redirects" MUST estar disponível por execução.
- **FR-007** Uma allowlist configurável de hosts e redes MUST permitir liberar destinos internos de forma explícita. Ela é vazia por padrão.
- **FR-008** Cada execução MUST ter timeout (padrão de 30 s, configurável, com máximo de 120 s) e respeitar o cancelamento do cliente.
- **FR-009** O body da resposta MUST ser lido até um limite configurável (padrão de 5 MB). Acima do limite, a execução é registrada com o body truncado e indicação `truncated = true`.
- **FR-010** O resultado MUST incluir: status, reason phrase, headers da resposta (com múltiplos valores), body bruto, content-type, tamanho, duração total em ms, versão HTTP, a URL final (depois dos redirects) e a cadeia de redirects.
- **FR-011** Falhas de transporte MUST ser registradas como execução com `outcome` tipado (`timeout`, `dns`, `connection_refused`, `tls`, `blocked_destination`, `too_many_redirects`, `network`) e mensagem. Um destino bloqueado é registrado, mas sem nenhuma conexão aberta.
- **FR-012** Toda execução, bem-sucedida ou não, MUST ser gravada no histórico do workspace com o request efetivamente enviado e o resultado.
- **FR-013** O sistema MUST listar o histórico paginado (mais recente primeiro) e mostrar o detalhe de cada execução, com o formato de exibição do body (json/xml/form/text/binary/empty).
- **FR-014** O sistema MUST permitir criar, listar, obter, editar e excluir requisições salvas (nome obrigatório, de 1 a 200 caracteres) dentro do workspace, e executar uma requisição salva.
- **FR-015** O sistema MUST publicar um evento de integração `RequestExecuted` a cada execução, para outros módulos consumirem (Timeline, Replay).
- **FR-016** Headers sensíveis da requisição (`Authorization`, `Cookie`, `Proxy-Authorization` e os nomes configurados) MUST ser gravados no histórico com o valor mascarado. A requisição salva mantém o valor original, porque precisa reenviá-lo.

## Entidades-chave
- **Workspace**: token, data de criação. É dono das requisições salvas e das execuções.
- **SavedRequest**: pertence a um Workspace; nome, método, URL, headers, query, body e content-type, opção de seguir redirects, datas de criação e de atualização.
- **RequestExecution**: pertence a um Workspace; referência opcional a uma SavedRequest; snapshot do request enviado (com headers sensíveis mascarados); outcome; resultado da response (status, headers, body, tamanho, truncado, versão, URL final, redirects); início e duração.

## Premissas (padrões configuráveis)
- Timeout padrão de 30 s, com máximo de 120 s.
- Limite do body da resposta: 5 MB. Limite do body da requisição: 1 MB.
- No máximo 5 redirects.
- Allowlist vazia.
- Os workspaces não expiram. O histórico fica guardado enquanto o workspace existir; a limpeza fica para depois.

## Critérios de sucesso
- **SC-001** O overhead do RelayFox (duração total menos o tempo de resposta do destino) tem p95 abaixo de 50 ms em ambiente local.
- **SC-002** 100% das tentativas de acessar endereços bloqueados, diretamente, por DNS ou por redirect, são barradas sem que nenhuma conexão TCP seja aberta para o destino interno (verificado em teste).
- **SC-003** 100% das execuções aparecem no histórico, inclusive as falhas e os bloqueios.
- **SC-004** Todos os cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- URL relativa, com esquema `ftp:` ou `file:`, ou sem host → 400.
- Host que resolve para endereços públicos e privados ao mesmo tempo → bloqueado.
- Redirect de um destino público para `http://127.0.0.1` ou `169.254.169.254` → bloqueado e registrado como `blocked_destination`.
- Endereços IPv4 mapeados em IPv6 (`::ffff:10.0.0.1`), IPs em notação decimal ou octal (`http://2130706433`) → normalizados e bloqueados.
- Resposta sem body, `204` ou `HEAD` → body vazio.
- Resposta binária → apenas base64. Resposta gzip/brotli → descomprimida, com o content-encoding original registrado.
- Resposta acima do limite → truncada e marcada.
- Mais redirects que o limite → `too_many_redirects`.
- Cliente cancela durante a execução → a execução é abortada e não é gravada. Só os timeouts do servidor viram registro (`timeout`).
- Workspace inexistente ou token malformado → 404. Requisição salva de outro workspace → 404.
- Execução de uma requisição salva que foi excluída → 404.

## Fora de escopo
- Variáveis e environments (`{{baseUrl}}`): feature Environment Manager.
- Organizar em pastas ou projetos: feature Collections.
- Replay de execuções: feature Replay Engine.
- Autenticação assistida (OAuth flows, AWS SigV4), scripts de pré e pós-requisição, testes e asserções.
- Protocolos não HTTP (WebSocket, gRPC, GraphQL dedicado).
- Execução a partir do navegador do usuário (para alcançar o localhost dele).
- Login de usuário e compartilhamento de workspaces.

## Decisões de esclarecimento (2026-11-21)
- Isolamento: **token de workspace**.
- Destinos: **só endereços públicos**, com allowlist configurável.
- Histórico: **sim**, toda execução é gravada.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente (as 3 dúvidas foram respondidas).
- [x] Alinhada à constituição 1.0.0. **Atenção para o plano:** o Workspace é um conceito transversal (Requests, Collections e Environments vão usá-lo). O plano precisa decidir onde ele mora, possivelmente com uma emenda MINOR que adicione o módulo `Workspaces`.
