"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { ApiError, api, labels, money, type Checkout, type Payment, type Quote, type QuoteResponse } from "../lib/demo-api";
import { isAwaitingUpdate, usePaymentStatus } from "../lib/use-payment-status";

const statusDetails: Record<string, string> = {
  WaitingForProvider: "בקשת התשלום נשלחה. מחכים לתשובה מספק התשלומים.",
  ChargedAwaitingCore: "הספק אישר את החיוב. עדכון החשבון עדיין ממתין לאישור הליבה.",
  Completed: "התשלום אושר והחשבון עודכן.",
  Declined: "הספק דחה את התשלום. אפשר לנסות שוב או לבחור אמצעי אחר.",
};
type CurrentPayment = { checkout?: Checkout; quote?: Quote; instrument: string; payment: Payment };
const billReferencePattern = /^[A-Za-z0-9-]{1,64}$/;

function Spinner() {
  return <span className="checkout-spinner" aria-hidden="true" />;
}

export default function Home() {
  const [billId, setBillId] = useState("");
  const [currency, setCurrency] = useState("ILS");
  const [instrument, setInstrument] = useState("card-demo-4242");
  const [checkout, setCheckout] = useState<Checkout>();
  const [quote, setQuote] = useState<Quote>();
  const [payment, setPayment] = useState<Payment>();
  const [busy, setBusy] = useState(false);
  const [signedIn, setSignedIn] = useState(false);
  const [restoring, setRestoring] = useState(true);
  const [restorationDelayed, setRestorationDelayed] = useState(false);
  const [authRevision, setAuthRevision] = useState(0);
  const [error, setError] = useState("");
  const channel = useRef<BroadcastChannel | null>(null);
  const operation = useRef<AbortController | null>(null);
  const reservationKey = useRef<{ request: string; id: string } | undefined>(undefined);
  const locked = useRef(false);

  const resetCheckout = useCallback(() => {
    setBillId("");
    setCurrency("ILS");
    setInstrument("card-demo-4242");
    setCheckout(undefined);
    setQuote(undefined);
    setPayment(undefined);
    reservationKey.current = undefined;
  }, []);

  const sessionChanged = useCallback(() => {
    operation.current?.abort();
    resetCheckout();
    setSignedIn(false);
    setRestoring(true);
    setRestorationDelayed(false);
    setAuthRevision(revision => revision + 1);
  }, [resetCheckout]);

  useEffect(() => {
    if (typeof BroadcastChannel === "undefined") return;
    const events = new BroadcastChannel("paybill-demo-auth");
    channel.current = events;
    events.addEventListener("message", sessionChanged);
    return () => {
      events.close();
      channel.current = null;
    };
  }, [sessionChanged]);

  useEffect(() => {
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    async function restore() {
      try {
        const signal = AbortSignal.any([abort.signal, AbortSignal.timeout(4_000)]);
        const current = await api<CurrentPayment | undefined>("/payments/current", undefined, undefined, undefined, signal);
        if (abort.signal.aborted) return;
        if (current) {
          setCheckout(current.checkout ?? undefined);
          setQuote(current.quote ?? undefined);
          setBillId(current.payment.billId);
          setCurrency(current.payment.currency);
          setInstrument(current.instrument);
          setPayment(current.payment);
        }
        setSignedIn(true);
        setRestoring(false);
      } catch (error) {
        if (abort.signal.aborted) return;
        if (error instanceof ApiError && (error.status === 401 || error.status === 403)) {
          setRestoring(false);
          return;
        }
        setRestorationDelayed(true);
        timer = setTimeout(restore, 3_000);
      }
    }
    void restore();
    return () => { abort.abort(); clearTimeout(timer); };
  }, [authRevision]);

  const applyStatus = useCallback((next: Payment) => {
    setPayment(current => current?.id === next.id ? next : current);
  }, []);
  const connectionDelayed = usePaymentStatus(payment?.id, payment?.status, signedIn, applyStatus, sessionChanged);
  const awaiting = isAwaitingUpdate(payment?.status);
  const normalizedBillId = billId.trim();
  const invalidBillId = normalizedBillId.length > 0 && !billReferencePattern.test(normalizedBillId);

  async function run(action: (signal: AbortSignal) => Promise<void>) {
    if (locked.current) return;
    locked.current = true;
    const controller = new AbortController();
    operation.current = controller;
    setBusy(true);
    setError("");
    try {
      await action(controller.signal);
    } catch (err) {
      if (controller.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) sessionChanged();
      setError(err instanceof Error ? err.message : "הפעולה נכשלה");
    } finally {
      operation.current = null;
      locked.current = false;
      setBusy(false);
    }
  }

  function changeSession(identity: "customer-a" | "customer-b" | "sign-out") {
    return run(async (signal) => {
      await api<void>(`/_dev/session/${identity}`, undefined, {}, undefined, signal);
      sessionChanged();
      channel.current?.postMessage("session-changed");
    });
  }

  function loadQuote() {
    if (!checkout && !billReferencePattern.test(normalizedBillId)) return;
    return run(async (signal) => {
      let active = checkout;
      if (!active) {
        active = await api<Checkout>("/checkouts", undefined, { billId: normalizedBillId }, undefined, signal);
        if (signal.aborted) return;
        setCheckout(active);
      }
      const latest = await api<QuoteResponse>(`/checkouts/${active.id}/quotes`, undefined, { currency }, undefined, signal);
      if (!signal.aborted) setQuote(latest);
    });
  }

  function pay() {
    if (!checkout || !quote) return;
    const request = `${quote.id}:${instrument}`;
    if (reservationKey.current?.request !== request) reservationKey.current = { request, id: crypto.randomUUID() };
    const key = reservationKey.current.id;
    return run(async (signal) => {
      const latest = await api<Payment>("/payments", undefined, {
        billId: checkout.billId, checkoutId: checkout.id, quoteId: quote.id,
        currency: quote.currency, amountMinor: quote.amountMinor, instrumentId: instrument,
      }, key, signal);
      if (!signal.aborted) setPayment(latest);
    });
  }

  function provider(outcome: "charged" | "declined") {
    if (!payment) return;
    return run(async (signal) => {
      await api<void>("/webhooks/demo", undefined, { paymentId: payment.id, outcome }, undefined, signal);
    });
  }

  return (
    <main className="shell checkout-workspace">
      <div className="checkout-heading">
        <h1>תשלום חשבון</h1>
        <p className="muted">בדקו את סכום החשבון לפני אישור התשלום.</p>
        {signedIn && <button className="text-button" disabled={busy} onClick={() => changeSession("sign-out")}>התנתקות</button>}
      </div>
      {!signedIn && <section className="card form" aria-label="התחברות לתשלום">
        {restoring ? <div className="payment-status" role="status">
          <Spinner /> {restorationDelayed ? "עדיין מנסים להתחבר לשרת כדי לשחזר את התשלום." : "משחזרים את התשלום מהשרת…"}
        </div> : <>
          <h2>התחברות</h2>
          <div className="chips">
            <button className="primary" disabled={busy} onClick={() => changeSession("customer-a")}>כניסה כלקוח א׳</button>
            <button disabled={busy} onClick={() => changeSession("customer-b")}>כניסה כלקוח ב׳</button>
          </div>
        </>}
        {error && <p className="error" role="alert">{error}</p>}
      </section>}
      {signedIn &&
      <div className="checkout-grid">
      <section className="card form checkout-form" aria-label="פרטי התשלום" aria-busy={busy || restoring}>
        <h2>{payment ? "פרטי הבקשה" : quote ? "אישור התשלום" : "פרטי החשבון"}</h2>
        <label>מזהה חשבון
          <input dir="ltr" placeholder="BILL-100" value={billId} disabled={busy || !!checkout || !!payment}
            aria-invalid={invalidBillId} aria-describedby={invalidBillId ? "bill-id-error" : undefined}
            onChange={(e) => { setBillId(e.target.value); setError(""); }} />
        </label>
        {invalidBillId && <p id="bill-id-error" className="error" role="alert">מזהה חשבון חייב להכיל 1–64 אותיות באנגלית, ספרות או מקפים.</p>}
        <div className="chips" aria-label="חשבונות לדוגמה">
          <button disabled={busy || !!checkout || !!payment} onClick={() => setBillId(`BILL-DEMO-${crypto.randomUUID().replaceAll("-", "")}`)}>חשבון דמו חדש</button>
          <button disabled={busy || !!checkout || !!payment} onClick={() => setBillId(`BILL-SLOW-${crypto.randomUUID().replaceAll("-", "")}`)}>Timeout בעדכון הליבה</button>
        </div>
        <label>מטבע לחיוב
          <select value={currency} disabled={busy || !!payment} onChange={(e) => { setCurrency(e.target.value); setQuote(undefined); }}>
            <option value="ILS">שקל (ILS)</option><option value="USD">דולר (USD)</option><option value="EUR">אירו (EUR)</option>
          </select>
        </label>
        {!quote && !payment && <button className="primary" disabled={busy || !normalizedBillId || invalidBillId} onClick={loadQuote}>{busy && <Spinner />}הצגת סכום לחיוב</button>}
        {quote && <>
          <label>אמצעי תשלום
            <select value={instrument} disabled={busy || !!payment} onChange={(e) => setInstrument(e.target.value)}>
              <option value="card-demo-4242">כרטיס דמו •••• 4242</option>
              <option value="wallet-demo-01">ארנק דמו</option>
            </select>
          </label>
        </>}
        {payment?.status === "Declined" && <button className="primary" disabled={busy} onClick={() => {
            reservationKey.current = undefined;
            setPayment(undefined);
            setError("");
          }}>ניסיון נוסף</button>}
        {error && <p className="error" role="alert">{error}</p>}
        {(checkout || payment) && <button className="text-button" disabled={busy} onClick={() => {
          resetCheckout(); setError("");
        }}>התחלת Checkout חדש</button>}
      </section>
      <aside className="checkout-summary">
        <section className="card summary-card">
          <h2>סיכום לתשלום</h2>
          {checkout && <div className="summary-row"><span>סכום החשבון</span><bdi>{money(checkout.billAmountMinor, checkout.billCurrency)}</bdi></div>}
          <div className="summary-total"><span>הסכום לחיוב</span><strong><bdi>{payment ? money(payment.amountMinor, payment.currency) : quote ? money(quote.amountMinor, quote.currency) : "—"}</bdi></strong></div>
          {quote && !payment && !restoring && <div className="summary-actions">
            <button className="primary" disabled={busy} onClick={pay}>{busy && <Spinner />}אישור ותשלום</button>
            <button className="text-button" disabled={busy} onClick={loadQuote}>רענון הצעת מחיר</button>
          </div>}
          {payment && <div className="payment-status" data-status={payment.status}>
            <div role="status" aria-live="polite" aria-atomic="true">
              <strong>{awaiting && <Spinner />}{labels[payment.status] ?? payment.status}</strong>
              <p>{statusDetails[payment.status]}</p>
              {awaiting && <small className="tracking">{connectionDelayed ? "החיבור לשרת מתעכב. ננסה שוב אוטומטית." : "הסטטוס מתעדכן אוטומטית"}</small>}
            </div>
            <small className="payment-reference">אסמכתה <bdi>{payment.id}</bdi></small>
          </div>}
        </section>
        {payment?.status === "WaitingForProvider" && <section className="demo-tools" aria-label="סימולטור ספק תשלומים">
          <h2>סימולטור ספק תשלומים</h2>
          <div className="chips">
            <button disabled={busy} onClick={() => provider("charged")}>דמה חיוב מוצלח</button>
            <button disabled={busy} onClick={() => provider("declined")}>דמה דחייה</button>
          </div>
        </section>}
      </aside>
      </div>}
    </main>
  );
}
