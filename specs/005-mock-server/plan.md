# Plano técnico — 005 Mock Server

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-21

## Resumo
O novo módulo `Mocks` guarda `MockServer`, `MockRule` e `MockCall`. A URL pública `/mock/{token}/{**path}` segue este caminho:
1. resolve o mock server pelo token;
2. carrega as regras ativas, compiladas e cacheadas em memória por `(mockServerId, rulesVersion)`;
3. escolhe a mais específica com um `RouteMatcher` puro;
4. renderiza status, headers e body com o `PlaceholderTemplate` da spec 003;
5. espera o atraso (via `TimeProvider`, cancelável);
6. responde, grava a `MockCall` e publica `MockCallReceived`.

As variáveis vêm do `Environments` por um novo método de contrato que devolve **só as não secretas**.

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Cache com `IMemoryCache` (parte do runtime) para as regras compiladas; nada novo. |
| II. Vertical Slices | ⚠️→✅ | `RawRequestReader` (hoje interno do Webhooks) **migra para `Shared/Http`**, porque o Mocks precisa ler o body bruto com limite. O Mocks consome o Environments só via `IVariableScopeProvider.GetPublicAsync`. |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | `MockErrors`: NotFound, RuleNotFound, NameConflict, InvalidPattern, ForbiddenResponseHeader, LimitExceeded. "Nenhuma regra casou" **não** é erro: é um resultado de domínio (`MatchResult.Unmatched`) que vira o 404 do FR-007. |
| V. FluentValidation | ✅ | Validators do mock server e da regra (método, padrão, status, headers proibidos, base64, `delayMs`). |
| VI. Testes | ✅ | Testes unitários do `RouteMatcher` (tabela de especificidade, SC-002) e de integração com o relógio fake para o atraso. |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Shared/Http/RawRequestReader.cs        ← movido de Modules/Webhooks/Features/CaptureWebhook
Shared/Templating/PlaceholderTemplate.cs (aceita sufixo ".*" no nome do placeholder)
Modules/Environments/Contracts/IVariableScopeProvider.cs  + GetPublicAsync(workspaceId, environmentName?)
Modules/Mocks/
  Contracts/MockCallReceived.cs
  Domain/MockServer.cs, MockRule.cs, MockCall.cs, MockErrors.cs
         RoutePattern.cs        parse e validação de "/orders/{id}/*"; Match(path) → parâmetros
         RouteMatcher.cs        escolhe a regra (FR-006) a partir de uma lista de CompiledRule
         ResponseRenderer.cs    aplica o PlaceholderTemplate (variáveis + request.*) e informa os ausentes
  Persistence/MocksConfiguration.cs
  Runtime/
    CompiledRuleCache.cs        IMemoryCache por (serverId, rulesVersion)
    MockEndpoint.cs             /mock/{token}/{**path}
    MockRequestHandler.cs       orquestra ler → casar → renderizar → atrasar → responder → gravar → publicar
  Features/
    MockServers/  Create, List, Get, Update (nome + environment), Delete
    Rules/        Create, List, Get, Update, Delete
    Calls/        List (cursor), Get
  MocksModule.cs
