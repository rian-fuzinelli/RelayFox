import type { LucideIcon } from "lucide-react";
import type { ComponentType } from "react";

/**
 * A screen inside a workspace. Each folder under src/features/ exports one from `feature.tsx`;
 * the router and the sidebar pick it up automatically, so adding a feature touches no shared file.
 */
export type FeatureDefinition = {
  /** Unique id, also the URL segment: /w/:token/<id>. */
  id: string;
  label: string;
  icon: LucideIcon;
  /** Sidebar position (ascending). */
  order: number;
  /** Rendered at /w/:token/<id>/*. Use nested <Routes> inside for sub-pages. */
  component: ComponentType;
};

type FeatureModule = { feature: FeatureDefinition };

const modules = import.meta.glob<FeatureModule>("./*/feature.tsx", { eager: true });

export const features: readonly FeatureDefinition[] = Object.values(modules)
  .map((module) => module.feature)
  .sort((a, b) => a.order - b.order || a.label.localeCompare(b.label));

const duplicate = features.find((feature, index) => features.findIndex((other) => other.id === feature.id) !== index);
if (duplicate) {
  throw new Error(`Two features use the id "${duplicate.id}".`);
}
