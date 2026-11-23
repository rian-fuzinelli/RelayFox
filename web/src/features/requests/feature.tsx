import { Send } from "lucide-react";
import { NavLink, Route, Routes } from "react-router";
import type { FeatureDefinition } from "@/features/registry";
import { PageHeader, cn } from "@/ui";
import { ExecutionPage, History } from "./history";
import { Studio } from "./studio";

const tabClass = ({ isActive }: { isActive: boolean }) =>
  cn("rounded-md px-3 py-1.5 text-sm font-medium hover:bg-surface-muted", isActive ? "bg-surface-muted text-fg" : "text-fg-muted");

function RequestStudio() {
  return (
    <div className="p-8">
      <PageHeader title="Request Studio" description="Monte, envie e salve requisições HTTP. Use {{variavel}} para valores dos environments." />
      <nav aria-label="Request Studio" className="mb-6 flex gap-1">
        <NavLink to="." end className={tabClass}>Editor</NavLink>
        <NavLink to="history" className={tabClass}>Histórico</NavLink>
      </nav>
      <Routes>
        <Route index element={<Studio />} />
        <Route path="history" element={<History />} />
        <Route path="history/:id" element={<ExecutionPage />} />
      </Routes>
    </div>
  );
}

export const feature: FeatureDefinition = {
  id: "requests",
  label: "Request Studio",
  icon: Send,
  order: 10,
  component: RequestStudio,
};
