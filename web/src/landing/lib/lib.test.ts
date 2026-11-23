import { describe, expect, it } from "vitest";
import { tokenize } from "./highlight";
import { parsePattern, pickRule, reason, type Rule } from "./routes";
import { resolve } from "./template";

describe("template (mirrors the API rules)", () => {
  const vars: Record<string, { value: string; secret?: boolean }> = { baseurl: { value: "https://api" }, token: { value: "s3cr3t", secret: true } };
  const lookup = (name: string) => vars[name.toLowerCase()];

  it("resolves, masks secrets and reports what is missing", () => {
    const result = resolve("{{baseUrl}}/x?t={{ token }}&l={{loja}}", lookup);

    expect(result.text).toBe("https://api/x?t=s3cr3t&l={{loja}}");
    expect(result.masked).toBe("https://api/x?t=***&l={{loja}}");
    expect(result.missing).toEqual(["loja"]);
  });

  it("keeps escaped braces and is single pass", () => {
    expect(resolve("\\{{baseUrl}} {{a}}", (name) => (name === "a" ? { value: "{{baseUrl}}" } : undefined)).text).toBe("{{baseUrl}} {{baseUrl}}");
  });

  it("accepts the .* suffix used by wildcards", () => {
    expect(resolve("{{request.path.*}}", (name) => (name === "request.path.*" ? { value: "a/b" } : undefined)).text).toBe("a/b");
  });
});

describe("routes (mirrors the Mock Server specificity order)", () => {
  const rule = (id: string, method: string, path: string, priority = 0, conditions = 0): Rule => ({ id, method, path, priority, conditions });

  it.each([
    ["/pedidos/especial", "literal"],
    ["/pedidos/42", "param"],
    ["/pedidos/42/itens", "wildcard"],
  ])("%s is answered by the %s rule", (path, expected) => {
    const rules = [rule("param", "GET", "/pedidos/{id}"), rule("literal", "GET", "/pedidos/especial"), rule("wildcard", "ANY", "/pedidos/*")];
    expect(pickRule(rules, "GET", path).match?.rule.id).toBe(expected);
  });

  it("uses conditions, then method, then priority as tie-breakers", () => {
    expect(pickRule([rule("plain", "GET", "/x"), rule("cond", "GET", "/x", 0, 1)], "GET", "/x").match?.rule.id).toBe("cond");
    expect(pickRule([rule("any", "ANY", "/x"), rule("get", "GET", "/x")], "GET", "/x").match?.rule.id).toBe("get");
    expect(pickRule([rule("p2", "GET", "/x", 2), rule("p1", "GET", "/x", 1)], "GET", "/x").match?.rule.id).toBe("p1");
  });

  it("captures parameters and decodes segments", () => {
    const { match } = pickRule([rule("files", "GET", "/files/{name}/*")], "GET", "/files/a%20b/c/d.txt");
    expect(match?.params).toEqual({ name: "a b" });
    expect(match?.wildcard).toBe("c/d.txt");
  });

  it.each(["pedidos", "/a/*/b", "/{x}/{x}", "/a{b}"])("rejects the invalid pattern %s", (pattern) => {
    expect(typeof parsePattern(pattern)).toBe("string");
  });

  it("explains why a rule wins", () => {
    expect(reason(rule("a", "GET", "/x/y"), rule("b", "GET", "/x/{id}"))).toContain("mais partes fixas");
    expect(reason(rule("a", "GET", "/x", 0), rule("b", "GET", "/x", 3))).toBe("tem prioridade 0, que vem antes de 3");
  });
});

describe("highlight", () => {
  it("tags keys, strings, numbers and placeholders inside strings", () => {
    const kinds = tokenize('{"id": "{{request.path.id}}", "n": 4}', "json").filter((t) => t.kind && t.kind !== "punct");

    expect(kinds.map((t) => [t.kind, t.text])).toEqual([
      ["key", '"id"'],
      ["string", '"'],
      ["placeholder", "{{request.path.id}}"],
      ["string", '"'],
      ["key", '"n"'],
      ["number", "4"],
    ]);
  });

  it("keeps the original text intact", () => {
    const code = "GET {{baseUrl}}/x\nAuthorization: Bearer {{token}}";
    expect(tokenize(code, "http").map((t) => t.text).join("")).toBe(code);
  });
});
