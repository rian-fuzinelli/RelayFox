import { afterEach, describe, expect, it, vi } from "vitest";

describe("apiUrl", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
    vi.resetModules();
  });

  it("keeps paths relative when VITE_API_URL is not set", async () => {
    vi.stubEnv("VITE_API_URL", "");
    const { apiUrl } = await import("./base");
    expect(apiUrl("/api/auth/login")).toBe("/api/auth/login");
  });

  it("prefixes the configured API origin without doubling slashes", async () => {
    vi.stubEnv("VITE_API_URL", "https://relayfox-api.example.com/");
    const { apiUrl } = await import("./base");
    expect(apiUrl("/hubs/inbox")).toBe("https://relayfox-api.example.com/hubs/inbox");
  });
});
