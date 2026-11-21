# Research — 003 Environment Manager

## R1 — Modelo de camadas
- **Decisão:** uma entidade `VariableSet` com `Kind = Global | Environment`, com no máximo um Global por workspace (índice único parcial) e Environments únicos por `NormalizedName`.
- **Alternativas:** tabelas separadas para globais e environments (duplica configuração e handlers); globais como um environment chamado `globals` (nome mágico que conflita com o nome que o usuário escolher).

## R2 — Criptografia de segredos
- **Decisão:** ASP.NET Core Data Protection (cifra autenticada com rotação de chaves), com o key ring no PostgreSQL via `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`.
- **Por que não é "nova tecnologia" (princípio I):** Data Protection faz parte do runtime do ASP.NET Core. O pacote só fornece o repositório de chaves sobre o EF Core e o PostgreSQL, que já estão na stack.
- **Alternativas:**
  - AES-GCM manual com chave em configuração (exige gerir rotação e formato à mão);
  - chaves no Redis (o Redis é cache: perder as chaves invalidaria todos os segredos);
  - Azure Key Vault (tecnologia nova).

## R3 — Variáveis em jsonb
- **Decisão:** a coluna `variables jsonb` em `variable_sets` guarda a lista de `{ name, value, secret }` (o valor secreto como ciphertext). A leitura é sempre do conjunto inteiro (no máximo 500 × 16 KB).
- **Alternativa:** uma tabela por variável (mais linhas e joins, sem consulta por variável individual).

## R4 — Mascaramento por origem
- **Decisão:** o motor marca os trechos que vieram de valores secretos e gera a versão mascarada na mesma passada.
- **Alternativa:** um "find & replace" do valor secreto no texto final (mascara coincidências: o segredo `1` apagaria todo `1` do request) foi descartada.

## R5 — Uma passada, sem recursão
- **Decisão:** uma única passada (FR-005); é previsível e imune a loops.
- **Alternativa:** resolução recursiva com limite de profundidade (mais poder, mas comportamento surpreendente e risco de expansão exponencial).

## R6 — `BodyEncoding` persistido
- **Decisão:** `HttpRequestSpec` passa a guardar `BodyEncoding` (`text`/`base64`). A migration usa `text` como default. Assim, uma requisição salva com body binário nunca recebe substituição.
- **Alternativa:** inferir pelo `BodyFormatDetector` (um JSON "parece texto" mesmo quando o usuário enviou em base64 de propósito).

## R7 — Validação depois da resolução
- **Decisão:** reaplicar as regras de URL e header sobre a spec resolvida; o bloqueio de destinos internos continua na conexão (spec 002).
- **Alternativa:** validar só o template (um `{{host}}` vazio passaria como URL válida).
