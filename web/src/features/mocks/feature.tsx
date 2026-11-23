import { Server } from "lucide-react";
import { Link, Route, Routes, useParams } from "react-router";
import { messageOf } from "@/api/errors";
import type { FeatureDefinition } from "@/features/registry";
import { Badge, Card, ErrorBanner, PageHeader, Spinner } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { MockDetail } from "./MockDetail";
import { MocksList } from "./MocksList";
import { formatDate, toLines, useCall } from "./api";

function Message({ title, headers, body, bodyBase64, bodyFormat }: { title: string; headers: Record<string, string[]>; body: string | null; bodyBase64: string; bodyFormat: string }) {
  return (
    <Card className="min-w-0">
      <h2 className="mb-2 font-semibold">{title}</h2>
      <h3 className="text-xs font-medium text-fg-muted">Headers</h3>
      <pre className="mb-3 overflow-auto whitespace-pre-wrap break-all font-mono text-xs">{toLines(headers) || "—"}</pre>
      <h3 className="text-xs font-medium text-fg-muted">Body ({bodyFormat})</h3>
      <pre className="max-h-96 overflow-auto whitespace-pre-wrap break-all font-mono text-xs">
        {bodyFormat === "empty" ? "—" : bodyFormat === "binary" ? `(binário, base64) ${bodyBase64}` : (body ?? "")}
      </pre>
    </Card>
  );
}

function CallDetailPage() {
  const { token } = useWorkspace();
  const { id = "", callId = "" } = useParams();
  const call = useCall(id, callId);
  return (
    <div className="p-8">
      <PageHeader
        title="Detalhe da chamada"
        actions={<Link className="text-sm text-accent hover:underline" to={`/w/${token}/mocks/${id}`}>← Voltar ao mock server</Link>}
      />
      {call.isPending && <Spinner />}
      {call.isError && <ErrorBanner message={messageOf(call.error)} />}
      {call.data && (
        <div className="flex flex-col gap-4">
          <div className="flex flex-wrap items-center gap-3 text-sm">
            <Badge tone="accent" className="font-mono">{call.data.method}</Badge>
            <span className="font-mono">{call.data.path}{call.data.request.queryString}</span>
            <Badge tone={call.data.outcome === "matched" ? "success" : "warning"}>{call.data.outcome}</Badge>
            <span>Status {call.data.status}</span>
            <span className="text-fg-muted">{call.data.durationMs} ms (atraso {call.data.delayMs} ms) · {formatDate(call.data.receivedAt)}</span>
            {call.data.ruleName && <span>Regra: <strong>{call.data.ruleName}</strong></span>}
            {call.data.request.sourceIp && <span className="text-fg-muted">IP {call.data.request.sourceIp}</span>}
          </div>
          {call.data.missingVariables.length > 0 && (
            <div role="note" className="rounded-md border border-warning/40 bg-warning/10 px-3 py-2 text-sm">
              Variáveis sem valor: <span className="font-mono">{call.data.missingVariables.join(", ")}</span>
            </div>
          )}
          {call.data.notes && <p className="rounded-md bg-surface-muted px-3 py-2 text-sm">Notas: {call.data.notes}</p>}
          <div className="grid gap-4 lg:grid-cols-2">
            <Message title="Request" {...call.data.request} />
            <Message title="Resposta" {...call.data.response} />
          </div>
        </div>
      )}
    </div>
  );
}

function MocksFeature() {
  return (
    <Routes>
      <Route index element={<MocksList />} />
      <Route path=":id" element={<MockDetail />} />
      <Route path=":id/calls/:callId" element={<CallDetailPage />} />
    </Routes>
  );
}

export const feature: FeatureDefinition = {
  id: "mocks",
  label: "Mock Server",
  icon: Server,
  order: 40,
  component: MocksFeature,
};
