/** Real situations, each shown as the screen you would be looking at. */
export function Cases() {
  return (
    <section id="casos" aria-labelledby="casos-title" className="rf-section">
      <header className="rf-section-head">
        <h2 id="casos-title">Do jeito que aparece no dia a dia</h2>
        <p>Quatro situações comuns de quem integra com APIs de terceiros, e o que o RelayFox mostra em cada uma.</p>
      </header>

      <div className="rf-cases">
        <article className="rf-case">
          <div className="rf-case-screen">
            <div className="rf-mini-bar"><span>Event Inspector</span><span className="rf-dot rf-dot-on" aria-hidden /></div>
            <ul className="rf-mini-list">
              <li><b>POST</b> /stripe <i>charge.paid</i></li>
              <li><b>POST</b> /stripe <i>charge.refunded</i></li>
              <li><b>POST</b> /stripe <i>customer.created</i></li>
            </ul>
          </div>
          <h3>Ver o que o Stripe manda de verdade</h3>
          <p>Aponte o webhook do provedor para a sua inbox, veja o payload real e reenvie para o seu localhost depois de corrigir o handler.</p>
        </article>

        <article className="rf-case">
          <div className="rf-case-screen">
            <div className="rf-mini-bar"><span>GET /frete/01310-100</span><span>1,2 s</span></div>
            <pre>{`{ "cep": "01310-100",
  "prazo": 3,
  "valor": 19.9 }`}</pre>
          </div>
          <h3>Simular a transportadora que ainda não liberou a API</h3>
          <p>Um mock com atraso e um cenário de erro por header deixa o front pronto antes da integração de verdade.</p>
        </article>

        <article className="rf-case">
          <div className="rf-case-screen">
            <div className="rf-mini-bar"><span>Smoke test em staging</span><span>3 de 4 passaram</span></div>
            <ul className="rf-mini-run">
              <li data-state="ok">Login</li>
              <li data-state="ok">Catálogo</li>
              <li data-state="ok">Carrinho</li>
              <li data-state="fail">Checkout falhou com 502</li>
            </ul>
          </div>
          <h3>Conferir o staging antes do deploy</h3>
          <p>Uma collection com os fluxos principais, rodada pela CI com uma chave de API, avisa o que quebrou antes de chegar ao cliente.</p>
        </article>

        <article className="rf-case">
          <div className="rf-case-screen">
            <div className="rf-mini-bar"><span>Timeline</span><span>falhas</span></div>
            <ul className="rf-mini-list">
              <li><b>webhook</b> POST /parceiro/pedidos</li>
              <li><b>replay</b> → api.interna/pedidos</li>
              <li><b>execução</b> <i>422 campo cpf</i></li>
            </ul>
          </div>
          <h3>Achar onde a integração do parceiro quebra</h3>
          <p>A cadeia mostra o webhook original, o replay e a resposta da sua API lado a lado, com os segredos mascarados.</p>
        </article>
      </div>
    </section>
  );
}
