# Spec 004 — Collections

**Status:** Implementada · **Data:** 2026-11-21 · **Constituição:** 1.1.0 · **Módulo:** `Collections` (integra com `Requests` e `Environments`)

## Contexto
Com o Request Studio (002) e o Environment Manager (003), um workspace acumula dezenas de requisições salvas numa lista plana, ordenada só por nome. Quem testa várias APIs ou vários fluxos de uma mesma API precisa agrupá-las.

**Collections** organizam as requisições salvas em projetos com **pastas aninhadas** e ordem manual. Cada collection tem **variáveis próprias**, uma camada entre as globais e o environment. Assim, `{{baseUrl}}` pode valer uma coisa na collection "Pagamentos" e outra na collection "Catálogo", e o environment escolhido na execução continua tendo a palavra final.

## User stories

### P1 — Organizar requisições em collections e pastas
Como desenvolvedor, quero criar collections e pastas e colocar minhas requisições salvas nelas, na ordem que eu quiser.

- **Dado** um workspace, **quando** crio a collection "Pagamentos", **então** ela aparece na lista. Um nome repetido no mesmo workspace (sem diferenciar maiúsculas) → 409.
- **Dado** uma collection, **quando** crio as pastas "Cobranças" e, dentro dela, "Estornos", **então** a árvore mostra a hierarquia. Uma pasta no 6º nível → 400.
- **Dado** uma requisição salva solta, **quando** a movo para a pasta "Estornos" na posição 0, **então** ela aparece no topo daquela pasta e some da lista de soltas.
- **Dado** itens numa pasta, **quando** reordeno, **então** a nova ordem é mantida nas leituras seguintes.

### P2 — Variáveis da collection
Como desenvolvedor, quero definir variáveis na collection para que todas as requisições dela as usem.

- **Dado** a global `baseUrl=https://api.dev`, a collection "Pagamentos" com `baseUrl=https://pay.dev` e o environment `prod` com `baseUrl=https://pay.prod`, **quando** executo uma requisição da collection sem environment, **então** vale `https://pay.dev`; com `environment=prod`, vale `https://pay.prod`.
- **Dado** uma requisição solta, **quando** a executo, **então** as variáveis de nenhuma collection são aplicadas.
- **Dado** uma variável secreta na collection, **quando** leio a collection, **então** o valor vem como `***`, e na execução ela é tratada como os segredos da spec 003 (cifrada e mascarada no histórico).

### P3 — Ver a árvore e mover pastas
Como desenvolvedor, quero ver a collection inteira como árvore e reorganizar pastas.

- **Dado** uma collection com pastas e requisições, **quando** peço a árvore, **então** recebo pastas e requisições aninhadas e ordenadas, com método e URL de cada requisição.
- **Dado** a pasta A com a subpasta B, **quando** tento mover A para dentro de B, **então** recebo 409 (ciclo), e nada muda.
- **Dado** uma pasta, **quando** a movo para outra pasta ou para a raiz da collection, **então** o conteúdo vai junto.

### P4 — Excluir sem perder requisições por acidente
Como desenvolvedor, quero excluir collections e pastas sem apagar requisições sem querer.

- **Dado** uma collection com requisições, **quando** a excluo sem opção, **então** as pastas somem e as requisições voltam a ficar soltas.
- **Dado** a opção explícita `deleteRequests=true`, **quando** excluo, **então** as requisições da collection também são excluídas. O histórico de execuções continua intacto.
- **Dado** uma pasta, as mesmas regras valem, aplicadas só ao conteúdo dela.

