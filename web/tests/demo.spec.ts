import { expect, test, type Page } from "@playwright/test";

async function begin(page: Page, options: { slow?: boolean; currency?: string } = {}) {
  await page.goto("/");
  await page.getByRole("button", { name: "כניסה כלקוח א׳" }).click();
  await expect(page.getByRole("button", { name: "חשבון דמו חדש" })).toBeVisible();
  const startNew = page.getByRole("button", { name: "התחלת Checkout חדש" });
  if (await startNew.isVisible()) await startNew.click();
  await page.getByRole("button", { name: options.slow ? "Timeout בעדכון הליבה" : "חשבון דמו חדש" }).click();
  const bill = await page.getByLabel("מזהה חשבון").inputValue();
  if (options.currency) await page.getByLabel("מטבע לחיוב").selectOption(options.currency);
  await page.getByRole("button", { name: "הצגת סכום לחיוב" }).click();
  await expect(page.getByText("הסכום לחיוב", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "אישור ותשלום" }).click();
  await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();
  return bill;
}

test("checkout completes through the signed provider demo", async ({ page }) => {
  await begin(page, { currency: "USD" });
  await expect(page.getByText(/33\.94/)).toBeVisible();
  await page.getByRole("button", { name: "דמה חיוב מוצלח" }).click();
  await expect(page.getByText("הושלם", { exact: true })).toBeVisible();
});

test("resumes the same payment after closing or opening tabs and protects it from other sessions", async ({ page, browser, baseURL }) => {
  await begin(page);
  const paymentId = await page.locator(".payment-reference bdi").innerText();
  const otherTab = await page.context().newPage();
  await otherTab.goto("/");
  await expect(otherTab.locator(".payment-reference bdi")).toHaveText(paymentId);
  await page.close();
  await otherTab.close();

  const reopened = await page.context().newPage();
  let release!: () => void;
  const wait = new Promise<void>(resolve => { release = resolve; });
  await reopened.route("**/api/paybill/payments/current", async route => { await wait; await route.continue(); }, { times: 1 });
  await reopened.goto("/");
  await expect(reopened.getByText("משחזרים את התשלום מהשרת…")).toBeVisible();
  await expect(reopened.getByRole("button", { name: "רענון סטטוס" })).toHaveCount(0);
  release();
  await expect(reopened.locator(".payment-reference bdi")).toHaveText(paymentId);
  await expect(reopened.getByText("ממתין לספק", { exact: true })).toBeVisible();

  const isolated = await browser.newContext({ baseURL });
  try {
    const visitor = await isolated.newPage();
    await visitor.goto("/");
    await expect(visitor.getByRole("button", { name: "כניסה כלקוח ב׳" })).toBeVisible();
    expect((await visitor.request.get("/payments/current")).status()).toBe(401);
    await visitor.getByRole("button", { name: "כניסה כלקוח ב׳" }).click();
    await expect(visitor.getByRole("button", { name: "התנתקות" })).toBeVisible();
    await expect(visitor.getByText(paymentId, { exact: true })).toHaveCount(0);
    expect((await visitor.request.get(`/payments/${paymentId}`)).status()).toBe(404);
  } finally {
    await isolated.close();
  }

  await reopened.bringToFront();
  const auth = await reopened.request.post("/_dev/tokens/customer-a");
  const { accessToken } = await auth.json();
  const outcome = await reopened.request.post("/webhooks/demo", {
    headers: { Authorization: `Bearer ${accessToken}` },
    data: { paymentId, outcome: "charged" },
  });
  expect(outcome.ok()).toBeTruthy();
  await expect(reopened.getByText("הושלם", { exact: true })).toBeVisible();
  await expect(reopened.getByText("הסטטוס מתעדכן אוטומטית")).toHaveCount(0);
  const simultaneous = await reopened.context().newPage();
  await simultaneous.goto("/");
  await expect(simultaneous.locator(".payment-reference bdi")).toHaveText(paymentId);
  await simultaneous.getByRole("button", { name: "התנתקות" }).click();
  await expect(reopened.getByRole("button", { name: "כניסה כלקוח א׳" })).toBeVisible();
  await expect(reopened.getByText(paymentId, { exact: true })).toHaveCount(0);
});

test("core acknowledgement timeout appears in operations audit", async ({ page }) => {
  const bill = await begin(page, { slow: true });
  await page.getByRole("button", { name: "דמה חיוב מוצלח" }).click();
  await expect(page.getByText("חויב · ממתין לאישור הליבה", { exact: true })).toBeVisible();
  await page.getByRole("link", { name: "מסוף תפעול" }).click();
  await page.getByRole("button", { name: "כניסה כמפעיל דמו" }).click();
  await page.getByLabel("חיפוש").fill(bill);
  await page.getByRole("button", { name: "סינון" }).click();
  await expect(page.getByRole("row")).toHaveCount(2);
  await page.getByRole("button", { name: "פרטים" }).click();
  await expect(page.getByText("CoreUpdateUnconfirmed", { exact: true })).toBeVisible();
  await expect(page.getByText("ChargeConfirmed", { exact: true })).toBeVisible();
});

