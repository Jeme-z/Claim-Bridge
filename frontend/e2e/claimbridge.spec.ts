import { expect, test } from "@playwright/test";

const DEMO_PASSWORD = process.env.E2E_DEMO_PASSWORD || "ClaimBridge!Demo2026";

test.describe("ClaimBridge End-to-End QA Browser Flows", () => {
  test("Admin login, live dashboard, customer creation, MIS CSV download, audit explorer, and logout", async ({
    page,
  }) => {
    const uniqueSuffix = Date.now();
    const customerName = `E2E Customer ${uniqueSuffix}`;
    const customerEmail = `e2e.${uniqueSuffix}@example.com`;

    // 1. Unauthenticated access redirects to /login
    await page.goto("/");
    await expect(page).toHaveURL(/\/login$/);
    await expect(page.getByText("ClaimBridge Operations")).toBeVisible();

    // 2. Invalid credentials show controlled error banner
    await page.getByLabel("Corporate Email").fill("admin@abcassurance.local");
    await page.getByLabel("Password").fill("WrongPassword!99");
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page.getByText("Sign in failed")).toBeVisible();

    // 3. Valid admin sign-in opens live Management Dashboard
    await page.getByLabel("Password").fill(DEMO_PASSWORD);
    await page.getByRole("button", { name: "Sign in" }).click();
    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByRole("heading", { name: "Operations Dashboard" })).toBeVisible();
    await expect(page.getByText("Customers & Active Policies")).toBeVisible();

    // Toggle to Employee Workstation view and back to Management View
    await page.getByRole("button", { name: /My Workstation/i }).click();
    await expect(page.getByText("My Assigned Claims")).toBeVisible();
    await page.getByRole("button", { name: /Management View/i }).click();
    await expect(page.getByText("Employee Operational Workload")).toBeVisible();

    // 4. Create a new customer via UI and verify persistence
    await page.getByRole("link", { name: "Customers" }).first().click();
    await expect(page).toHaveURL(/\/customers$/);
    await page.getByRole("button", { name: "Register Customer" }).click();
    await page.getByLabel("Full Name").fill(customerName);
    await page.getByLabel("Email Address").fill(customerEmail);
    await page.getByLabel("Phone Number").fill("+91-9810012345");
    await page.getByLabel("City").fill("Bengaluru");
    await page.getByRole("button", { name: "Save Customer" }).click();
    await expect(page.getByText(customerName)).toBeVisible();

    // 5. Open MIS & Reports, verify catalog, and trigger CSV download
    await page.getByRole("link", { name: "MIS & Reports" }).first().click();
    await expect(page).toHaveURL(/\/reports$/);
    await expect(page.getByRole("heading", { name: "MIS & Operational Reporting" })).toBeVisible();
    await expect(page.getByRole("button", { name: /Claims Summary Report/i })).toBeVisible();

    const downloadPromise = page.waitForEvent("download");
    await page.getByRole("button", { name: /Export CSV/i }).click();
    const download = await downloadPromise;
    expect(download.suggestedFilename()).toContain("claimbridge-claims-summary");
    expect(download.suggestedFilename()).toMatch(/\.csv$/);

    // 6. Open Audit Logs and verify immutable audit explorer
    await page.getByRole("link", { name: "Audit Logs" }).first().click();
    await expect(page).toHaveURL(/\/audit$/);
    await expect(page.getByRole("heading", { name: "Compliance & Audit Explorer" })).toBeVisible();
    await expect(page.getByText(/Operational Audit Simulation:/i)).toBeVisible();

    // 7. Sign out cleanly
    await page.getByRole("button", { name: /Arjun Mehta/i }).click();
    await page.getByRole("button", { name: /Sign out/i }).click();
    await expect(page).toHaveURL(/\/login$/);
  });

  test("ClaimsExecutive sees Employee Workstation and RBAC hides write/admin capabilities", async ({
    page,
  }) => {
    await page.goto("/login");
    await page.getByLabel("Corporate Email").fill("claims@abcassurance.local");
    await page.getByLabel("Password").fill(DEMO_PASSWORD);
    await page.getByRole("button", { name: "Sign in" }).click();

    await expect(page).toHaveURL(/\/$/);
    await expect(page.getByText("My Assigned Claims")).toBeVisible();
    await expect(page.getByRole("button", { name: /Management View/i })).toHaveCount(0);

    // CustomersRead only: Register Customer button must be absent
    await page.getByRole("link", { name: "Customers" }).first().click();
    await expect(page).toHaveURL(/\/customers$/);
    await expect(page.getByRole("button", { name: "Register Customer" })).toHaveCount(0);

    // Directly navigating to /reports or /admin/users renders Access Restricted
    await page.goto("/reports");
    await expect(page.getByText("Access Restricted")).toBeVisible();

    await page.goto("/admin/users");
    await expect(page.getByText("Access Restricted")).toBeVisible();
  });
});
