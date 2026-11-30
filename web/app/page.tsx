"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { ApiError, api, demoToken, labels, money, type Checkout, type Payment, type Quote } from "../lib/demo-api";
import { isAwaitingUpdate, usePaymentStatus } from "../lib/use-payment-status";

const statusDetails: Record<string, string> = {
  WaitingForProvider: "בקשת התשלום נשלחה. מחכים לתשובה מספק התשלומים.",
  ChargedAwaitingCore: "הספק אישר את החיוב. עדכון החשבון עדיין ממתין לאישור הליבה.",
  Completed: "התשלום אושר והחשבון עודכן.",
  Declined: "הספק דחה את התשלום. אפשר לנסות שוב או לבחור אמצעי אחר.",
};
const storageKey = "paybill.checkout.v1";
type SavedCheckout = { checkout?: Checkout; quote?: Quote; instrument: string; paymentId?: string };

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
  const [mounted, setMounted] = useState(false);
  const [restoring, setRestoring] = useState(false);
  const [restorationDelayed, setRestorationDelayed] = useState(false);
  const [error, setError] = useState("");
  const token = useRef<string | undefined>(undefined);
  const reservationKey = useRef<{ request: string; id: string } | undefined>(undefined);
  const locked = useRef(false);
  useEffect(() => {
    const abort = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    let saved: SavedCheckout | undefined;
    try {
      const item = sessionStorage.getItem(storageKey);
      if (item) saved = JSON.parse(item) as SavedCheckout;
    } catch { /* The checkout can still run without browser storage. */ }
    if (saved?.checkout) {
      setCheckout(saved.checkout);
      setBillId(saved.checkout.billId);
      setInstrument(saved.instrument);
      if (saved.quote) {
        setCurrency(saved.quote.currency);
        setQuote(saved.quote);
      }
    }
    const paymentId = saved?.paymentId;
    if (paymentId) {
      setRestoring(true);
      async function restore() {
        try {
          token.current ??= await demoToken("customer-a");
          if (abort.signal.aborted) return;
          const signal = AbortSignal.any([abort.signal, AbortSignal.timeout(4_000)]);
          const latest = await api<Payment>(`/payments/${paymentId}`, token.current, undefined, undefined, signal);
          if (abort.signal.aborted) return;
          setPayment(latest);
          setRestoring(false);
          setMounted(true);
        } catch (error) {
          if (abort.signal.aborted) return;
          if (error instanceof ApiError && error.status === 404) {
            setCheckout(undefined);
            setQuote(undefined);
            setBillId("");
            setError("התשלום השמור כבר לא נמצא. אפשר לפתוח תשלום חדש.");
            setRestoring(false);
            setMounted(true);
            return;
          }
          setRestorationDelayed(true);
          timer = setTimeout(restore, 3_000);
        }
      }
      void restore();
    } else {
      setMounted(true);
    }
    return () => { abort.abort(); clearTimeout(timer); };
  }, []);

  useEffect(() => {
    if (!mounted || restoring) return;
    try {
      if (!checkout && !payment) sessionStorage.removeItem(storageKey);
      else sessionStorage.setItem(storageKey, JSON.stringify({ checkout, quote, instrument, paymentId: payment?.id }));
    } catch { /* Storage is optional. */ }
  }, [mounted, restoring, checkout, quote, instrument, payment?.id]);

  const applyStatus = useCallback((next: Payment) => {
    setPayment(current => current?.id === next.id ? next : current);
  }, []);
  const connectionDelayed = usePaymentStatus(payment?.id, payment?.status, token.current, applyStatus);
  const awaiting = isAwaitingUpdate(payment?.status);

  async function run(action: (token: string) => Promise<void>) {
    if (locked.current) return;
    locked.current = true;
    setBusy(true);
    setError("");
    try {
      token.current ??= await demoToken("customer-a");
      await action(token.current);
    } catch (err) {
      setError(err instanceof Error ? err.message : "הפעולה נכשלה");
    } finally {
      locked.current = false;
      setBusy(false);
    }
  }

  function loadQuote() {
    return run(async (t) => {
      let active = checkout;
      if (!active) {
        active = await api<Checkout>("/checkouts", t, { billId });
        setCheckout(active);
      }
      setQuote(await api<Quote>(`/checkouts/${active.id}/quotes`, t, { currency }));
    });
  }

  function pay() {
    if (!checkout || !quote) return;
    const request = `${quote.id}:${instrument}`;
    if (reservationKey.current?.request !== request) reservationKey.current = { request, id: crypto.randomUUID() };
    const key = reservationKey.current.id;
    return run(async (t) => setPayment(await api<Payment>("/payments", t, {
      billId: checkout.billId, checkoutId: checkout.id, quoteId: quote.id,
      currency: quote.currency, amountMinor: quote.amountMinor, instrumentId: instrument,
    }, key)));
  }

  function provider(outcome: "charged" | "declined") {
    if (!payment) return;
    return run(async (t) => {
      await api<void>("/webhooks/demo", t, { paymentId: payment.id, outcome });
    });
  }

  return (
    <main className="shell checkout-workspace">
      <div className="checkout-heading">
        <h1>תשלום חשבון</h1>
        <p className="muted">בדקו את סכום החשבון לפני אישור התשלום.</p>
      </div>
      <div className="checkout-grid">
      <section className="card form checkout-form" aria-label="פרטי התשלום" aria-busy={busy || restoring}>
        <h2>{payment ? "פרטי הבקשה" : quote ? "אישור התשלום" : "פרטי החשבון"}</h2>
        <label>מזהה חשבון
          <input dir="ltr" placeholder="BILL-100" value={billId} disabled={!mounted || busy || !!checkout} onChange={(e) => setBillId(e.target.value)} />
        </label>
        <div className="chips" aria-label="חשבונות לדוגמה">
          <button disabled={!mounted || busy || !!checkout} onClick={() => setBillId(`BILL-DEMO-${crypto.randomUUID().replaceAll("-", "")}`)}>חשבון דמו חדש</button>
          <button disabled={!mounted || busy || !!checkout} onClick={() => setBillId(`BILL-SLOW-${crypto.randomUUID().replaceAll("-", "")}`)}>Timeout בעדכון הליבה</button>
        </div>
        <label>מטבע לחיוב
          <select value={currency} disabled={busy || !!payment} onChange={(e) => { setCurrency(e.target.value); setQuote(undefined); }}>
            <option value="ILS">שקל (ILS)</option><option value="USD">דולר (USD)</option><option value="EUR">אירו (EUR)</option>
          </select>
        </label>
        {!quote && <button className="primary" disabled={!mounted || busy || !billId.trim()} onClick={loadQuote}>{busy && <Spinner />}הצגת סכום לחיוב</button>}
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
        {checkout && <button className="text-button" disabled={!mounted || busy} onClick={() => {
          setCheckout(undefined); setQuote(undefined); setPayment(undefined); setBillId(""); setError("");
          reservationKey.current = undefined;
        }}>התחלת Checkout חדש</button>}
      </section>
      <aside className="checkout-summary">
        <section className="card summary-card">
          <h2>סיכום לתשלום</h2>
          {checkout && <div className="summary-row"><span>סכום החשבון</span><bdi>{money(checkout.billAmountMinor, checkout.billCurrency)}</bdi></div>}
          <div className="summary-total"><span>הסכום לחיוב</span><strong><bdi>{quote ? money(quote.amountMinor, quote.currency) : "—"}</bdi></strong></div>
          {restoring && <div className="payment-status" role="status"><Spinner /> {restorationDelayed ? "עדיין מנסים להתחבר לשרת כדי לשחזר את התשלום." : "משחזרים את התשלום מהשרת…"}</div>}
          {quote && !payment && !restoring && <div className="summary-actions">
            <button className="primary" disabled={!mounted || busy} onClick={pay}>{busy && <Spinner />}אישור ותשלום</button>
            <button className="text-button" disabled={!mounted || busy} onClick={loadQuote}>רענון הצעת מחיר</button>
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
      </div>
    </main>
  );
}
