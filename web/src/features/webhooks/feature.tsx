import { Webhook } from "lucide-react";
import { Route, Routes } from "react-router";
import type { FeatureDefinition } from "@/features/registry";
import { InboxesPage } from "./InboxesPage";
import { InspectorPage } from "./InspectorPage";

function Webhooks() {
  return (
    <Routes>
      <Route index element={<InboxesPage />} />
      <Route path="inboxes/:inboxToken" element={<InspectorPage />} />
    </Routes>
  );
}

export const feature: FeatureDefinition = {
  id: "webhooks",
  label: "Webhooks",
  icon: Webhook,
  order: 50,
  component: Webhooks,
};
