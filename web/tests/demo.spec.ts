import { expect, test, type Page } from "@playwright/test";

async function begin(page: Page, options: { slow?: boolean; currency?: string } = {}) {
  await page.goto("/");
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
  await page.getByRole("button", { name: "דמה חיוב מוצלח" }).click();
  await expect(page.getByText("הושלם", { exact: true })).toBeVisible();
});
