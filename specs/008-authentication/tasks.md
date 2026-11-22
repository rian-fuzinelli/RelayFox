# Tasks — 008 Autenticação

- [x] T001 Shared: `ErrorType.Unauthorized`/`Forbidden` → 401/403 em `ResultExtensions` + testes unitários.
- [x] T002 [US1] Módulo `Identity`: `User`, `RefreshToken` (família), configurações e erros — `Modules/Identity/Domain`, `Persistence`.
- [x] T003 [US1] JWT: options `Auth:*` validadas, emissão de token, `AddAuthentication().AddJwtBearer()` com `access_token` para `/hubs/*`, `ICurrentUser` — `Modules/Identity/`.
- [x] T004 [US1] Endpoints `register`/`login`/`refresh`/`logout` e `GET /api/me` + validators + testes de integração (rotação, reuso que revoga a família, logout).
- [x] T005 [US2] `WorkspaceMember` e `ApiKey` (+ configurações) e `IWorkspaceAccess` autorizando por membro ou chave; `WorkspaceRef.Role`.
- [x] T006 [US2] `POST /api/workspaces` exige login e cria o dono; `GET /api/workspaces`; `DELETE /api/workspaces/{token}` (dono).
- [x] T007 [US3] Membros: convidar, listar, remover, sair (403 para membro) + testes.
- [x] T008 [US4] Chaves de API: criar (valor uma vez), listar, revogar, uso via `X-Api-Key` + testes.
- [x] T009 Migration `AddIdentity` + teste SC-002 (nada em texto puro).
- [x] T010 Testes existentes autenticados: a factory registra um usuário e `ConfigureClient` injeta o Bearer; o cliente do hub da Timeline envia o token.
- [x] T011 SC-001: teste que percorre os endpoints de workspace sem credencial → 401; hub da Timeline sem JWT recusado.
- [x] T012 Quickstart, spec "Implementada", gate final e PR.
