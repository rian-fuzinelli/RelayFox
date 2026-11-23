import { Check, Copy } from "lucide-react";
import { useId, useRef, useState, type KeyboardEvent, type ReactNode } from "react";
import { cn } from "@/ui";
import { Highlighted, type Language } from "./highlight";

/** Editable code with highlighting: a transparent textarea over a highlighted <pre>, with line numbers. */
export function CodeEditor({
  value,
  onChange,
  language,
  label,
  minRows = 8,
}: {
  value: string;
  onChange: (value: string) => void;
  language: Language;
  label: string;
  minRows?: number;
}) {
  const lines = Math.max(value.split("\n").length, minRows);
  const pre = useRef<HTMLPreElement>(null);

  function keepTabs(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key !== "Tab" || event.shiftKey) return;
    event.preventDefault();
    const target = event.currentTarget;
    const { selectionStart, selectionEnd } = target;
    onChange(`${value.slice(0, selectionStart)}  ${value.slice(selectionEnd)}`);
    requestAnimationFrame(() => target.setSelectionRange(selectionStart + 2, selectionStart + 2));
  }

  return (
    <div className="rf-editor">
      <div className="rf-editor-gutter" aria-hidden>
        {Array.from({ length: lines }, (_, index) => (
          <span key={index}>{index + 1}</span>
        ))}
      </div>
      <div className="rf-editor-body">
        <pre ref={pre} className="rf-editor-layer" aria-hidden>
          <Highlighted code={value} language={language} />
          {"\n"}
        </pre>
        <textarea
          aria-label={label}
          className="rf-editor-layer rf-editor-input"
          spellCheck={false}
          autoCapitalize="off"
          autoComplete="off"
          value={value}
          rows={lines}
          onChange={(event) => onChange(event.target.value)}
          onKeyDown={keepTabs}
          onScroll={(event) => {
            if (pre.current) {
              pre.current.scrollLeft = event.currentTarget.scrollLeft;
            }
          }}
        />
      </div>
    </div>
  );
}

/** Read-only highlighted code with an optional copy button. */
export function CodeBlock({ code, language, title, copyable = true }: { code: string; language: Language; title?: string; copyable?: boolean }) {
  return (
    <figure className="rf-code">
      {(title || copyable) && (
        <figcaption className="rf-code-head">
          <span>{title}</span>
          {copyable && <CopyButton text={code} label={`Copiar ${title ?? "código"}`} />}
        </figcaption>
      )}
      <pre className="rf-code-body">
        <Highlighted code={code} language={language} />
      </pre>
    </figure>
  );
}

export function CopyButton({ text, label, className }: { text: string; label: string; className?: string }) {
  const [state, setState] = useState<"idle" | "done" | "failed">("idle");

  async function copy() {
    try {
      await navigator.clipboard.writeText(text);
      setState("done");
    } catch {
      setState("failed");
    }

    setTimeout(() => setState("idle"), 1600);
  }

  return (
    <button type="button" onClick={() => void copy()} className={cn("rf-copy", className)} aria-label={label}>
      {state === "done" ? <Check className="size-3.5" aria-hidden /> : <Copy className="size-3.5" aria-hidden />}
      <span aria-live="polite">{state === "done" ? "Copiado" : state === "failed" ? "Selecione e copie" : "Copiar"}</span>
    </button>
  );
}

/** Accessible tabs (roving focus with arrow keys). Panels are rendered by the caller. */
export function Tabs<T extends string>({
  tabs,
  value,
  onChange,
  label,
  className,
}: {
  tabs: { id: T; label: ReactNode }[];
  value: T;
  onChange: (id: T) => void;
  label: string;
  className?: string;
}) {
  const id = useId();

  function move(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    const delta = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;
    if (!delta) return;
    event.preventDefault();
    const next = tabs[(index + delta + tabs.length) % tabs.length];
    if (next) {
      onChange(next.id);
      document.getElementById(`${id}-${next.id}`)?.focus();
    }
  }

  return (
    <div role="tablist" aria-label={label} className={cn("rf-tabs", className)}>
      {tabs.map((tab, index) => (
        <button
          key={tab.id}
          id={`${id}-${tab.id}`}
          type="button"
          role="tab"
          aria-selected={tab.id === value}
          tabIndex={tab.id === value ? 0 : -1}
          onClick={() => onChange(tab.id)}
          onKeyDown={(event) => move(event, index)}
          className="rf-tab"
        >
          {tab.label}
        </button>
      ))}
    </div>
  );
}
