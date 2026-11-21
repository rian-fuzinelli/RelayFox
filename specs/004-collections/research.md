# Research — 004 Collections

## R1 — Dono da membership e dependência entre Requests e Collections
- **Decisão:** a membership (`CollectionItem`) é do `Collections`. O `Requests` só pergunta "em que collection está esta requisição?" via `ICollectionPlacement`. O `Collections` pergunta "quais são estas requisições?" via `ISavedRequestCatalog`. As duas direções são interfaces em `Contracts`, e a exclusão de uma requisição salva chega ao `Collections` por evento.
- **Alternativas:**
  - colunas `CollectionId`/`FolderId` em `saved_requests` (o `Collections` teria de escrever na tabela do `Requests`, o que viola o princípio II);
  - fundir os dois módulos (perde-se a fronteira; Collections também vai organizar o Replay no futuro).

## R2 — Variáveis da collection no módulo Environments
- **Decisão:** `VariableSet` com `Kind = Collection`. Reaproveita validação, criptografia, mascaramento e a regra do `value: null`.
- **Alternativa:** um conjunto de variáveis próprio dentro do `Collections` (duplicaria a lógica de segredos, que é a parte mais sensível).

## R3 — Ordenação
- **Decisão:** posições inteiras densas (`0..n-1`) por grupo de irmãos, recompactadas a cada mutação sob um lock de linha da collection.
- **Alternativas:**
  - fractional indexing / lexorank (evita reescrever os irmãos, mas aumenta a complexidade; com centenas de itens por pasta, reescrever é barato);
  - lista encadeada (leitura ordenada cara).

## R4 — Concorrência
- **Decisão:** `SELECT … FOR UPDATE` na linha da collection dentro de uma transação. Isso serializa as mutações de uma mesma collection, sem afetar as outras.
- **Alternativas:** concorrência otimista com xmin/rowversion (exigiria retry no cliente); lock advisory do PostgreSQL (equivalente, mas menos explícito).

## R5 — Árvore em memória
- **Decisão:** carregar a collection inteira (pastas e itens) e montar em memória. Os limites (1.000 pastas) tornam isso barato, e a mesma estrutura (`CollectionTree`) valida profundidade e ciclo.
- **Alternativa:** CTE recursiva no PostgreSQL (boa para leituras, mas as validações de mutação ficariam espalhadas entre SQL e C#).

## R6 — Exclusão segura por padrão
- **Decisão:** a exclusão desvincula por padrão, e `deleteRequests=true` é opt-in.
- **Alternativa:** cascade por padrão (risco de perda acidental, que contraria o SC-004).
