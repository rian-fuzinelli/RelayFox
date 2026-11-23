# RelayFox Web

React 19 + TypeScript + Vite + Tailwind 4, com React Router 7, TanStack Query 5 e um cliente tipado (`openapi-fetch`) gerado a partir do OpenAPI da API.

## Rodar
```powershell
npm install
npm run dev          # http://localhost:5173, com proxy para a API em http://localhost:5113
```
Para usar outra API (por exemplo, a stack do `docker compose` na 8080), defina `RELAYFOX_API`:
```powershell
$env:RELAYFOX_API = "http://localhost:8080"; npm run dev
```

## Qualidade (o mesmo que a CI roda)
```powershell
npm run check        # lint (0 warnings) + typecheck + testes
npm run build
```

## Contrato com a API
`src/api/schema.d.ts` é **gerado**. Depois de mudar qualquer endpoint da API, rode `npm run gen:api`. Ele gera o OpenAPI no build, sem banco nem servidor, e regenera os tipos. A CI falha se os tipos estiverem desatualizados.

## Como adicionar uma tela (feature)
Cada tela de workspace é uma pasta em `src/features/<id>/` com um `feature.tsx` que exporta `feature: FeatureDefinition`. O roteador e o menu lateral descobrem as features sozinhos (`import.meta.glob`), então **uma feature nova não edita nenhum arquivo compartilhado**.

```tsx
export const feature: FeatureDefinition = {
  id: "mocks",            // URL: /w/:token/mocks/*
  label: "Mock Server",
  icon: Server,            // lucide-react
  order: 40,               // posição no menu
  component: MocksFeature, // use <Routes> aqui dentro para subpáginas
};
```

A referência é `src/features/overview/feature.tsx`.

### Convenções
- **Dados:** TanStack Query, com `queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/...", { params: { path: { token } } }))`.
  - Query keys começam pelo id da feature e pelo token: `["mocks", token, ...]`.
  - Para escrever, use `useMutation` e invalide as keys da própria feature.
- **Erros:** o `unwrap` lança um `ApiError`. Use `messageOf(error)` para a mensagem e `fieldError(error, "name")` para o erro de um campo.
- **Estados:** toda tela trata o carregamento (`<Spinner/>`), o erro (`<ErrorBanner/>`) e o vazio (`<EmptyState/>`).
- **UI:** use os componentes de `src/ui`, e só as cores dos tokens (`bg-surface`, `text-fg-muted`, `border-border`, `bg-accent`…). Nada de cores fixas. O tema escuro vem de graça.
- **Workspace atual:** `useWorkspace()` devolve `{ token, role }`, onde `role` é `owner` ou `member`.
- **Tempo real:** `useHubSubscription({ hub, eventName, subscribeArg, onMessage })`, de `src/realtime/hub.ts`.
- **Testes:** pelo menos um teste por tela, em `src/features/<id>/*.test.tsx`, com `renderApp(...)` de `src/test/render.tsx` e handlers MSW (`server.use(...)`). Requests sem handler fazem o teste falhar.
- **Acessibilidade:** todo campo tem label (use `<Field>`), botões têm texto ou `aria-label`, e a navegação funciona pelo teclado.
- **Textos** em português.
- **Arquivos compartilhados** (`src/ui`, `src/api`, `src/app`, `src/test`): só mude se for indispensável, e diga no PR. Uma feature não deve depender de outra.

## Sessão e segurança
O token de acesso fica só em memória. O refresh token fica no `localStorage`, para a sessão sobreviver a um reload. Num 401, o cliente renova a sessão uma única vez e repete a requisição. Mover o refresh token para um cookie `httpOnly` exigiria mudar a API e fica como melhoria futura.
