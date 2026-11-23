import { useState } from "react";
import { Link } from "react-router";
import { CodeBlock, Tabs } from "../lib/parts";

type Way = "docker" | "source" | "api";

const ways: { id: Way; label: string }[] = [
  { id: "docker", label: "Docker Compose" },
  { id: "source", label: "Do código" },
  { id: "api", label: "Só a API" },
];

/** Three real ways to start, each a sequence of commands you can copy. */
export function GettingStarted() {
  const [way, setWay] = useState<Way>("docker");

  return (
    <section id="comecar" aria-labelledby="comecar-title" className="rf-section rf-start">
      <header className="rf-section-head">
        <h2 id="comecar-title">Rodando em um minuto</h2>
        <p>Escolha como prefere subir. Todas as formas usam o mesmo banco PostgreSQL e o mesmo Redis.</p>
      </header>

      <Tabs label="Formas de começar" tabs={ways} value={way} onChange={setWay} />

      <div role="tabpanel" className="rf-start-steps">
        {way === "docker" && (
          <ol className="rf-steps">
            <li>
              <p>Copie o arquivo de configuração e preencha a senha do banco e a chave de login (32 caracteres ou mais).</p>
              <CodeBlock language="shell" title="terminal" code="cp .env.example .env" />
            </li>
            <li>
              <p>Suba a API, o banco e o Redis. As migrations rodam sozinhas.</p>
              <CodeBlock language="shell" title="terminal" code="docker compose up -d --build" />
            </li>
            <li>
              <p>Abra a interface e crie a sua conta.</p>
              <CodeBlock language="shell" title="terminal" code={"npm --prefix web install\nRELAYFOX_API=http://localhost:8080 npm --prefix web run dev"} />
            </li>
          </ol>
        )}
        {way === "source" && (
          <ol className="rf-steps">
            <li>
              <p>Com .NET 10 e Node 22, guarde a senha do seu PostgreSQL local fora do repositório.</p>
              <CodeBlock language="shell" title="terminal" code={'dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Database=relayfox;Username=postgres;Password=…"'} />
            </li>
            <li>
              <p>Rode a API em Development: ela aplica as migrations ao subir.</p>
              <CodeBlock language="shell" title="terminal" code="dotnet run --project RelayFox.API.csproj" />
            </li>
            <li>
              <p>Em outro terminal, a interface com recarga automática.</p>
              <CodeBlock language="shell" title="terminal" code="npm --prefix web install && npm --prefix web run dev" />
            </li>
          </ol>
        )}
        {way === "api" && (
          <ol className="rf-steps">
            <li>
              <p>Crie uma conta e guarde o token de acesso.</p>
              <CodeBlock language="shell" title="terminal" code={`curl -X POST http://localhost:8080/api/auth/register \\
  -H "Content-Type: application/json" \\
  -d '{"email":"voce@empresa.com","password":"uma-senha-longa"}'`} />
            </li>
            <li>
              <p>Crie um workspace. O token dele vai em todas as rotas seguintes.</p>
              <CodeBlock language="shell" title="terminal" code={'curl -X POST http://localhost:8080/api/workspaces -H "Authorization: Bearer {{accessToken}}"'} />
            </li>
            <li>
              <p>Mande o seu primeiro request pelo Request Studio.</p>
              <CodeBlock language="shell" title="terminal" code={`curl -X POST http://localhost:8080/api/workspaces/{{ws}}/executions \\
  -H "Authorization: Bearer {{accessToken}}" -H "Content-Type: application/json" \\
  -d '{"method":"GET","url":"https://example.com"}'`} />
            </li>
          </ol>
        )}
      </div>

      <p className="rf-start-foot">
        Prefere não instalar nada agora? <Link to="/register">Crie uma conta</Link> nesta instância ou volte ao <a href="#playground">playground</a>.
      </p>
    </section>
  );
}
