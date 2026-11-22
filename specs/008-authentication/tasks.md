# Tasks — 008 Autenticação

- [ ] T001 Shared: `ErrorType.Unauthorized`/`Forbidden` → 401/403 em `ResultExtensions` + testes unitários.
- [ ] T002 [US1] Módulo `Identity`: `User`, `RefreshToken` (família), configurações e erros — `Modules/Identity/Domain`, `Persistence`.
- [ ] T003 [US1] JWT: options `Auth:*` validadas, emissão de token, `AddAuthentication().AddJwtBearer()` com `access_token` para `/hubs/*`, `ICurrentUser` — `Modules/Identity/`.
- [ ] T004 [US1] Endpoints `register`/`login`/`refresh`/`logout` e `GET /api/me` + validators + testes de integração (rotação, reuso que revoga a família, logout).
- [ ] T005 [US2] `WorkspaceMember` e `ApiKey` (+ configurações) e `IWorkspaceAccess` autorizando por membro ou chave; `WorkspaceRef.Role`.
- [ ] T006 [US2] `POST /api/workspaces` exige login e cria o dono; `GET /api/workspaces`; `DELETE /api/workspaces/{token}` (dono).
- [ ] T007 [US3] Membros: convidar, listar, remover, sair (403 para membro) + testes.
- [ ] T008 [US4] Chaves de API: criar (valor uma vez), listar, revogar, uso via `X-Api-Key` + testes.
- [ ] T009 Migration `AddIdentity` + teste SC-002 (nada em texto puro).
- [ ] T010 Testes existentes autenticados: a factory registra um usuário e `ConfigureClient` injeta o Bearer; o cliente do hub da Timeline envia o token.
- [ ] T011 SC-001: teste que percorre os endpoints de workspace sem credencial → 401; hub da Timeline sem JWT recusado.
- [ ] T012 Quickstart, spec "Implementada", gate final e PR.
