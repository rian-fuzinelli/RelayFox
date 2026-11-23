import type { CSSProperties } from "react";

type Guarantee = { what: string; limit: string; ms: number; how: string };

/**
 * What the automated tests enforce. These are limits the build fails on, not marketing numbers:
 * the bar places each limit on one shared log scale, from 10 ms to 5 s.
 */
const guarantees: Guarantee[] = [
  { what: "Resposta de um mock com 200 regras", limit: "até 30 ms no p95", ms: 30, how: "100 chamadas medidas contra a API rodando" },
  { what: "Timeline filtrada com 10 mil entradas", limit: "até 100 ms no p95", ms: 100, how: "50 consultas com filtros de tipo e resultado" },
  { what: "Uma entrada nova chegar a quem está olhando", limit: "até 1 s", ms: 1000, how: "cliente SignalR conectado no teste" },
  { what: "Uma collection de 20 requests", limit: "até 5 s no total", ms: 5000, how: "20 requests reais em sequência" },
];

/** Position on a log scale from 10 ms (0) to 5 s (1). */
const scale = (ms: number) => Math.min(Math.max((Math.log10(ms) - 1) / (Math.log10(5000) - 1), 0), 1);

const limits = [
  ["Corpo de um request capturado", "1 MB"],
  ["Regras por mock server", "200"],
  ["Requests por run de collection", "100"],
  ["Atraso máximo de uma regra", "30 s"],
  ["Validade de uma inbox", "5 min a 7 dias"],
  ["Chaves de API ativas por workspace", "10"],
];

export function Guarantees() {
  return (
    <section id="garantias" aria-labelledby="garantias-title" className="rf-section">
      <header className="rf-section-head">
        <h2 id="garantias-title">O que os testes garantem</h2>
        <p>
          Cada linha abaixo é um teste automatizado: se o limite estourar, o build quebra. São limites, não médias de vitrine, e não há comparação com outras ferramentas porque ela não foi medida.
        </p>
      </header>

      <div className="rf-guarantees">
        <table className="rf-table">
          <caption className="sr-only">Limites de tempo verificados por testes</caption>
          <thead>
            <tr>
              <th scope="col">O quê</th>
              <th scope="col">Limite</th>
              <th scope="col" className="rf-hide-sm">
                <span className="rf-scale" aria-hidden>
                  <span>10 ms</span>
                  <span>100 ms</span>
                  <span>1 s</span>
                  <span>5 s</span>
                </span>
                <span className="sr-only">Posição do limite numa escala logarítmica de 10 ms a 5 s</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {guarantees.map((item) => (
              <tr key={item.what}>
                <th scope="row">
                  {item.what}
                  <span>{item.how}</span>
                </th>
                <td>{item.limit}</td>
                <td className="rf-hide-sm">
                  <span className="rf-bar" style={{ "--fill": `${scale(item.ms) * 100}%` } as CSSProperties} aria-hidden />
                </td>
              </tr>
            ))}
          </tbody>
        </table>

        <aside className="rf-limits" aria-labelledby="limites-title">
          <h3 id="limites-title">Limites de uso</h3>
          <dl>
            {limits.map(([name, value]) => (
              <div key={name}>
                <dt>{name}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
          <p>Mais de 600 testes de API e 70 de interface rodam a cada pull request, com PostgreSQL e Redis de verdade.</p>
        </aside>
      </div>
    </section>
  );
}
