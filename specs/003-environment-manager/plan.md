# Plano técnico — 003 Environment Manager

**Spec:** [spec.md](spec.md) · **Constituição:** 1.1.0 · **Data:** 2026-11-21

## Resumo
O novo módulo `Environments` guarda **conjuntos de variáveis** (`VariableSet`) por workspace: um conjunto global e N environments nomeados. Os segredos são cifrados com **ASP.NET Core Data Protection**, com as chaves guardadas no próprio PostgreSQL. O módulo expõe o contrato `IVariableScopeProvider`, que devolve a visão já mesclada (environment > globais) de um workspace.

O `Requests` usa um motor de template puro em `Shared/Templating` para substituir `{{nome}}` em URL, headers, query e body de texto. O motor produz **duas renderizações na mesma passada**: a real, que é enviada ao destino, e a mascarada, que vai para o histórico e para o preview. Variáveis ausentes viram 400 antes de qualquer conexão.

## Contexto técnico
A stack é a mesma. Entra um pacote do próprio ASP.NET: `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, para persistir o key ring no PostgreSQL. Não é tecnologia nova (Data Protection já faz parte do runtime ASP.NET Core); a justificativa está em [research.md](research.md#r2).

## Constitution Check (antes do design)
| Princípio | Status | Observação |
|---|---|---|
| I. Stack | ✅ | Data Protection é do ASP.NET Core; o pacote só troca onde ficam as chaves. Sem emenda. |
| II. Vertical Slices | ✅ | O módulo `Environments` já está previsto. O `Requests` consome **só** `Modules/Environments/Contracts` (`IVariableScopeProvider`). O motor de template é infraestrutura pura e vai para `Shared/Templating`. |
| III. Clean Code | ✅ | |
| IV. Result Pattern | ✅ | `UnresolvedVariables`, `EnvironmentNotFound`, `EnvironmentNameConflict` e `SecretUnavailable` são `Error` tipados. Uma falha de decifragem (`CryptographicException`) é capturada na borda do provider e convertida em `SecretUnavailable`. |
| V. FluentValidation | ✅ | Validators de conjunto de variáveis (nome, tamanho, quantidade, duplicados) e de environment. |
| VI. Testes | ✅ | Testes unitários do motor de template (o coração da feature) e de integração com Testcontainers. |
| VII. Gate | ✅ | |

## Estrutura de pastas
```
Shared/Templating/
  PlaceholderTemplate.cs          parse de {{ nome }} e \{{ escape; Render(lookup) → TemplateRender(Real, Masked, Used, Missing)
Modules/Environments/
  Contracts/IVariableScopeProvider.cs   Task<Result<VariableScope>> GetAsync(workspaceId, environmentName?, ct)
            VariableScope.cs            nome do environment (ou null) + dicionário nome → (valor, secret)
  Domain/VariableSet.cs           Kind (Global|Environment), Name, NormalizedName, Variables, datas; ReplaceVariables(...)
         Variable.cs              record (Name, Value, Secret); Value cifrado quando Secret
         EnvironmentErrors.cs
  Security/SecretProtector.cs     wrapper do IDataProtector (purpose "RelayFox.Environments.Secrets.v1")
  Persistence/VariableSetConfiguration.cs
  Features/
    GetGlobals/, ReplaceGlobals/
    CreateEnvironment/, ListEnvironments/, GetEnvironment/, UpdateEnvironment/, DeleteEnvironment/
  VariableScopeProvider.cs        implementação do contrato (mescla e decifra)
  EnvironmentsModule.cs
Modules/Requests/
  Templating/RequestTemplateResolver.cs   aplica PlaceholderTemplate ao HttpRequestSpec → ResolvedRequest(Real, Masked, Used, Missing)
  Features/PreviewRequest/                POST .../previews e GET .../requests/{id}/preview
  (alterações) ExecuteRequest, ExecuteSavedRequest: parâmetro ?environment=; RequestRunner recebe ResolvedRequest
  (alterações) Domain: HttpRequestSpec.BodyEncoding; RequestExecution.EnvironmentName + Template
```

## Design do motor de template (`PlaceholderTemplate`)
- **Tokenização em uma passada:** `\{{` vira o literal `{{`. `{{` + espaços opcionais + nome válido (`[A-Za-z_][A-Za-z0-9_.-]{0,99}`) + espaços opcionais + `}}` é um placeholder. Qualquer outra coisa é texto, inclusive `{{}}` e `{{a b}}`.
- **`Render(Func<string, VariableValue?> lookup)`** devolve:
  - `Real`: o texto com os valores reais.
  - `Masked`: o mesmo texto, mas com `***` no lugar de cada **ocorrência substituída** de um valor secreto. O texto do template e os valores não secretos ficam intactos. Isso resolve o edge case do segredo curto (`1`): só o trecho que veio da substituição é mascarado.
  - `Used` e `Missing`: os conjuntos de nomes.
- **Sem segunda passada:** um valor que contém `{{x}}` é copiado como literal (FR-005).
- **Templates compilados** são cacheados por string (`ConcurrentDictionary`, limitado), o que ajuda no SC-002.

## Design da resolução no Requests
1. `RequestTemplateResolver.Resolve(spec, scope)` aplica o motor à URL, a cada nome e valor de header, a cada chave e valor de query e ao body, mas só quando `BodyEncoding == text`. Agrega `Used` e `Missing`.
2. Se `Missing` não estiver vazio → `Error.Validation("environments.unresolved_variables")`, com a extensão `missing: [...]` → 400. Nada é executado nem gravado.
3. A spec resolvida (real) passa de novo pelo `RequestDefinitionValidator`, só pelas regras de URL e headers → 400 se ficar inválida (FR-008).
4. O `RequestRunner` executa a spec **real** e grava em `Request` a spec **mascarada**, aplicando também o `SensitiveHeaderMasker` da spec 002 por cima. Em `Template` vai a spec original, e em `EnvironmentName` o nome usado (FR-010).
5. Sem `?environment=`, vale o escopo só com as globais. Environment inexistente → 404 (`environments.not_found`).

## Segredos
- **Gravação:** `Variable(Name, Value: Protect(plain), Secret: true)`. Na leitura pela API, o valor volta como `***`.
- **Atualização** com `{ value: null, secret: true }` mantém o ciphertext anterior da variável de mesmo nome; sem anterior → 400.
- **Leitura para execução:** o provider faz `Unprotect`. Uma `CryptographicException` vira `EnvironmentErrors.SecretUnavailable(name)` → 500 ProblemDetails explícito, e a requisição não é enviada.
- **Key ring:** `AddDataProtection().SetApplicationName("RelayFox").PersistKeysToDbContext<RelayFoxDbContext>()`. O `RelayFoxDbContext` implementa `IDataProtectionKeyContext` (tabela `data_protection_keys`).

## Adendo da implementação — `ExecutionRedactor`
O teste SC-001 encontrou um vazamento que o design não previa. O `response.finalUrl` (e, com redirects, a cadeia de URLs, assim como as mensagens de erro) é produzido pela própria execução e saía com o valor secreto resolvido, porque o mascaramento por origem só cobre o request gravado.

**Correção:** `Modules/Requests/Templating/ExecutionRedactor.cs`.
- A URL igual à resolvida é trocada pela versão mascarada (por origem).
- Nos demais textos vindos da execução, os valores secretos usados (inclusive na forma codificada em URL) viram `***`. Isso vale só para segredos com **4 ou mais caracteres**, para não mascarar coincidências (ex.: o segredo `1` numa porta).

**Limitação aceita:** um segredo com menos de 4 caracteres pode aparecer numa URL de redirect que o próprio destino montou.

## Erros
| Error | Código | HTTP |
|---|---|---|
| `EnvironmentErrors.NotFound` | `environments.not_found` | 404 |
| `EnvironmentErrors.NameConflict` | `environments.name_conflict` | 409 |
| `EnvironmentErrors.UnresolvedVariables(names)` | `environments.unresolved_variables` | 400 (+ `missing`) |
| `EnvironmentErrors.SecretUnavailable(name)` | `environments.secret_unavailable` | 500 |
| `EnvironmentErrors.SecretValueRequired(name)` | `environments.secret_value_required` | 400 |

Para carregar `missing` no ProblemDetails, o `Error` ganha um dicionário opcional `Metadata`, mapeado em `ToProblem()` como extensões. A mudança é compatível com o código existente.

## Testes (mapeados aos FRs)
- **Unitários:**
  - `PlaceholderTemplate`: theory com cerca de 25 casos (espaços, escape, adjacentes, repetidos, inválidos, valor com `{{}}`, segredo curto mascarado só onde substituído, `Missing` e `Used`);
  - `RequestTemplateResolver` (headers, query, body texto vs. base64);
  - `VariableSet` (substituição, regra do secret com `null`);
  - validators.
- **Integração:**
  - CRUD de globais e environments, com 409 em nome duplicado sem diferenciar maiúsculas;
  - segredo nunca em texto (SC-001): o teste procura o valor plano em todo JSON devolvido e em `SELECT *` das tabelas `variable_sets` e `request_executions`;
  - execução com precedência environment > global;
  - variável ausente → 400 sem gravar (o histórico continua vazio, e o `RequestExecuted` não é publicado);
  - URL resolvida para `169.254.169.254` → `blocked_destination`;
  - preview avulso e de requisição salva;
  - execução de salva com `?environment=staging`;
  - exclusão do environment mantém o histórico;
  - environment de outro workspace → 404;
  - perda de chave simulada (key ring trocado na factory de teste) → 500 `secret_unavailable`, sem chegar ao destino;
  - performance (SC-002): 50 placeholders e 500 variáveis, p95 abaixo de 5 ms (teste unitário com Stopwatch).

## SignalR
Não se aplica. Nenhum evento de integração novo: o `RequestExecuted` existente ganha o campo `EnvironmentName`.

## Constitution Check (depois do design)
Sem violações. Pontos de atenção registrados:
- (a) O pacote de persistência do Data Protection, justificado na R2.
- (b) A extensão `Metadata` em `Error`, que é retrocompatível.

## Próximo passo
`/spec-pattern-tasks`