## Requisitos funcionais
- **FR-001** O sistema MUST permitir criar, listar, obter, renomear e excluir collections por workspace. O nome tem de 1 a 100 caracteres, é único no workspace sem diferenciar maiúsculas, e há no máximo 200 collections por workspace.
- **FR-002** O sistema MUST permitir criar, renomear, mover e excluir pastas dentro de uma collection. O nome é único entre pastas irmãs, sem diferenciar maiúsculas. A profundidade máxima é de **5 níveis**, e há no máximo 1.000 pastas por collection.
- **FR-003** Uma requisição salva MUST pertencer a no máximo uma collection, e dentro dela à raiz ou a uma pasta. As requisições que já existem continuam soltas até serem movidas.
- **FR-004** O sistema MUST permitir mover uma requisição salva para uma collection (raiz ou pasta) numa posição, ou desvinculá-la (voltar a solta).
- **FR-005** Pastas e requisições irmãs MUST ter ordem manual estável. Mover ou reordenar recalcula as posições sem buracos nem empates.
- **FR-006** Mover uma pasta para dentro de si mesma ou de uma descendente MUST resultar em 409 (`collections.folder_cycle`), sem nenhuma alteração. Mover para outra collection MUST ser rejeitado (400).
- **FR-007** O endpoint de árvore MUST devolver a collection com pastas e requisições aninhadas e ordenadas; cada requisição traz id, nome, método e URL (template).
- **FR-008** Cada collection MUST ter um conjunto de variáveis com as mesmas regras da spec 003 (nomes, limites, segredos cifrados e mascarados, `value: null` mantém o segredo).
- **FR-009** Ao executar ou pré-visualizar uma requisição salva que pertence a uma collection, a resolução MUST seguir a precedência **environment > collection > globais**. Uma requisição solta e as execuções avulsas não usam variáveis de collection.
- **FR-010** A execução MUST registrar no histórico a collection usada (id e nome no momento da execução).
- **FR-011** Excluir uma collection ou pasta MUST, por padrão, desvincular as requisições contidas (que voltam a ficar soltas). Com `deleteRequests=true`, elas MUST ser excluídas. Em ambos os casos o histórico de execuções MUST permanecer intacto.
- **FR-012** A lista de requisições salvas (spec 002) MUST indicar a collection e a pasta de cada requisição, e aceitar o filtro `unassigned=true` para listar só as soltas.
- **FR-013** Todas as operações MUST respeitar o isolamento por workspace (recurso de outro workspace → 404).

## Entidades-chave
- **Collection**: pertence a um Workspace; nome, datas. Contém pastas, a ordem dos itens da raiz e um conjunto de variáveis.
- **Folder**: pertence a uma Collection; nome, pasta-pai opcional, posição entre as irmãs.
- **Membership de requisição**: liga uma requisição salva a uma Collection, a uma pasta opcional e a uma posição.
- **Variáveis da collection**: mesma estrutura das variáveis da spec 003, numa nova camada de precedência.
- **RequestExecution** (spec 002) passa a ter: a collection usada (id e nome).

## Critérios de sucesso
- **SC-001** A árvore de uma collection com 500 requisições e 100 pastas é devolvida em menos de 200 ms (p95, local).
- **SC-002** 100% das tentativas de criar um ciclo de pastas são rejeitadas, sem alterar o estado (verificado comparando a árvore antes e depois).
- **SC-003** A precedência environment > collection > globais é verificada em teste para as 3 combinações de camadas.
- **SC-004** Nenhuma exclusão sem `deleteRequests=true` remove uma requisição salva (verificado em teste).
- **SC-005** Todos os cenários e edge cases desta spec são cobertos por testes automatizados.

## Edge cases
- Posição fora do intervalo (negativa ou maior que o número de itens) → normalizada para o fim; um valor não inteiro → 400.
- Mover uma requisição para a mesma posição em que já está → no-op, sem erro.
- Mover para uma pasta de outra collection do mesmo workspace → permitido (a requisição muda de collection); para uma collection de outro workspace → 404.
- Pasta-pai que não pertence à collection informada → 400.
- Renomear para o nome de uma irmã → 409.
- Excluir uma pasta com subpastas → toda a subárvore é removida pela mesma regra (desvincular ou excluir).
- Excluir uma requisição salva que está numa pasta → a membership some, e a ordem das irmãs é recompactada.
- Duas operações concorrentes de reordenação na mesma pasta → a última vence, sem posições duplicadas.
- Executar uma requisição de uma collection excluída depois (com histórico antigo) → o histórico mostra o nome da collection na época.

## Fora de escopo
- Runner: executar a collection inteira em lote (fica para uma feature futura, junto com o Replay).
- Scripts, testes e asserções por collection.
- Importar ou exportar collections (Postman, OpenAPI).
- Compartilhar uma collection entre workspaces ou duplicar collections.
- Variáveis por pasta.

## Decisões de esclarecimento (2026-11-21)
- Estrutura: **collections com pastas aninhadas** (até 5 níveis) e ordem manual.
- Variáveis: **camada própria**, com precedência environment > collection > globais.
- Runner: **fora desta spec**.

## Checklist de qualidade
- [x] Sem detalhes de implementação.
- [x] Requisitos testáveis e sem ambiguidade.
- [x] Critérios de sucesso mensuráveis.
- [x] Edge cases e fora de escopo definidos.
- [x] Nenhum `[NEEDS CLARIFICATION]` pendente.
- [x] Alinhada à constituição 1.1.0. **Atenção para o plano:** a membership de requisição e a camada de variáveis atravessam os módulos `Requests` e `Environments`. O plano precisa decidir quem é dono de cada dado e por quais contratos os módulos conversam.
