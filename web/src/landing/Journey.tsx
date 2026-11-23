import { Pause, Play } from "lucide-react";
import { useEffect, useState, type ReactNode } from "react";
import { Fox } from "./Fox";

type Step = { label: string; caption: string; scene: ReactNode };

const steps: Step[] = [
  {
    label: "Capturar",
    caption: "A Stripe chama a sua URL de inbox. O RelayFox guarda o pedido byte a byte.",
    scene: (
      <div className="rf-j-stack">
        <div className="rf-j-row rf-j-pop">
          <span className="rf-j-method">POST</span>
          <span className="rf-j-mono">/in/k3f9q2/stripe</span>
          <span className="rf-j-ok">recebido</span>
        </div>
        <div className="rf-j-row rf-j-dim">
          <span className="rf-j-method">POST</span>
          <span className="rf-j-mono">/in/k3f9q2/github</span>
          <span className="rf-j-muted">há 2 min</span>
        </div>
      </div>
    ),
  },
  {
    label: "Inspecionar",
    caption: "Headers, query e corpo aparecem lado a lado. Os headers sensíveis chegam mascarados.",
    scene: (
      <pre className="rf-j-code rf-j-pop">
        {"Content-Type: application/json\nStripe-Signature: t=1732,v1=9ac…\nAuthorization: ••••••••\n\n{ \"type\": \"payment_intent.succeeded\" }"}
      </pre>
    ),
  },
  {
    label: "Simular",
    caption: "Enquanto a API não existe, um mock responde pelas regras que você escreveu.",
    scene: (
      <div className="rf-j-stack">
        <div className="rf-j-row rf-j-pop">
          <span className="rf-j-method">GET</span>
          <span className="rf-j-mono">/mock/loja/pedidos/42</span>
          <span className="rf-j-ok">200</span>
        </div>
        <pre className="rf-j-code">{'{ "id": 42, "status": "pago" }'}</pre>
      </div>
    ),
  },
  {
    label: "Reenviar",
    caption: "Um clique reenvia o mesmo webhook para a sua máquina, quantas vezes precisar.",
    scene: (
      <div className="rf-j-row rf-j-pop">
        <span className="rf-j-method">POST</span>
        <span className="rf-j-mono">localhost:3000/webhooks</span>
        <span className="rf-j-ok">200 · 84 ms</span>
      </div>
    ),
  },
  {
    label: "Rastrear",
    caption: "Na Timeline, cada passo vira um carimbo ligado ao anterior.",
    scene: (
      <ol className="rf-j-chain rf-j-pop">
        <li>Webhook capturado</li>
        <li>Mock respondeu 200</li>
        <li>Replay para localhost</li>
      </ol>
    ),
  },
];

const STEP_MS = 3200;

function prefersReducedMotion() {
  return typeof window !== "undefined" && typeof window.matchMedia === "function" && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

/** The hero's story: one request's trip through RelayFox, step by step. Illustrative, not live data. */
export function Journey() {
  const [index, setIndex] = useState(0);
  const [playing, setPlaying] = useState(() => !prefersReducedMotion());

  useEffect(() => {
    if (!playing) {
      return;
    }
    const timer = window.setTimeout(() => setIndex((value) => (value + 1) % steps.length), STEP_MS);
    return () => window.clearTimeout(timer);
  }, [index, playing]);

  const step = steps[index];
  if (!step) {
    return null;
  }

  return (
    <figure className="rf-journey" aria-label="A viagem de um request pelo RelayFox">
      <Fox className="rf-journey-fox" />
      <div className="rf-window">
        <div className="rf-window-bar" aria-hidden="true">
          <span className="rf-window-dots" />
          <span className="rf-window-url">relayfox.app/w/loja/timeline</span>
        </div>
        <div className="rf-j-scene" key={index}>
          {step.scene}
        </div>
        <div className="rf-j-progress" aria-hidden="true">
          <span className={playing ? "rf-j-bar rf-j-bar-run" : "rf-j-bar"} key={`${index}-${playing}`} />
        </div>
      </div>
      <div className="rf-j-controls">
        <button
          type="button"
          className="rf-j-play"
          aria-label={playing ? "Pausar a animação" : "Tocar a animação"}
          onClick={() => setPlaying((value) => !value)}
        >
          {playing ? <Pause className="size-4" aria-hidden /> : <Play className="size-4" aria-hidden />}
        </button>
        <div className="rf-j-steps" role="group" aria-label="Passos">
          {steps.map((item, i) => (
            <button
              key={item.label}
              type="button"
              className={i === index ? "rf-j-step rf-j-step-on" : "rf-j-step"}
              aria-pressed={i === index}
              onClick={() => setIndex(i)}
            >
              <span className="rf-j-num">{i + 1}</span>
              {item.label}
            </button>
          ))}
        </div>
      </div>
      <figcaption className="rf-j-caption" aria-live="polite">
        {index + 1}. {step.caption}
      </figcaption>
    </figure>
  );
}
