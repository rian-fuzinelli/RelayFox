/// <reference types="vitest/config" />
import { fileURLToPath, URL } from "node:url";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// The API runs on :5113 in Development (Properties/launchSettings.json). Proxying keeps the browser
// on one origin, so no CORS setup is needed for local development.
const api = process.env.RELAYFOX_API ?? "http://localhost:5113";

// GitHub Pages serves the site under /<repo>/; the deploy workflow sets BASE_PATH accordingly.
const base = process.env.BASE_PATH ?? "/";

export default defineConfig({
  base,
  plugins: [react(), tailwindcss()],
  resolve: { alias: { "@": fileURLToPath(new URL("./src", import.meta.url)) } },
  server: {
    port: 5173,
    proxy: {
      "/api": api,
      "/hubs": { target: api, ws: true },
      "/in": api,
      "/mock": api,
    },
  },
  test: {
    environment: "jsdom",
    globals: true,
    setupFiles: ["./src/test/setup.ts"],
    css: false,
    restoreMocks: true,
  },
});
