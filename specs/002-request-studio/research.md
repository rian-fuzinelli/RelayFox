# Research — 002 Request Studio

## R1 — Onde mora o Workspace
- **Decisão:** novo módulo `Workspaces` (emenda 1.1.0) com o contrato `IWorkspaceAccess`.
- **Alternativas:** dentro de `Requests` (Collections e Environments teriam de depender de `Requests`, o que viola o princípio II); em `Shared/` (Shared é para infraestrutura, não para regras de domínio).

## R2 — Proteção contra SSRF
- **Decisão:** `SocketsHttpHandler.ConnectCallback` resolve o DNS, valida todos os IPs e conecta ao IP validado.
- **Alternativas:**
  - validar a URL antes de enviar (vulnerável a DNS rebinding e a redirects);
  - proxy de saída dedicado (tecnologia nova);
  - validar só o primeiro IP (um atacante pode publicar registros A mistos).

## R3 — Redirects
- **Decisão:** manuais (`AllowAutoRedirect=false`), o que permite gravar a cadeia e respeitar o limite. O callback revalida cada conexão como segunda camada.
- **Alternativa:** automáticos (perde-se a cadeia e o controle sobre o limite e sobre a troca de método).

## R4 — HTTP status ≠ falha
- **Decisão:** qualquer status recebido é `success` do ponto de vista de transporte; o status fica no snapshot. O endpoint responde 201 em todos os outcomes.
- **Alternativa:** mapear 5xx do destino para 502 no RelayFox (confunde a resposta do destino com a do laboratório).

## R5 — Mascaramento
- **Decisão:** mascarar no histórico e manter o valor original na requisição salva.
- **Alternativa:** criptografar o valor no histórico (exige gestão de chaves; fica para quando houver Environments com segredos).

## R6 — Reutilizar BodyFormat, cursor e token
- **Decisão:** mover para `Shared/` com testes inalterados; `Webhooks` passa a importar de `Shared`.
- **Alternativa:** duplicar o código (viola Clean Code); importar de `Webhooks` (viola o princípio II).

## R7 — Servidor-alvo nos testes
- **Decisão:** Kestrel real em `127.0.0.1:0` dentro do processo de teste, com a allowlist da factory liberando apenas `127.0.0.1/32`.
- **Alternativas:** WireMock (dependência nova); `HttpMessageHandler` fake (não exercita o `ConnectCallback`, que é justamente o que precisa ser testado).

## R8 — Timeout
- **Decisão:** `CancelAfter(timeout, TimeProvider)`, diferenciando o timeout do servidor do cancelamento do cliente pelo token que disparou.
- **Alternativa:** `HttpClient.Timeout` (global por client e indistinguível do cancelamento do cliente).
