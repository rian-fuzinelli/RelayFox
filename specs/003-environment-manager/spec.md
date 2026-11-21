# Spec 003 — Environment Manager

**Status:** Implementada · **Data:** 2026-11-21 · **Constituição:** 1.1.0 · **Módulo:** `Environments` (consumido por `Requests`)

## Contexto
No Request Studio (spec 002), cada requisição repete URLs, tokens e IDs fixos. Trocar de desenvolvimento para staging ou produção significa editar tudo à mão. O Environment Manager guarda **variáveis** por workspace e permite usá-las nas requisições com a sintaxe `{{nome}}`. Uma camada de **variáveis globais** do workspace é sobrescrita pelo **environment** escolhido na execução (ex.: `dev`, `staging`, `prod`).

Variáveis podem ser marcadas como **secretas**: o valor fica criptografado no banco, nunca volta em texto pela API e aparece como `***` no histórico de execuções. Uma variável usada mas não definida **bloqueia** a execução, para evitar que um `{{token}}` literal chegue a uma API real.

## User stories

### P1 — Executar com variáveis
Como desenvolvedor, quero escrever `{{baseUrl}}/orders` e `Bearer {{token}}` na requisição e executá-la escolhendo um environment.

- **Dado** a global `baseUrl=https://api.dev` e o environment `prod` com `baseUrl=https://api.prod`, **quando** executo com `environment=prod`, **então** a requisição vai para `https://api.prod/orders`.
- **Dado** que executo sem environment, **quando** a requisição usa `{{baseUrl}}`, **então** vale o valor global.
- **Dado** uma requisição que usa `{{token}}` e nenhuma camada define `token`, **quando** executo, **então** recebo 400 listando `token` como variável ausente, e nenhuma conexão é aberta nem execução é gravada.
- **Dado** a variável secreta `token=abc`, **quando** executo, **então** o destino recebe `Bearer abc`, e o histórico grava o template `Bearer {{token}}` e o valor resolvido mascarado (`Bearer ***`).

### P2 — Gerenciar environments e variáveis
Como desenvolvedor, quero criar, renomear e excluir environments e definir variáveis globais e por environment.

- **Dado** um workspace, **quando** crio o environment `staging`, **então** ele aparece na lista; nomes repetidos no mesmo workspace → 409.
- **Dado** um environment, **quando** substituo o conjunto de variáveis dele, **então** a próxima execução usa os valores novos; as execuções antigas não mudam.
- **Dado** uma variável secreta, **quando** leio o environment pela API, **então** o valor vem como `***` com `secret: true`; para trocar o valor, reenvio-o; para mantê-lo, envio `"value": null` com `secret: true`.

### P3 — Pré-visualizar a resolução
Como desenvolvedor, quero ver como a requisição fica depois da substituição, sem executá-la.

- **Dado** uma requisição com variáveis, **quando** peço o preview com um environment, **então** recebo a URL, os headers, a query e o body resolvidos, com os segredos mascarados, e a lista das variáveis usadas e das ausentes.

### P4 — Requisição salva com environment padrão
Como desenvolvedor, quero executar uma requisição salva escolhendo o environment na hora.

- **Dado** uma requisição salva com `{{baseUrl}}`, **quando** a executo com `environment=staging`, **então** as variáveis do `staging` são aplicadas e a execução registra qual environment foi usado.

