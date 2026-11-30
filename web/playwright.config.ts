import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./tests",
  timeout: 45_000,
  retries: 0,
  workers: 1,
  use: { baseURL: process.env.PAYBILL_DEMO_URL ?? "http://127.0.0.1:5100", actionTimeout: 12_000 },
  projects: [
    { name: "desktop", use: { ...devices["Desktop Chrome"], channel: process.env.PAYBILL_BROWSER_CHANNEL } },
    { name: "mobile", use: { ...devices["Pixel 7"], channel: process.env.PAYBILL_BROWSER_CHANNEL } },
  ],
});
