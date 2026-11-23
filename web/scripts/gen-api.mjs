// Regenerates the OpenAPI document from the API (build-time, no server or database needed)
// and the TypeScript types the client uses. Run after changing any endpoint: `npm run gen:api`.
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../..", import.meta.url));
const web = fileURLToPath(new URL("..", import.meta.url));

execFileSync("dotnet", ["build", "RelayFox.API.csproj", "-p:OpenApiGenerateDocuments=true", "-v", "q"], {
  cwd: root,
  stdio: "inherit",
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: "Development",
    // The generator boots the app; keep it away from any real database or background work.
    ConnectionStrings__Postgres: "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=1",
    ConnectionStrings__Redis: "",
    Retention__Enabled: "false",
  },
});

const cli = fileURLToPath(new URL("../node_modules/openapi-typescript/bin/cli.js", import.meta.url));
execFileSync(process.execPath, [cli, "openapi/relayfox.json", "-o", "src/api/schema.d.ts"], { cwd: web, stdio: "inherit" });
