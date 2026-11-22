# Research — 005 Mock Server

## R1 — Matcher próprio vs. o roteamento do ASP.NET
- **Decisão:** um `RoutePattern`/`RouteMatcher` próprio, puro e testável, sobre o caminho capturado pelo catch-all.
- **Alternativa:** registrar dinamicamente endpoints no ASP.NET (`EndpointDataSource` customizado). Seria rápido, mas misturaria rotas de usuário com rotas da API, a regra de especificidade (com condições e `priority`) não é a do ASP.NET, e a invalidação ficaria complexa.

## R2 — Cache das regras
- **Decisão:** `IMemoryCache` com chave versionada (`RulesVersion`).
- **Alternativas:**
  - Redis (está na stack, mas o dado é pequeno e a invalidação por versão funciona igual em várias instâncias, porque cada uma lê a versão do banco a cada chamada);
  - sem cache (200 regras com jsonb por chamada arriscaria o SC-001).

## R3 — Segredos fora do mock
- **Decisão:** `GetPublicAsync` no contrato, que filtra no provider sem decifrar nada.
- **Alternativa:** filtrar no Mocks depois do `GetAsync` (decifraria segredos à toa, e uma chave perdida derrubaria o mock).

## R4 — Atraso com TimeProvider
- **Decisão:** `Task.Delay(delay, timeProvider, ct)`. Nos testes, o `FakeTimeProvider` permite provar o atraso de forma determinística.
- **Alternativa:** `Task.Delay` com o relógio real (teste lento e instável).

## R5 — Registro de chamadas
- **Decisão:** uma tabela própria `mock_calls`, com o mesmo formato de captura do Webhooks mais a resposta.
- **Alternativa:** reutilizar `captured_events` (outro módulo; violaria o princípio II).

## R6 — Status por template
- **Decisão:** permitir, com fallback para 500 e o motivo registrado. Isso viabiliza `?status=503` para testes de erro.
- **Alternativa:** só status fixo (menos flexível, e o pedido de "resposta dinâmica" cobre esse caso).
