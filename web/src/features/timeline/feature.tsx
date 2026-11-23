import { History } from "lucide-react";
import { Route, Routes } from "react-router";
import type { FeatureDefinition } from "@/features/registry";
import { EntryPage } from "./EntryPage";
import { TimelineList } from "./TimelineList";

function Timeline() {
  return (
    <Routes>
      <Route index element={<TimelineList />} />
      <Route path=":entryId" element={<EntryPage />} />
    </Routes>
  );
}

export const feature: FeatureDefinition = {
  id: "timeline",
  label: "Timeline",
  icon: History,
  order: 60,
  component: Timeline,
};
