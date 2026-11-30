import type { components } from "./api/payments.generated";

export type Payment = components["schemas"]["PaymentResponse"];
export type Checkout = { id: string; billId: string; billAmountMinor: number; billCurrency: string };
export type Quote = { id: string; currency: string; amountMinor: number; baseRate: number; margin: number; rounding: string; expiresAt: string };

export class ApiError extends Error {
  constructor(public readonly status: number, message: string) { super(message); }
}

export async function api<T>(path: string, token?: string, body?: object, key?: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(`/api/paybill${path}`, {
    method: body === undefined ? "GET" : "POST",
    cache: "no-store",
    signal,
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(body ? { "Content-Type": "application/json" } : {}),
      ...(key ? { "Idempotency-Key": key } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new ApiError(response.status, problem?.title ?? `הפעולה נדחתה (${response.status})`);
  }
  const data = await response.text();
  return data ? JSON.parse(data) as T : undefined as T;
}

export async function demoToken(identity: "customer-a" | "operator") {
  return (await api<{ accessToken: string }>(`/_dev/tokens/${identity}`, undefined, {})).accessToken;
}

export const labels: Record<string, string> = {
  WaitingForProvider: "ממתין לספק",
  Declined: "נדחה",
  ChargedAwaitingCore: "חויב · ממתין לאישור הליבה",
  Completed: "הושלם",
};

export function money(amount: number | string, currency: string) {
  return new Intl.NumberFormat("he-IL", { style: "currency", currency }).format(Number(amount) / 100);
}
