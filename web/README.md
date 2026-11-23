# RelayFox Web

The RelayFox front end: React 19, TypeScript, Vite and Tailwind CSS 4, with React Router 7, TanStack Query 5 and a typed client (`openapi-fetch`) generated from the API's OpenAPI document.

## Running

```bash
npm install
npm run dev          # http://localhost:5173, proxying to the API at http://localhost:5113
```

To use another API (for example, the `docker compose` stack on port 8080), set `RELAYFOX_API`:

```bash
RELAYFOX_API=http://localhost:8080 npm run dev
# PowerShell: $env:RELAYFOX_API = "http://localhost:8080"; npm run dev
```

The dev server proxies `/api`, `/hubs`, `/in` and `/mock`, so the browser stays on one origin and no CORS setup is needed locally.

## Quality checks (the same ones CI runs)

```bash
npm run check        # lint (0 warnings) + typecheck + tests
npm run build
```

## API contract

`src/api/schema.d.ts` is **generated**. After changing any API endpoint, run `npm run gen:api`. It produces the OpenAPI document at build time (no database or running server needed) and regenerates the types. CI fails if the types are out of date.

## Adding a screen (feature)

Each workspace screen is a folder under `src/features/<id>/` with a `feature.tsx` that exports `feature: FeatureDefinition`. The router and the side menu discover features automatically (`import.meta.glob`), so **a new feature does not edit any shared file**.

```tsx
export const feature: FeatureDefinition = {
  id: "mocks",            // URL: /w/:token/mocks/*
  label: "Mock Server",
  icon: Server,            // lucide-react
  order: 40,               // position in the menu
  component: MocksFeature, // use <Routes> inside for sub-pages
};
```

`src/features/overview/feature.tsx` is the reference implementation.

### Conventions

- **Data:** TanStack Query, with `queryFn: async () => unwrap(await api.GET("/api/workspaces/{token}/...", { params: { path: { token } } }))`.
  - Query keys start with the feature id and the token: `["mocks", token, ...]`.
  - For writes, use `useMutation` and invalidate the feature's own keys.
- **Errors:** `unwrap` throws an `ApiError`. Use `messageOf(error)` for the message and `fieldError(error, "name")` for a field's error.
- **States:** every screen handles loading (`<Spinner/>`), errors (`<ErrorBanner/>`) and empty results (`<EmptyState/>`).
- **UI:** use the components in `src/ui` and only token colours (`bg-surface`, `text-fg-muted`, `border-border`, `bg-accent`…), never hard-coded colours. Dark mode then works for free.
- **Current workspace:** `useWorkspace()` returns `{ token, role }`, where `role` is `owner` or `member`.
- **Real time:** `useHubSubscription({ hub, eventName, subscribeArg, onMessage })` from `src/realtime/hub.ts`.
- **Tests:** at least one test per screen in `src/features/<id>/*.test.tsx`, using `renderApp(...)` from `src/test/render.tsx` and MSW handlers (`server.use(...)`). Requests without a handler fail the test.
- **Accessibility:** every field has a label (use `<Field>`), buttons have text or an `aria-label`, and navigation works from the keyboard.
- **Copy:** user-facing text is in Portuguese (pt-BR).
- **Shared files** (`src/ui`, `src/api`, `src/app`, `src/test`): change them only when unavoidable, and say so in the PR. Features must not depend on each other.

## Landing page

`src/landing/` holds the public landing page served at `/`. Its playground examples run in the browser (mock matching, templating and variable resolution are ported from the API and covered by unit tests), except the live webhook demo, which creates a real inbox through the API.

## Session and security

The access token lives only in memory. The refresh token is kept in `localStorage` so the session survives a reload. On a 401, the client refreshes the session once and retries the request. Moving the refresh token to an `httpOnly` cookie would require API changes and is a future improvement.
