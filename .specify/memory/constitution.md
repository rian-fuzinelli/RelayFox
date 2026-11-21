# Constituição de Engenharia — RelayFox

**Versão:** 1.1.0 · **Ratificada:** 2026-11-21 · **Última emenda:** 2026-11-21

## Visão do produto

RelayFox é um laboratório completo para desenvolvedores testarem, monitorarem e depurarem APIs e Webhooks — combinando construção de requisições (estilo Postman), captura de webhooks (estilo webhook.site) e observabilidade, com experiência própria.

Funcionalidades do produto e módulo responsável:

| Funcionalidade | Módulo (slice) |
|---|---|
| Request Studio — construir e executar requisições HTTP | `Requests` |
| Webhook Inbox — URLs temporárias para receber webhooks | `Webhooks` |
| Event Inspector — headers, payloads, respostas e metadados | `Webhooks` (eventos) / `Requests` (execuções) |
| Replay Engine — reproduzir requisições e eventos anteriores | `Replay` |
| Mock Server — endpoints falsos para testes | `Mocks` |
| Collections — organizar requisições em projetos | `Collections` |
| Environment Manager — variáveis de dev, staging e produção | `Environments` |
| Timeline — histórico de execução dos eventos | `Timeline` |
| (transversal) Workspace — dono de requisições, collections e environments | `Workspaces` |

## Princípios

### I. Stack fixa
- MUST usar .NET 10, C# 14, ASP.NET Core Minimal APIs, EF Core + PostgreSQL (Npgsql), SignalR para atualizações em tempo real na UI e Redis para cache e filas leves.
- MUST registrar uma emenda nesta constituição antes de introduzir qualquer nova tecnologia (banco, fila, framework, biblioteca estrutural).
- **Justificativa:** uma stack enxuta e conhecida reduz custo cognitivo e operacional; novidades precisam provar valor explicitamente.

### II. Vertical Slice Architecture por módulos
- MUST organizar o código em módulos: `Workspaces`, `Requests`, `Webhooks`, `Mocks`, `Collections`, `Environments`, `Replay`, `Timeline`.
- Outros módulos MUST acessar `Workspaces` apenas pelo contrato público `Modules/Workspaces/Contracts` (ex.: `IWorkspaceAccess`).
- Cada slice MUST conter endpoint, request/response, validator, handler e mapeamento, juntos.
- MUST NOT haver acoplamento direto entre módulos; a comunicação ocorre via contratos públicos ou eventos (ex.: `Webhooks` publica `WebhookReceived`, consumido por `Timeline`; `Replay` usa contratos de `Requests`/`Webhooks`, nunca seus internals).
- Código compartilhado MUST ficar apenas em `Shared/` (infraestrutura, Result, abstrações).
- **Justificativa:** cada funcionalidade evolui isolada; mudanças ficam localizadas e o acoplamento é explícito.

### III. Clean Code
- MUST usar nomes expressivos e métodos pequenos; MUST NOT haver código morto ou comentários óbvios.
- Classes MUST ser `sealed` por padrão; DTOs MUST ser `record`.
- `Nullable` MUST estar habilitado e `TreatWarningsAsErrors` ligado.
- **Justificativa:** legibilidade e segurança de tipos previnem bugs antes da execução.

### IV. Result Pattern
- Erros de domínio MUST retornar `Result`/`Result<T>` com `Error` tipado (`Validation`, `NotFound`, `Conflict`, `Gone`, ...).
- Exceptions MUST ser usadas apenas para falhas realmente excepcionais, nunca para fluxo normal.
- Endpoints MUST mapear `Result` → `TypedResults`/`ProblemDetails`.
- **Justificativa:** fluxo de erro explícito, testável e com contrato HTTP previsível.

### V. Validação com FluentValidation
- Toda entrada externa MUST ser validada com FluentValidation via endpoint filter.
- MUST NOT haver validação ad-hoc dentro de handlers.
- **Justificativa:** validação uniforme, centralizada e testável isoladamente.

### VI. Testes automatizados
- Integração MUST usar xUnit + Testcontainers (PostgreSQL, Redis) com `WebApplicationFactory`.
- Regras de domínio MUST ter testes unitários.
- Nenhuma funcionalidade MUST ser entregue sem teste.
- **Justificativa:** testar contra infraestrutura real elimina falsos positivos de mocks de banco.

### VII. Gate de validação
- Ao final de CADA implementação o agente MUST executar `dotnet build` e `dotnet test`, e só avança/conclui com ambos verdes.
- Falhas MUST ser corrigidas; MUST NOT ser ignoradas, puladas ou silenciadas.
- **Justificativa:** o código principal permanece sempre compilável e verde.

## Restrições técnicas
- Async ponta a ponta; `CancellationToken` em todo I/O.
- Configuração via Options pattern (com validação na inicialização).
- Logs estruturados (sem interpolação de string em mensagens de log).
- `TimeProvider` para qualquer leitura de tempo (expiração de URLs de webhook, timeline, TTL de mocks).
- Payloads de webhooks/requisições armazenados com limite de tamanho configurável.

## Fluxo de desenvolvimento
`constitution → specify → plan → tasks → implement`

Cada feature vive em `specs/<NNN>-<slug>/` com `spec.md`, `plan.md`, `data-model.md`, `contracts/` e `tasks.md`.

## Governança
- Esta constituição prevalece sobre specs e planos; conflitos são resolvidos a favor dela.
- Emendas são versionadas em SemVer: MAJOR remove/redefine princípio, MINOR adiciona princípio/seção, PATCH esclarece texto.
- Toda emenda registra data (ISO 8601) e resumo no histórico abaixo.

## Histórico de emendas
| Versão | Data | Mudança |
|---|---|---|
| 1.0.0 | 2026-11-21 | Ratificação inicial: 7 princípios, visão do produto e mapa funcionalidade→módulo (inclui módulos `Replay` e `Timeline`). |
| 1.1.0 | 2026-11-21 | Adiciona o módulo transversal `Workspaces` (spec 002), acessado por outros módulos apenas via `Contracts`. |
