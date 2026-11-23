import { Settings as SettingsIcon } from "lucide-react";
import type { FeatureDefinition } from "@/features/registry";
import { PageHeader } from "@/ui";
import { useWorkspace } from "@/workspaces/workspace";
import { ApiKeysSection } from "./ApiKeysSection";
import { DangerZone } from "./DangerZone";
import { MembersSection } from "./MembersSection";

function Settings() {
  const { role } = useWorkspace();
  return (
    <div className="flex max-w-3xl flex-col gap-8 p-8">
      <PageHeader
        title="Configurações"
        description={role === "owner" ? "Você é o dono deste workspace." : "Você é membro: só o dono convida, remove pessoas e gerencia chaves."}
      />
      <MembersSection />
      <ApiKeysSection />
      <DangerZone />
    </div>
  );
}

export const feature: FeatureDefinition = {
  id: "settings",
  label: "Configurações",
  icon: SettingsIcon,
  order: 90,
  component: Settings,
};
