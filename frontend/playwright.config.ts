import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { chromium, defineConfig } from "@playwright/test";

function resolveChromiumExecutable(): string | undefined {
  if (process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH) {
    return process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH;
  }

  const defaultExecutable = chromium.executablePath();
  if (fs.existsSync(defaultExecutable)) {
    return defaultExecutable;
  }

  const msPlaywrightDir = path.join(os.homedir(), ".cache", "ms-playwright");
  if (fs.existsSync(msPlaywrightDir)) {
    const chromiumDirs = fs
      .readdirSync(msPlaywrightDir)
      .filter((entry) => entry.startsWith("chromium-"))
      .sort()
      .reverse();
    for (const dir of chromiumDirs) {
      const candidate = path.join(msPlaywrightDir, dir, "chrome-linux64", "chrome");
      if (fs.existsSync(candidate)) {
        return candidate;
      }
    }
  }

  return undefined;
}

export default defineConfig({
  testDir: "./e2e",
  timeout: 60_000,
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: "list",
  use: {
    baseURL: process.env.E2E_BASE_URL || "http://localhost:5173",
    headless: true,
    acceptDownloads: true,
    trace: "on-first-retry",
    launchOptions: {
      executablePath: resolveChromiumExecutable(),
    },
  },
});
