"use client";

import { useEffect, useState } from "react";
import { ApiError, api, type Payment } from "./demo-api";

export function isAwaitingUpdate(status: string | undefined) {
  return status === "WaitingForProvider" || status === "ChargedAwaitingCore";
}

export function usePaymentStatus(id: string | undefined, status: string | undefined, signedIn: boolean,
  update: (payment: Payment) => void, sessionChanged: () => void) {
  const [failedPaymentId, setFailedPaymentId] = useState<string>();

  useEffect(() => {
    if (!id || !signedIn || !isAwaitingUpdate(status)) return;

    const lifetime = new AbortController();
    const interval = status === "ChargedAwaitingCore" ? 4_000 : 1_500;
    let timer: ReturnType<typeof setTimeout> | undefined;
    let inFlight = false;
    let settled = false;
    let failures = 0;

    async function poll() {
      if (inFlight || settled || lifetime.signal.aborted || document.hidden) return;
      inFlight = true;
      try {
        const signal = AbortSignal.any([lifetime.signal, AbortSignal.timeout(5_000)]);
        const latest = await api<Payment>(`/payments/${id}`, undefined, undefined, undefined, signal);
        if (lifetime.signal.aborted) return;
        failures = 0;
        setFailedPaymentId(current => current === id ? undefined : current);
        settled = !isAwaitingUpdate(latest.status);
        update(latest);
      } catch (error) {
        if (lifetime.signal.aborted) return;
        if (error instanceof ApiError && (error.status === 401 || error.status === 404)) {
          settled = true;
          sessionChanged();
          return;
        }
        failures++;
        setFailedPaymentId(id);
      } finally {
        inFlight = false;
        if (!settled && !lifetime.signal.aborted && !document.hidden) {
          timer = setTimeout(poll, Math.min(interval * 2 ** Math.min(failures, 3), 15_000));
        }
      }
    }

    function visibilityChanged() {
      clearTimeout(timer);
      if (!document.hidden) void poll();
    }

    document.addEventListener("visibilitychange", visibilityChanged);
    void poll();
    return () => {
      lifetime.abort();
      clearTimeout(timer);
      document.removeEventListener("visibilitychange", visibilityChanged);
    };
  }, [id, status, signedIn, update, sessionChanged]);

  return !!id && isAwaitingUpdate(status) && failedPaymentId === id;
}
