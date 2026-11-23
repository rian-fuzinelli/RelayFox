import { Menu, X } from "lucide-react";
import { useState } from "react";
import { Link } from "react-router";
import { useSession } from "@/auth/auth";
import { Fox } from "./Fox";
import "./landing.css";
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

function Nav() {
  const session = useSession();
  const [open, setOpen] = useState(false);

  return (
    <header className="rf-nav">
      <div className="rf-nav-inner">
        <Link to="/" className="rf-brand">
          <Fox className="size-8" />
          RelayFox
        </Link>
        <nav aria-label="Seções" className={open ? "rf-nav-links rf-nav-open" : "rf-nav-links"}>
          {sections.map((section) => (
            <a key={section.href} href={section.href} onClick={() => setOpen(false)}>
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

  return (
    <div className="rf-site">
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
          <Fox className="rf-hero-fox" />
        </section>

        <Playground />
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