test("operations makes the capped list and first details action visible", async ({ page }) => {
  const payments = Array.from({ length: 100 }, (_, index) => ({
    id: String(index),
    checkoutId: String(index),
    billId: `BILL-DEMO-0123456789ABCDEF0123456789ABCDE${index % 10}`,
    status: "ChargedAwaitingCore",
    amountMinor: 12000,
    currency: "ILS",
    method: "card",
    blocked: true,
  }));
  await page.route(/\/api\/paybill\/operations-dashboard(?:\?.*)?$/, route => route.fulfill({
    json: { payments, summary: { ChargedAwaitingCore: 210 } },
  }));
  await page.goto("/operations-console");
  await page.getByRole("button", { name: "כניסה כמפעיל דמו" }).click();
  await expect(page.getByRole("status")).toHaveText("הרשימה מציגה עד 100 תוצאות לפי הסינון.");
  await expect(page.getByRole("row")).toHaveCount(101);
  const details = page.getByRole("button", { name: "פרטים" }).first();
  await expect(details).toBeVisible();
  const fitsHorizontally = await details.evaluate(button => {
    const bounds = button.getBoundingClientRect();
    const table = button.closest(".table-wrap")!.getBoundingClientRect();
    return bounds.left >= Math.max(0, table.left) && bounds.right <= Math.min(window.innerWidth, table.right);
  });
  expect(fitsHorizontally).toBe(true);
});

test("three declines force an instrument change and operator block prevents another attempt", async ({ page }) => {
  const bill = await begin(page);
  for (let attempt = 0; attempt < 3; attempt++) {
    await page.getByRole("button", { name: "דמה דחייה" }).click();
    await expect(page.getByText("נדחה", { exact: true })).toBeVisible();
    await page.getByRole("button", { name: "ניסיון נוסף" }).click();
    await page.getByRole("button", { name: "אישור ותשלום" }).click();
    if (attempt < 2) await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();
  }
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Choose another payment instrument");
  await page.getByLabel("אמצעי תשלום").selectOption("wallet-demo-01");
  await page.getByRole("button", { name: "אישור ותשלום" }).click();
  await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "דמה דחייה" }).click();
  await expect(page.getByText("נדחה", { exact: true })).toBeVisible();

  const ops = await page.context().newPage();
  await ops.goto("/operations-console");
  await ops.getByRole("button", { name: "כניסה כמפעיל דמו" }).click();
  await ops.getByLabel("חיפוש").fill(bill);
  await ops.getByRole("button", { name: "סינון" }).click();
  await expect(ops.getByRole("row")).toHaveCount(5);
  await ops.getByRole("button", { name: "פרטים" }).first().click();
  await ops.getByLabel("סיבת חסימה").fill("בדיקת דמו אוטומטית");
  await ops.getByRole("button", { name: "חסימת ניסיונות נוספים" }).click();
  await expect(ops.getByText("CheckoutBlocked", { exact: true })).toBeVisible();
  await page.bringToFront();
  await page.getByRole("button", { name: "ניסיון נוסף" }).click();
  await page.getByRole("button", { name: "אישור ותשלום" }).click();
  await expect(page.getByRole("main").getByRole("alert")).toContainText("Checkout is blocked");
});

test("a retry can complete even if an operator blocks future attempts while it is in flight", async ({ page }) => {
  const bill = await begin(page);
  await page.getByRole("button", { name: "דמה דחייה" }).click();
  await expect(page.getByText("נדחה", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "ניסיון נוסף" }).click();
  await page.getByLabel("אמצעי תשלום").selectOption("wallet-demo-01");
  await page.getByRole("button", { name: "אישור ותשלום" }).click();
  await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();

  const ops = await page.context().newPage();
  await ops.goto("/operations-console");
  await ops.getByRole("button", { name: "כניסה כמפעיל דמו" }).click();
  await ops.getByLabel("חיפוש").fill(bill);
  await ops.getByRole("button", { name: "סינון" }).click();
  await expect(ops.getByRole("row")).toHaveCount(3);
  await ops.getByRole("button", { name: "פרטים" }).first().click();
  await ops.getByLabel("סיבת חסימה").fill("עצרנו ניסיונות חדשים");
  await ops.getByRole("button", { name: "חסימת ניסיונות נוספים" }).click();
  await expect(ops.getByText("CheckoutBlocked", { exact: true })).toBeVisible();
  await page.bringToFront();
  await page.getByRole("button", { name: "דמה חיוב מוצלח" }).click();
  await expect(page.getByText("הושלם", { exact: true })).toBeVisible();
});
