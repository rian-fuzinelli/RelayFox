import type { ReactNode } from "react";

export type Language = "json" | "http" | "shell";

/** Token classes, styled in index.css (.tok-*). */
type Token = { text: string; kind?: "key" | "string" | "number" | "literal" | "placeholder" | "method" | "comment" | "punct" | "flag" };

const rules: Record<Language, [RegExp, Token["kind"]][]> = {
  json: [
    [/\{\{[^}]*\}\}/y, "placeholder"],
    [/"(?:[^"\\]|\\.)*"(?=\s*:)/y, "key"],
    [/"(?:[^"\\]|\\.)*"/y, "string"],
    [/-?\d+(?:\.\d+)?/y, "number"],
    [/\b(?:true|false|null)\b/y, "literal"],
    [/[{}[\],:]/y, "punct"],
  ],
  http: [
    [/\{\{[^}]*\}\}/y, "placeholder"],
    [/^(?:GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS|ANY)\b/my, "method"],
    [/^[A-Za-z-]+(?=:)/my, "key"],
    [/#.*$/my, "comment"],
  ],
  shell: [
    [/#.*$/my, "comment"],
    [/\{\{[^}]*\}\}/y, "placeholder"],
    [/'(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*"/y, "string"],
    [/\s-{1,2}[A-Za-z-]+/y, "flag"],
    [/^(?:curl|docker|dotnet|npm|cp|Copy-Item|Invoke-RestMethod)\b/my, "method"],
  ],
};

/** A tiny, dependency-free highlighter: enough for the short snippets on the landing page. */
export function tokenize(code: string, language: Language): Token[] {
  const tokens: Token[] = [];
  let plain = "";
  let index = 0;
  outer: while (index < code.length) {
    for (const [pattern, kind] of rules[language]) {
      pattern.lastIndex = index;
      const match = pattern.exec(code);
      if (match && match.index === index && match[0].length > 0) {
        if (plain) tokens.push({ text: plain });
        plain = "";
        // Placeholders inside strings are highlighted on their own, so split strings around them.
        if (kind === "string" && match[0].includes("{{")) {
          for (const part of match[0].split(/(\{\{[^}]*\}\})/)) {
            if (part) tokens.push({ text: part, kind: part.startsWith("{{") ? "placeholder" : "string" });
          }
        } else {
          tokens.push({ text: match[0], kind });
        }

        index += match[0].length;
        continue outer;
      }
    }

    plain += code[index];
    index++;
  }

  if (plain) tokens.push({ text: plain });
  return tokens;
}

export function Highlighted({ code, language }: { code: string; language: Language }): ReactNode {
  return tokenize(code, language).map((token, index) =>
    token.kind ? (
      <span key={index} className={`tok-${token.kind}`}>
        {token.text}
      </span>
    ) : (
      token.text
    ),
  );
}
