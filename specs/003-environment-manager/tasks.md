# Tasks — 003 Environment Manager

**Fontes:** [spec.md](spec.md) · [plan.md](plan.md) · [data-model.md](data-model.md) · [contracts/](contracts/)

**Formato:** `- [ ] Txxx [P?] [USx?] descrição — caminho`. US1 = executar com variáveis, US2 = gerenciar, US3 = preview, US4 = requisição salva com environment.

**Pronto (vale para toda tarefa):** o critério da tarefa é atendido **e** `dotnet build RelayFox.API.slnx` e `dotnet test --solution RelayFox.API.slnx` estão verdes.

As fases seguem a estrutura obrigatória da skill, adaptada (fase da skill → equivalente aqui).

## Fase 1 — Setup
- [x] T001 Adicionar `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` (10.0.x) ao `Directory.Packages.props` e à API — `Directory.Packages.props`, `RelayFox.API.csproj`.
- [x] T002 Fazer `RelayFoxDbContext` implementar `IDataProtectionKeyContext` e registrar `AddDataProtection().SetApplicationName("RelayFox").PersistKeysToDbContext<RelayFoxDbContext>()` — `Shared/Persistence/RelayFoxDbContext.cs`, `Program.cs`.

## Fase 2 — Shared
- [x] T003 Adicionar `Metadata` opcional a `Error` e mapeá-lo como extensões em `ToProblem()`; testes (o código existente continua igual) — `Shared/Results/Error.cs`, `Shared/Results/ResultExtensions.cs`, `tests/RelayFox.UnitTests/Shared/ResultExtensionsTests.cs`.
- [x] T004 Criar `PlaceholderTemplate` (parse com cache; `Render(lookup)` → `Real`, `Masked`, `Used`, `Missing`; escape `\{{`; uma passada) e testes TDD com ~25 casos — `Shared/Templating/PlaceholderTemplate.cs`, `tests/RelayFox.UnitTests/Shared/PlaceholderTemplateTests.cs`.
- [x] T005 [P] Teste de performance do template (SC-002): 50 placeholders, 500 variáveis, p95 < 5 ms em 200 renderizações — `tests/RelayFox.UnitTests/Shared/PlaceholderTemplatePerformanceTests.cs`.

## Fase 3 — Domínio
- [x] T006 [P] [US2] Criar `Variable`, `VariableSetKind`, `VariableSet` (`CreateGlobal`, `CreateEnvironment`, `Rename`, `ReplaceVariables(incoming, protect)` com a regra "secret + value null mantém o anterior") e `EnvironmentErrors`; testes — `Modules/Environments/Domain/`, `tests/RelayFox.UnitTests/Environments/VariableSetTests.cs`.
- [x] T007 [P] [US2] Criar `SecretProtector` (Protect/TryUnprotect via `IDataProtectionProvider`, purpose versionado); teste com `EphemeralDataProtectionProvider` — `Modules/Environments/Security/SecretProtector.cs`, `tests/RelayFox.UnitTests/Environments/SecretProtectorTests.cs`.
- [x] T008 [US1] Criar o contrato `IVariableScopeProvider`, `VariableScope` e `ScopedVariable` — `Modules/Environments/Contracts/`.
- [x] T009 [US1] Adicionar `HttpRequestSpec.BodyEncoding`; propagar em `RequestDefinition.ToSpec()`, `SavedRequestMapper` e builders de teste — `Modules/Requests/Domain/HttpRequestSpec.cs`, `Modules/Requests/Features/**`, `tests/**`.
- [x] T010 [US1] Criar `RequestTemplateResolver` (aplica o template a URL, headers, query e body texto; devolve `ResolvedRequest(Real, Masked, Used, Missing)`) e testes — `Modules/Requests/Templating/RequestTemplateResolver.cs`, `tests/RelayFox.UnitTests/Requests/RequestTemplateResolverTests.cs`.
- [x] T011 [US1] Adicionar `EnvironmentName` e `Template` a `RequestExecution` (o input passa a carregar a spec real, a mascarada e o template) e ao `RequestExecuted`; ajustar testes — `Modules/Requests/Domain/RequestExecution.cs`, `Modules/Requests/Contracts/RequestExecuted.cs`.

## Fase 4 — EF Core e Migrations
- [x] T012 [US2] Criar `VariableSetConfiguration` (schema `environments`, variables em jsonb, kind como string, índices únicos parciais) — `Modules/Environments/Persistence/VariableSetConfiguration.cs`.
- [x] T013 Mapear `BodyEncoding` (default `'text'`), `EnvironmentName` e o complex type opcional `Template` em `RequestsMapping` — `Modules/Requests/Persistence/RequestsMapping.cs`.
- [x] T014 Gerar a migration `AddEnvironments` (variable_sets, data_protection_keys e as colunas novas em requests). *Pronto:* não altera webhooks nem workspaces — `Shared/Persistence/Migrations/`.
- [x] T015 Teste de persistência: round-trip de VariableSet (global e environment, segredo como ciphertext), índices únicos (duplicado → `DbUpdateException`) e execução com Template e EnvironmentName — `tests/RelayFox.IntegrationTests/Environments/PersistenceTests.cs`.