```

## Design do matching (`RoutePattern` + `RouteMatcher`)
- **Normalização do caminho:** sem a barra final, segmentos decodificados com `Uri.UnescapeDataString`. A comparação de literais diferencia maiúsculas.
- **`RoutePattern`:**
  - segmentos `Literal(x)`, `Param(name)` e `Wildcard` (só no fim);
  - parâmetros únicos com nome válido;
  - `{}`, `{a}{b}` num mesmo segmento, `*` no meio ou `**` → `InvalidPattern`.
- **Casar:** com curinga, exige pelo menos os segmentos anteriores e junta o resto em `*`; sem curinga, o número de segmentos tem de ser igual.
- **Ordem de especificidade** (`SpecificityKey`, comparada em sequência):
  1. número de literais (desc);
  2. tem curinga (asc);
  3. número de condições (desc);
  4. método específico antes de `ANY`;
  5. `priority` (asc);
  6. `CreatedAt` (asc).
- **Condições:** os headers comparam o nome sem diferenciar maiúsculas e o valor exato (qualquer valor do header pode bater). A query compara o primeiro valor.

## Resposta e template
- **Lookup do template:**
  - `request.*` primeiro (method, path, `path.<p>`, `path.*`, `query.<k>`, `header.<h>`, body);
  - depois as variáveis públicas (globais, sobrescritas pelo environment associado).
- **Segredos:** nunca entram no lookup, porque o `GetPublicAsync` não os carrega (FR-009). Um nome secreto fica igual a um ausente: literal, e listado em `missingVariables` (FR-010).
- **Status:** é um template (ex.: `{{request.query.status}}`). Se o resultado não for um inteiro entre 100 e 599, cai para 500 e o motivo é registrado.
- **Body em base64:** é decodificado e não passa por substituição.
- **204 e 304:** o body é omitido, e o fato fica registrado.
- **Headers proibidos na regra** (validator): `Content-Length`, `Transfer-Encoding`, `Connection`, `Keep-Alive`, `Upgrade`, `Trailer`, `TE`.

## Atraso e cancelamento
`await Task.Delay(TimeSpan.FromMilliseconds(delayMs), timeProvider, requestAborted)`. Se o cliente cancelar, a chamada é gravada com `Outcome = cancelled` e status 499, usando `CancellationToken.None` só nessa gravação, e nada é escrito na resposta.

## Cache das regras
`MockServer.RulesVersion` (int) é incrementado a cada criação, edição ou exclusão de regra. A chave do cache é `mock-rules:{id}:{version}`, com expiração deslizante de 10 min. Uma requisição ao mock faz **uma consulta** (mock server pelo token, com a versão) e só busca as regras em caso de miss. Isso atende o SC-001.

## Erros
| Error | Código | HTTP |
|---|---|---|
| NotFound / RuleNotFound / CallNotFound | `mocks.not_found` / `mocks.rule_not_found` / `mocks.call_not_found` | 404 |
| NameConflict | `mocks.name_conflict` | 409 |
| InvalidPattern | `mocks.invalid_pattern` | 400 |
| ForbiddenResponseHeader | `mocks.forbidden_response_header` | 400 |
| LimitExceeded | `mocks.limit_exceeded` | 400 |

A URL pública não usa ProblemDetails: token inexistente → 404 sem corpo especial; nenhuma regra → 404 JSON do FR-007; body grande → 413.

## Testes (mapeados aos FRs)
- **Unitários:**
  - `RoutePattern`: parse válido e inválido, decode, barra final, curinga;
  - `RouteMatcher`: tabela com cerca de 15 casos de especificidade (SC-002), condições, `ANY`, desativadas, empates por `priority` e `CreatedAt`;
  - `ResponseRenderer`: `request.*`, variável, secreta tratada como ausente, status por template, base64 intacto;
  - `PlaceholderTemplate`: `.*` aceito;
  - validators.
- **Integração:**
  - CRUD de mock servers e regras, com isolamento;
  - URL pública: regra casada com os headers `X-RelayFox-Mock`, não casada → 404 unmatched, token inválido → 404, 413;
  - template com variáveis globais e do environment associado; segredo não aparece (SC-004);
  - atraso: a resposta não chega antes de avançar o relógio fake e chega depois (SC-003 com tempo controlado);
  - cancelamento → registro 499;
  - edição de regra invalida o cache;
  - registro de chamadas paginado e detalhe;
  - `MockCallReceived` publicado;
  - excluir o mock server → URL 404 e chamadas apagadas;
  - SC-001: 200 regras, p95 do overhead abaixo de 30 ms.

## SignalR
Não se aplica nesta feature: a transmissão em tempo real virá com a Timeline, que vai consumir `MockCallReceived`.

## Constitution Check (depois do design)
Sem violações, depois da migração do `RawRequestReader` para `Shared/Http`.

## Próximo passo
`/spec-pattern-tasks`
