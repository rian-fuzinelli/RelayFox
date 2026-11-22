# Spec 008 — Autenticação, membros e chaves de API

**Status:** Implementada · **Data:** 2026-11-22 · **Constituição:** 1.1.0 · **Módulos:** `Identity` (novo) e `Workspaces`

## Contexto
Hoje, quem conhece o token de um workspace tem acesso total a ele: o token na URL é a credencial. Isso basta para uso local, mas não para um produto compartilhado. Esta spec introduz:
- **contas de usuário** com e-mail e senha;
- **sessões com JWT**: um token de acesso curto e um refresh token rotativo;
- **workspaces com dono e membros** convidados;
- **chaves de API** por workspace, para scripts e CI, que podem ser revogadas.

As URLs públicas de captura (`/in/{token}`) e de mock (`/mock/{token}`) continuam sem login, porque são chamadas por sistemas de terceiros. As inboxes avulsas (`/api/inboxes/...`) continuam acessíveis pelo token da inbox.

## User stories

### P1 — Criar conta e entrar
- **Dado** um e-mail novo, **quando** me cadastro com uma senha válida, **então** recebo um token de acesso e um refresh token.
- **Dado** uma conta, **quando** entro com a senha certa, **então** recebo os tokens; com a senha errada, recebo 401 com a mesma mensagem de e-mail inexistente.
- **Dado** um refresh token válido, **quando** peço a renovação, **então** recebo um novo par e o refresh token antigo deixa de valer.
- **Dado** um refresh token já usado, **quando** ele é reapresentado, **então** recebo 401 e toda a família de tokens daquela sessão é revogada.
- **Dado** que saio (logout), **quando** uso o refresh token de novo, **então** recebo 401.

### P2 — Meus workspaces
- **Dado** que estou logado, **quando** crio um workspace, **então** sou o dono dele.
- **Dado** que estou logado, **quando** listo os meus workspaces, **então** vejo os que possuo e os de que sou membro, com o meu papel.
- **Dado** um workspace de que não sou membro, **quando** acesso qualquer rota dele, **então** recebo 404.
- **Dado** uma requisição sem credencial, **quando** acesso uma rota de workspace, **então** recebo 401.

### P3 — Convidar membros
- **Dado** que sou dono, **quando** convido um usuário cadastrado pelo e-mail, **então** ele passa a ser membro e vê o workspace na lista dele.
- **Dado** que sou membro, **quando** tento convidar, remover alguém ou apagar o workspace, **então** recebo 403.
- **Dado** que sou membro, **quando** saio do workspace, **então** perco o acesso.
- **Dado** um e-mail sem conta, **quando** o dono convida, **então** recebe 404 (não há envio de e-mail nesta spec).

### P4 — Chaves de API
- **Dado** que sou dono, **quando** crio uma chave de API com um nome, **então** recebo o valor completo **uma única vez**; depois, só o prefixo fica visível.
- **Dado** uma chave válida no header `X-Api-Key`, **quando** chamo qualquer rota de gestão daquele workspace sem login, **então** a chamada funciona com o papel de membro.
- **Dado** uma chave revogada ou de outro workspace, **quando** a uso, **então** recebo 401 ou 404, respectivamente.

## Requisitos funcionais
- **FR-001** O sistema MUST permitir cadastro com e-mail (único, sem diferenciar maiúsculas) e senha de 10 a 128 caracteres. A senha é guardada só como hash.
- **FR-002** O login MUST devolver um token de acesso (JWT assinado, 15 min) e um refresh token opaco (30 dias). Credenciais inválidas → 401 com mensagem genérica.
- **FR-003** O refresh MUST rotacionar o token. A reutilização de um refresh token já trocado MUST revogar todos os refresh tokens da mesma família. O logout revoga o refresh token informado.
- **FR-004** O sistema MUST expor `GET /api/me`, com id, e-mail e data de cadastro.
- **FR-005** Todas as rotas `/api/workspaces/{token}/...` MUST exigir uma credencial: JWT de um membro ou `X-Api-Key` válida do workspace. Sem credencial → 401; com credencial sem acesso → 404.
- **FR-006** Criar um workspace MUST exigir login, e quem cria vira **dono**. `GET /api/workspaces` lista os workspaces do usuário, com o papel.
- **FR-007** O dono MUST poder convidar (por e-mail de usuário existente), listar e remover membros. Um membro MAY sair do workspace. O dono não pode sair nem ser removido. Ações de dono feitas por um membro → 403.
- **FR-008** O dono MUST poder apagar o workspace.
- **FR-009** O dono MUST poder criar (até 10 ativas), listar e revogar chaves de API. O valor é mostrado só na criação e guardado só como hash; a listagem mostra nome, prefixo, criação e último uso.
- **FR-010** Uma chave de API MUST dar acesso de **membro** às rotas daquele workspace, sem login. Ações de dono por chave → 403.
- **FR-011** O hub `/hubs/timeline` MUST aceitar o JWT (query `access_token`) ou a chave de API, com as mesmas regras do FR-005.
- **FR-012** As URLs públicas `/in/...` e `/mock/...` e as rotas de inbox avulsa `/api/inboxes/...` MUST continuar funcionando sem login.
- **FR-013** Workspaces criados antes desta spec, sem dono, MUST deixar de ser acessíveis. Não há migração de posse, porque ainda não há dados em produção.

## Entidades-chave
- **User**: e-mail, hash da senha, datas.
- **RefreshToken**: pertence a um usuário; hash, família, expiração, uso e revogação.
- **WorkspaceMember**: usuário + workspace + papel (`owner` ou `member`).
- **ApiKey**: pertence a um workspace; nome, prefixo, hash, criação, último uso, revogação.

## Critérios de sucesso
- **SC-001** 100% das rotas de workspace recusam requisições sem credencial (verificado por teste que percorre os endpoints mapeados).
- **SC-002** Nenhuma senha, refresh token ou chave de API é gravada em texto (verificado por teste no banco).
- **SC-003** A reutilização de um refresh token revoga a família (verificado por teste).
- **SC-004** Todos os testes existentes continuam verdes, agora autenticados.

## Edge cases
- E-mail com maiúsculas ou espaços → normalizado; um duplicado → 409.
- JWT expirado → 401; JWT válido de um usuário removido de um workspace → 404 naquele workspace.
- O dono convida a si mesmo ou alguém que já é membro → 409.
- Chave de API e JWT juntos → vale o JWT.
- Workspace apagado → membros, chaves e todos os dados dos módulos ficam inacessíveis. A limpeza física dos dados dos módulos fica para a retenção.

## Fora de escopo
- Envio de e-mail (convite, verificação, recuperação de senha).
- Login social (GitHub, Google) e 2FA.
- Transferência de posse e papéis além de dono e membro.
- Interface gráfica.

## Decisões de esclarecimento (2026-11-22)
- Login: **e-mail e senha + JWT**.
- Workspaces: **dono + membros convidados**.
- O token atual: **vira identificador na URL**. O acesso passa a exigir JWT ou **chave de API** revogável.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
