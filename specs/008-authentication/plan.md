# Plano técnico — 008 Autenticação

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-22

## Resumo
- Novo módulo **`Identity`**: usuários (senha com `PasswordHasher<T>`, do shared framework), JWT (`Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.14) e refresh tokens rotativos com família.
- **`Workspaces`** ganha membros, chaves de API e as rotas de dono.
- **Ponto único de autorização:** todas as rotas de workspace já passam por `IWorkspaceAccess.ResolveAsync(token)`, com 41 chamadas nos módulos. Ele passa a ler o usuário (`ClaimsPrincipal`) ou a `X-Api-Key` do `HttpContext` e só resolve o workspace se o chamador tiver acesso. **Nenhum outro módulo muda.**

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Pacote JwtBearer oficial; o `PasswordHasher` vem do shared framework; não usa o Identity EF Core completo. |
| II. Vertical Slices | ✅ | O `Identity` expõe só `ICurrentUser` (Contracts). O `Workspaces` guarda membros e chaves. Os outros módulos continuam usando `IWorkspaceAccess`. |
| IV. Result Pattern | ✅ | Novos `ErrorType.Unauthorized` (401) e `Forbidden` (403) no Shared. |
| V. FluentValidation | ✅ | Validators de cadastro, login, convite e chave. |
| VI. Testes | ✅ | A factory registra um usuário de teste e injeta o `Authorization` em todo `HttpClient` criado (`ConfigureClient`). Os 571 testes existentes rodam autenticados sem mudar. |

## Design
- **`ResolveAsync(token)`:**
  1. procura o workspace pelo token, que agora é identificador;
  2. sem usuário e sem chave → `Unauthorized`;
  3. usuário autenticado → exige `WorkspaceMember`, senão `NotFound`;
  4. chave → compara o SHA-256 com as chaves ativas do workspace e atualiza `LastUsedAt` no máximo uma vez por minuto; inválida → `Unauthorized`.
  - `WorkspaceRef` ganha `Role` (`owner`, `member` ou `api_key`), sem quebrar os construtores existentes, já que é um parâmetro opcional.
- **JWT:**
  - HS256 com `Auth:SigningKey` (≥ 32 bytes). Em Development sem chave configurada, usa uma chave efêmera com um aviso no log; em outros ambientes, a validação na inicialização falha.
  - Claims: `sub` (userId) e `email`. Duração de 15 min e clock skew de 30 s.
  - Para SignalR: `OnMessageReceived` lê `access_token` da query só nas rotas `/hubs/*`.
- **Refresh token:** 32 bytes aleatórios; grava o SHA-256, a `FamilyId`, a expiração, o `ReplacedBy` e a revogação. Reapresentar um token já trocado revoga a família inteira.
- **Chave de API:** `rfx_` + 32 bytes em Base64Url. Grava o prefixo (8 caracteres) e o SHA-256.
- **Rotas novas:**
  - `POST /api/auth/register`, `/login`, `/refresh` e `/logout`; `GET /api/me`;
  - `GET /api/workspaces` (os meus); `POST /api/workspaces` (exige login); `DELETE /api/workspaces/{token}` (dono);
  - `GET/POST /api/workspaces/{token}/members`; `DELETE /api/workspaces/{token}/members/{userId}` (dono, ou o próprio membro para sair);
  - `GET/POST /api/workspaces/{token}/api-keys`; `DELETE /api/workspaces/{token}/api-keys/{id}` (dono).
- **Apagar workspace:** remove o `Workspace`, com cascade para membros e chaves. Os dados dos módulos ficam órfãos, inacessíveis porque o token não resolve mais, e a retenção os limpa depois.

## Testes
- **Unitários:** chave de API (formato, hash, prefixo); regras de família do refresh token.
- **Integração:**
  - cadastro, login, refresh, rotação, reuso que revoga a família, logout e `/me`;
  - criação com dono, listagem dos meus workspaces, convite, 403 para membro, saída, remoção, apagar workspace;
  - chave de API: cria, usa, revoga, outro workspace, ação de dono → 403;
  - SC-001: percorre o `EndpointDataSource`, chama cada rota `/api/workspaces/{token}...` sem credencial e espera 401;
  - SC-002: consulta direta ao banco, sem texto puro;
  - hub com JWT e sem JWT.

## Constitution Check (depois do design)
Sem violações.

## Notas da implementação
- Um middleware (`UseWorkspaceCredentials`) devolve 401 para chamadas anônimas a `/api/workspaces/{token}/...` **antes** dos filtros de validação. Sem ele, um anônimo receberia 400 de validação e poderia descobrir o formato das rotas. O teste de varredura de rotas encontrou isso.
- A mesma varredura encontrou um bug antigo: o `RequestDefinitionValidator` lançava `ArgumentNullException` (500) com `url` ausente. Corrigido em `HttpRequestRules`, que agora aceita `null`.
- O `RelayFox.API.csproj` passou a excluir `.claude/**` da compilação, porque os worktrees das sessões paralelas ficam dentro do repositório.
- A listagem de membros ordena o dono primeiro, depois por data de entrada e por id, para não depender de empate de horário.