## Requisitos funcionais
- **FR-001** O sistema MUST manter variáveis **globais** por workspace e **environments** nomeados (1 a 100 caracteres, únicos por workspace, sem diferenciar maiúsculas) com as próprias variáveis.
- **FR-002** O nome da variável MUST seguir `^[A-Za-z_][A-Za-z0-9_.-]{0,99}$` e ser único dentro da sua camada. O valor é texto de até 16 KB. No máximo 500 variáveis por camada.
- **FR-003** A resolução MUST seguir a precedência **environment escolhido > globais**.
- **FR-004** Os placeholders `{{nome}}` (espaços internos permitidos: `{{ nome }}`) MUST ser substituídos na URL, nos nomes e valores de headers, nas chaves e valores de query e no body **apenas quando o body for texto** (bodies em base64 ou binários não são alterados).
- **FR-005** A substituição MUST ser de **uma passada**: um valor que contém `{{x}}` não é reavaliado. Isso evita recursão e loops.
- **FR-006** `\{{nome}}` MUST ser tratado como texto literal `{{nome}}` (escape).
- **FR-007** Variáveis usadas e não definidas em nenhuma camada MUST resultar em 400 (`environments.unresolved_variables`) com a lista dos nomes, sem executar e sem gravar.
- **FR-008** A URL resolvida MUST passar pela mesma validação e pelas mesmas regras de destino da spec 002 (absoluta http/https, e bloqueio de destinos internos na conexão).
- **FR-009** Variáveis `secret: true` MUST ser criptografadas em repouso e nunca retornadas em texto por nenhum endpoint.
- **FR-010** O histórico de execução MUST guardar o **template** original e o request **resolvido com os segredos mascarados** (cada ocorrência do valor secreto vira `***`), além do nome do environment usado.
- **FR-011** Um endpoint de **preview** MUST devolver o request resolvido (com segredos mascarados), as variáveis usadas e as ausentes, sem executar nada.
- **FR-012** `POST .../executions` e `POST .../requests/{id}/execute` MUST aceitar o parâmetro opcional `environment` (nome). Environment inexistente → 404.
- **FR-013** Excluir um environment MUST não alterar as execuções passadas, que guardam o nome usado.
- **FR-014** Uma alteração de variáveis MUST valer para a próxima execução, sem cache que sirva valores antigos.

## Entidades-chave
- **Environment**: pertence a um Workspace; nome, datas. Contém Variables.
- **Variable**: pertence a uma camada (globais do workspace ou um Environment); nome, valor (cifrado quando secreto), flag secreta.
- **ResolvedRequest** (valor, não persistido isoladamente): request depois da substituição, mais as variáveis usadas e as ausentes.
- **RequestExecution** (spec 002) passa a ter: o nome do environment usado e o template original.

## Critérios de sucesso
- **SC-001** 0 ocorrências de valor secreto em texto nas respostas da API e nas colunas de histórico (verificado por teste que procura o valor em todo o JSON devolvido e nas linhas gravadas).
- **SC-002** O overhead da resolução fica abaixo de 5 ms (p95) para uma requisição com 50 placeholders e 500 variáveis.
- **SC-003** 100% das execuções com variável ausente são bloqueadas antes de qualquer conexão.
- **SC-004** Todos os cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Placeholder vazio `{{}}` ou com caracteres inválidos → texto literal (não é variável).
- `{{a}}{{b}}` adjacentes; a mesma variável repetida várias vezes.
- Valor que contém `{{outra}}` → enviado literalmente (sem segunda passada).
- Variável que resolve a URL para `http://169.254.169.254` → `blocked_destination`, como na spec 002.
- URL que fica inválida depois da resolução (ex.: `{{host}}` vazio) → 400 de validação.
- Valor secreto curto (ex.: `1`) contido em outros textos → mascarar só as ocorrências que vieram da substituição, não todo `1` do request.
- Nomes de environment que diferem só em maiúsculas → conflito (409).
- Chave de criptografia indisponível ou rotacionada → os segredos antigos continuam legíveis enquanto a chave existir no key ring; se ela se perder, a execução falha com erro explícito, sem enviar o valor vazio.
- Execução com um environment de outro workspace → 404.

## Fora de escopo
- Variáveis dinâmicas (`{{$timestamp}}`, `{{$uuid}}`) e scripts.
- Variáveis por collection (spec futura de Collections).
- Importar ou exportar environments do Postman.
- Histórico de versões das variáveis.
- Compartilhar environments entre workspaces.

## Decisões de esclarecimento (2026-11-21)
- Segredos: **criptografar em repouso e mascarar** na API e no histórico.
- Variável indefinida: **bloquear com 400**.
- Escopo: **globais do workspace + environments**, com o environment tendo precedência.

## Checklist de qualidade
- [x] Sem detalhes de implementação (a menção ao ASP.NET Data Protection ficou só na pergunta de esclarecimento; o plano decide).
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
- [x] Alinhada à constituição 1.1.0 (o módulo `Environments` já está previsto; o `Requests` consome por contrato).
