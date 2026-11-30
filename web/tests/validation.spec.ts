import { expect, test, type Page } from "@playwright/test";

function checkoutAlert(page: Page) {
  return page.getByRole("main").getByRole("alert");
}

async function openNewCheckout(page: Page) {
  await page.goto("/");
  await page.getByRole("button", { name: "כניסה כלקוח א׳" }).click();
  const newCheckout = page.getByRole("button", { name: "התחלת Checkout חדש" });
  const bill = page.getByLabel("מזהה חשבון");
  await expect(bill).toBeVisible();
  if (await newCheckout.isVisible()) await newCheckout.click();
  return bill;
}

for (const [name, value] of [
  ["blank", "   "],
  ["unsupported characters", "BILL/100"],
  ["over 64 characters", "B".repeat(65)],
]) {
  test(`Checkout rejects a bill reference with ${name}`, async ({ page }) => {
    const bill = await openNewCheckout(page);
    await bill.fill(value);
    await expect(page.getByRole("button", { name: "הצגת סכום לחיוב" })).toBeDisabled();
    if (value.trim()) {
      await expect(bill).toHaveAttribute("aria-invalid", "true");
      await expect(checkoutAlert(page)).toContainText("מזהה חשבון חייב להכיל");
    }
    await page.getByRole("button", { name: "חשבון דמו חדש" }).click();
    await expect(bill).toHaveAttribute("aria-invalid", "false");
    await expect(page.getByRole("button", { name: "הצגת סכום לחיוב" })).toBeEnabled();
  });
}

for (const [reference, expected] of [
  ["BILL-CLOSED", "Bill is not payable"],
  ["BILL-UNAVAILABLE", "Bill validation temporarily unavailable"],
]) {
  test(`Checkout displays the server error and allows recovery from ${reference}`, async ({ page }) => {
    const bill = await openNewCheckout(page);
    const quote = page.getByRole("button", { name: "הצגת סכום לחיוב" });
    await bill.fill(reference);
    await quote.click();
    await expect(checkoutAlert(page)).toContainText(expected);
    await expect(page.getByRole("button", { name: "אישור ותשלום" })).toHaveCount(0);
    await page.getByRole("button", { name: "חשבון דמו חדש" }).click();
    await quote.click();
    await expect(page.getByRole("button", { name: "אישור ותשלום" })).toBeEnabled();
    await expect(checkoutAlert(page)).toHaveCount(0);
  });
}

test("repeated clicks during submission send just one payment request", async ({ page }) => {
  await openNewCheckout(page);
  await page.getByRole("button", { name: "חשבון דמו חדש" }).click();
  await page.getByRole("button", { name: "הצגת סכום לחיוב" }).click();
  const pay = page.getByRole("button", { name: "אישור ותשלום" });

  let requests = 0;
  let release!: () => void;
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route("**/api/paybill/payments", async route => {
    requests++;
    await held;
    await route.continue();
  });

  try {
    await pay.click();
    await expect.poll(() => requests).toBe(1);
    await expect(pay).toBeDisabled();
    await expect(pay.locator(".checkout-spinner")).toBeVisible();
    await pay.dispatchEvent("click");
  } finally {
    release();
  }
  await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();
  expect(requests).toBe(1);
});

test("the server rejects a changed amount and the original quote can still be paid", async ({ page }) => {
  await openNewCheckout(page);
  await page.getByRole("button", { name: "חשבון דמו חדש" }).click();
  await page.getByRole("button", { name: "הצגת סכום לחיוב" }).click();
  const pay = page.getByRole("button", { name: "אישור ותשלום" });

  await page.route("**/api/paybill/payments", route => {
    const request = route.request();
    return route.continue({ postData: JSON.stringify({ ...request.postDataJSON(), amountMinor: 1 }) });
  }, { times: 1 });

  await pay.click();
  await expect(checkoutAlert(page)).toContainText("A current approved quote is required");
  await expect(page.getByText("ממתין לספק", { exact: true })).toHaveCount(0);
  await pay.click();
  await expect(page.getByText("ממתין לספק", { exact: true })).toBeVisible();
  await expect(checkoutAlert(page)).toHaveCount(0);
});
