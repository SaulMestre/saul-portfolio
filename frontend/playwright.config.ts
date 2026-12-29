import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./e2e",
  testIgnore: ["performance.spec.ts", "design-system-dev.spec.ts"],
  use: { baseURL: "http://127.0.0.1:3000" },
  projects: [{ name: "chromium", use: { ...devices["Desktop Chrome"] } }],
  webServer: [
    {
      command: "node e2e/admin-test-api.mjs",
      url: "http://127.0.0.1:5080/health",
      reuseExistingServer: false,
    },
    {
      command: "npm run start -- --hostname 127.0.0.1",
      url: "http://127.0.0.1:3000/es",
      reuseExistingServer: false,
      env: {
        PORTFOLIO_API_URL: "http://127.0.0.1:5080",
        PORTFOLIO_ADMIN_BACKEND_URL: "",
        PORTFOLIO_ADMIN_ORIGIN: "",
        PORTFOLIO_ADMIN_PROXY_SECRET: "",
      },
    },
  ],
});
