/**
 * A browser-side copy of the Mock Server's route rules (Modules/Mocks/Domain/RoutePattern + RouteMatcher),
 * used by the landing playground to explain which rule answers a request, and why.
 */
export type Rule = { id: string; method: string; path: string; priority: number; conditions: number };

type Segment = { kind: "literal" | "param"; value: string };
type Pattern = { segments: Segment[]; wildcard: boolean; literals: number };

export type Match = { rule: Rule; params: Record<string, string>; wildcard: string | null };

export function parsePattern(path: string): Pattern | string {
  if (!path.startsWith("/")) return "precisa começar com /";
  const raw = path.split("/").filter(Boolean);
  const segments: Segment[] = [];
  const names = new Set<string>();
  let wildcard = false;
  for (const [index, part] of raw.entries()) {
    if (part === "*") {
      if (index !== raw.length - 1) return "o * só pode ser o último segmento";
      wildcard = true;
    } else if (/^\{[A-Za-z_]\w{0,63}\}$/.test(part)) {
      const name = part.slice(1, -1);
      if (names.has(name)) return `o parâmetro "${name}" se repete`;
      names.add(name);
      segments.push({ kind: "param", value: name });
    } else if (/[{}*]/.test(part)) {
      return `"${part}" mistura texto com { } ou *`;
    } else {
      segments.push({ kind: "literal", value: part });
    }
  }

  return { segments, wildcard, literals: segments.filter((s) => s.kind === "literal").length };
}

function matchPattern(pattern: Pattern, path: string[]): Omit<Match, "rule"> | null {
  if (pattern.wildcard ? path.length < pattern.segments.length : path.length !== pattern.segments.length) return null;
  const params: Record<string, string> = {};
  for (const [index, segment] of pattern.segments.entries()) {
    const actual = path[index] ?? "";
    if (segment.kind === "literal" && segment.value !== actual) return null;
    if (segment.kind === "param") params[segment.value] = actual;
  }

  return { params, wildcard: pattern.wildcard ? path.slice(pattern.segments.length).join("/") : null };
}

/** The same order the API uses: more literals, no wildcard, more conditions, specific method, lower priority. */
export function compare(a: Rule, b: Rule): number {
  const pa = parsePattern(a.path);
  const pb = parsePattern(b.path);
  if (typeof pa === "string" || typeof pb === "string") return 0;
  return (
    pb.literals - pa.literals ||
    Number(pa.wildcard) - Number(pb.wildcard) ||
    b.conditions - a.conditions ||
    Number(a.method === "ANY") - Number(b.method === "ANY") ||
    a.priority - b.priority
  );
}

export function pickRule(rules: Rule[], method: string, rawPath: string): { match: Match | null; candidates: Rule[] } {
  const path = rawPath.split("?")[0]?.split("/").filter(Boolean).map((part) => decodeURIComponent(part)) ?? [];
  const candidates: Match[] = [];
  for (const rule of rules) {
    if (rule.method !== "ANY" && rule.method !== method) continue;
    const pattern = parsePattern(rule.path);
    if (typeof pattern === "string") continue;
    const matched = matchPattern(pattern, path);
    if (matched) candidates.push({ rule, ...matched });
  }

  candidates.sort((a, b) => compare(a.rule, b.rule));
  return { match: candidates[0] ?? null, candidates: candidates.map((c) => c.rule) };
}

/** Why `winner` beats `other`, in one short sentence. */
export function reason(winner: Rule, other: Rule): string {
  const pw = parsePattern(winner.path);
  const po = parsePattern(other.path);
  if (typeof pw === "string" || typeof po === "string") return "";
  if (pw.literals !== po.literals) return `tem mais partes fixas que ${other.path}`;
  if (pw.wildcard !== po.wildcard) return `não usa * e ${other.path} usa`;
  if (winner.conditions !== other.conditions) return "tem mais condições";
  if ((winner.method === "ANY") !== (other.method === "ANY")) return "tem um método específico, e ANY perde";
  if (winner.priority !== other.priority) return `tem prioridade ${winner.priority}, que vem antes de ${other.priority}`;
  return "foi criada antes";
}
