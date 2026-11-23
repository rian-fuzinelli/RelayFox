import { Gauge, KeyRound, Radio, ShieldCheck, Menu, X } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { Link } from "react-router";
import { useSession } from "@/auth/auth";
import { Fox } from "./Fox";
import { Journey } from "./Journey";
import "./landing.css";
import "./landing.motion.css";
import { useReveal } from "./lib/useReveal";
import { Playground } from "./playground/Playground";
import { Capabilities } from "./sections/Capabilities";
import { Cases } from "./sections/Cases";
import { GettingStarted } from "./sections/GettingStarted";
import { Guarantees } from "./sections/Guarantees";
import { Pieces } from "./sections/Pieces";

const sections = [
  { href: "#playground", label: "Playground" },
  { href: "#recursos", label: "Recursos" },
  { href: "#interface", label: "Interface" },
  { href: "#casos", label: "Casos" },
  { href: "#garantias", label: "Garantias" },
  { href: "#comecar", label: "Começar" },
];

/** Marks the section currently under the nav, so the links double as a "you are here". */
function useActiveSection() {
  const [active, setActive] = useState<string | null>(null);

  useEffect(() => {
    if (typeof IntersectionObserver === "undefined") {
      return;
    }
    const targets = sections
      .map((section) => document.querySelector<HTMLElement>(section.href))
      .filter((element): element is HTMLElement => element !== null);
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            setActive(`#${entry.target.id}`);
          }
        }
      },
      { rootMargin: "-45% 0px -50% 0px" },
    );
    targets.forEach((target) => observer.observe(target));
    return () => observer.disconnect();
  }, []);

  return active;
}

function Nav() {
  const session = useSession();
  const [open, setOpen] = useState(false);
  const active = useActiveSection();

  return (
    <header className="rf-nav">
      <div className="rf-nav-inner">
        <Link to="/" className="rf-brand">
          <Fox className="size-8" />
          RelayFox
        </Link>
        <nav aria-label="Seções" className={open ? "rf-nav-links rf-nav-open" : "rf-nav-links"}>
          {sections.map((section) => (
            <a
              key={section.href}
              href={section.href}
              aria-current={active === section.href ? "true" : undefined}
              onClick={() => setOpen(false)}
            >
              {section.label}
            </a>
          ))}
        </nav>
        <div className="rf-nav-actions">
          {session ? (
            <Link to="/app" className="rf-button rf-button-primary">
              Abrir o app
            </Link>
          ) : (
            <>
              <Link to="/login" className="rf-button rf-button-quiet rf-hide-sm">
                Entrar
              </Link>
              <Link to="/register" className="rf-button rf-button-primary">
                Criar conta
              </Link>
            </>
          )}
          <button
            type="button"
            className="rf-button rf-button-quiet rf-menu"
            aria-label={open ? "Fechar menu" : "Abrir menu"}
            aria-expanded={open}
            onClick={() => setOpen((value) => !value)}
          >
            {open ? <X className="size-5" aria-hidden /> : <Menu className="size-5" aria-hidden />}
          </button>
        </div>
      </div>
    </header>
  );
}

function Footer() {
  return (
    <footer className="rf-footer">
      <div className="rf-footer-inner">
        <div>
          <p className="rf-brand">
            <Fox className="size-7" />
            RelayFox
          </p>
          <p className="rf-footer-note">Um laboratório para testar, monitorar e depurar APIs e webhooks.</p>
        </div>
        <nav aria-label="Rodapé" className="rf-footer-links">
          {sections.map((section) => (
            <a key={section.href} href={section.href}>
              {section.label}
            </a>
          ))}
          <Link to="/login">Entrar</Link>
        </nav>
        <p className="rf-footer-note">Feito com .NET 10, PostgreSQL, Redis e React.</p>
      </div>
    </footer>
  );
}

export function LandingPage() {
  const session = useSession();
  const root = useRef<HTMLDivElement>(null);
  useReveal(root);

  return (
    <div className="rf-site" ref={root}>
      <a href="#playground" className="rf-skip">
        Pular para o playground
      </a>
      <Nav />
      <main>
        <section className="rf-hero" aria-labelledby="hero-title">
          <div className="rf-hero-copy">
            <h1 id="hero-title">
              <span>Toda requisição deixa rastro.</span>
              <span>Aqui você segue o caminho inteiro.</span>
            </h1>
            <p>
              Capture webhooks, monte requests, simule APIs que ainda não existem e reenvie o que já aconteceu. Tudo numa linha do tempo, ao vivo, com os segredos fora do histórico.
            </p>
            <div className="rf-hero-actions">
              <Link to={session ? "/app" : "/register"} className="rf-button rf-button-primary rf-button-lg">
                {session ? "Abrir o app" : "Criar conta grátis"}
              </Link>
              <a href="#playground" className="rf-button rf-button-outline rf-button-lg">
                Testar sem conta
              </a>
              <a href="#comecar" className="rf-text-link">
                Rodar na minha máquina
              </a>
            </div>
          </div>
          <Journey />
        </section>


        <Playground />
        <ul className="rf-trust" aria-label="Garantias rápidas">
          <li><KeyRound className="size-4" aria-hidden /><strong>Segredos mascarados</strong><span>Headers sensíveis não vão para o histórico.</span></li>
          <li><Radio className="size-4" aria-hidden /><strong>Ao vivo</strong><span>Eventos chegam pela SignalR, sem recarregar.</span></li>
          <li><Gauge className="size-4" aria-hidden /><strong>Limite por IP</strong><span>Rate limit nas URLs públicas, com 429 explicado.</span></li>
          <li><ShieldCheck className="size-4" aria-hidden /><strong>Testado de ponta a ponta</strong><span>PostgreSQL e Redis reais nos testes.</span></li>
        </ul>
        <Capabilities />
        <Pieces />
        <Cases />
        <Guarantees />
        <GettingStarted />
      </main>
      <Footer />
    </div>
  );
}