## Fase 5 — Gerenciamento (equivale à "criação")
- [x] T016 [US2] Criar `VariableSetValidator` (nome, tamanho do valor, máximo de 500, duplicados sem diferenciar maiúsculas) e `EnvironmentBodyValidator`; testes unitários — `Modules/Environments/Features/VariableValidation.cs`, `tests/RelayFox.UnitTests/Environments/VariableValidatorTests.cs`.
- [x] T017 [US2] Criar as slices GetGlobals e ReplaceGlobals (cria o global sob demanda; resposta mascarada) e o `EnvironmentsModule` — `Modules/Environments/Features/Globals/`, `Modules/Environments/EnvironmentsModule.cs`, `Program.cs`.
- [x] T018 [US2] Criar as slices de environment: Create (409 por nome normalizado), List, Get, Update (rename + replace), Delete — `Modules/Environments/Features/Environments/`.
- [x] T019 [US2] Testes de integração do gerenciamento: CRUD, 409 sem diferenciar maiúsculas, manter segredo com `value: null`, 400 em secret novo sem valor, isolamento entre workspaces — `tests/RelayFox.IntegrationTests/Environments/EnvironmentManagementTests.cs`.

## Fase 6 — Resolução na execução (equivale à "captura"; núcleo da feature)
- [x] T020 [US1] Criar `VariableScopeProvider` (mescla environment sobre globais, decifra, `CryptographicException` → `SecretUnavailable`) — `Modules/Environments/VariableScopeProvider.cs`.
- [x] T021 [US1] Integrar no `RequestRunner` e no `ExecuteRequestHandler`: `?environment=` → scope → resolver → 400 com `missing` → revalidar URL e headers → executar a spec real → gravar a mascarada, o template e o nome do environment — `Modules/Requests/Features/ExecuteRequest/`.
- [x] T022 [US1] Expor `environmentName` e `template` no `ExecutionDetailResponse` e no summary — `Modules/Requests/Features/ExecutionDetail.cs`.
- [x] T023 [US1] Testes de integração: precedência environment > global; sem environment só globais; ausente → 400 com `missing`, histórico vazio e nenhum `RequestExecuted`; environment inexistente → 404; o destino recebe o valor real (via /echo); URL resolvida para metadata → `blocked_destination`; URL inválida depois da resolução → 400 — `tests/RelayFox.IntegrationTests/Environments/ExecuteWithEnvironmentTests.cs`.
- [x] T024 [US1] Teste SC-001: o valor secreto não aparece em nenhum JSON da API (execução, histórico, environment, preview) nem nas linhas `SELECT *` de `variable_sets` e `request_executions` — `tests/RelayFox.IntegrationTests/Environments/SecretLeakTests.cs`.
- [x] T025 [US1] Teste de chave perdida: segredo cifrado com outro provider → 500 `environments.secret_unavailable`, sem chegar ao TargetServer — `tests/RelayFox.IntegrationTests/Environments/SecretUnavailableTests.cs`.

## Fase 7 — Preview (equivale à "consulta")
- [x] T026 [US3] Criar a slice PreviewRequest (`POST .../previews` e `GET .../requests/{id}/preview`, com `?environment=`) — `Modules/Requests/Features/PreviewRequest/`.
- [x] T027 [US3] Testes: preview mascarado com `usedVariables`; com ausentes lista `missingVariables` (200); preview de requisição salva; nada é gravado nem executado — `tests/RelayFox.IntegrationTests/Environments/PreviewTests.cs`.

## Fase 8 — Requisições salvas com environment (substitui SignalR: não se aplica, ver contracts/events.md)
- [x] T028 [US4] Aceitar `?environment=` no `ExecuteSavedRequest` — `Modules/Requests/Features/SavedRequests/QuerySavedRequests.cs`, `SavedRequestEndpoints.cs`.
- [x] T029 [US4] Testes: salva com placeholders executada com `staging` aplica o staging e grava `environmentName`; excluir o environment mantém o histórico; body base64 não recebe substituição — `tests/RelayFox.IntegrationTests/Environments/SavedRequestEnvironmentTests.cs`.

## Fase 9 — Testes finais e polish
- [ ] T030 Teste ponta a ponta: globais → staging com segredo → salvar requisição → preview → executar → histórico mascarado → trocar o segredo → nova execução usa o valor novo (FR-014) — `tests/RelayFox.IntegrationTests/Environments/EnvironmentEndToEndTests.cs`.
- [ ] T031 [P] Exemplos de environments no `RelayFox.API.http` — `RelayFox.API.http`.
- [ ] T032 Validar o quickstart manualmente, marcar a spec como Implementada e conferir que todos os FRs têm teste — `quickstart.md`, `spec.md`.

## Totais
| Fase | Tarefas | `[P]` |
|---|---|---|
| 1 Setup | 2 | 0 |
| 2 Shared | 3 | 1 |
| 3 Domínio | 6 | 2 |
| 4 EF Core | 4 | 0 |
| 5 Gerenciamento | 4 | 0 |
| 6 Resolução | 6 | 0 |
| 7 Preview | 2 | 0 |
| 8 Salvas | 2 | 0 |
| 9 Polish | 3 | 1 |
| **Total** | **32** | **4** |

## Paralelismo
- T005 (perf) corre junto com T006 e T007 depois de T004.
- T006 e T007 são independentes entre si; T008 → T010 → T011 em sequência (o resolver usa o contrato).
- As fases 7 e 8 dependem da 6; mexem em slices diferentes, mas compartilham o `RequestsModule.cs` e o `RequestRunner`, por isso ficam sequenciais.
