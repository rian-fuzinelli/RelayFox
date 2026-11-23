/**
 * A browser-side copy of the API's placeholder rules (Shared/Templating/PlaceholderTemplate.cs), used only by the
 * landing playground: single pass, `\{{` escapes, unknown names stay literal and are reported as missing.
 */
export type Resolved = { text: string; masked: string; missing: string[]; used: string[] };

export type Variable = { value: string; secret?: boolean };

const placeholder = /\\\{\{|\{\{\s*([A-Za-z_][A-Za-z0-9_.-]{0,99}(?:\.\*)?)\s*\}\}/g;

export function resolve(template: string, lookup: (name: string) => Variable | undefined): Resolved {
  const missing = new Set<string>();
  const used = new Set<string>();
  let masked = "";
  let last = 0;
  let text = "";
  for (const match of template.matchAll(placeholder)) {
    const before = template.slice(last, match.index);
    text += before;
    masked += before;
    last = match.index + match[0].length;
    if (match[0] === "\\{{") {
      text += "{{";
      masked += "{{";
      continue;
    }

    const name = match[1] ?? "";
    const variable = lookup(name);
    if (!variable) {
      missing.add(name);
      text += match[0];
      masked += match[0];
      continue;
    }

    used.add(name);
    text += variable.value;
    masked += variable.secret ? "***" : variable.value;
  }

  const rest = template.slice(last);
  return { text: text + rest, masked: masked + rest, missing: [...missing], used: [...used] };
}
