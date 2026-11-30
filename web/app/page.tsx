"use client";

import { useEffect, useRef, useState } from "react";
import { api, demoToken, labels, money, type Checkout, type Payment, type Quote } from "../lib/demo-api";

export default function Home() {
  const [billId, setBillId] = useState("");
  const [currency, setCurrency] = useState("ILS");
  const [instrument, setInstrument] = useState("card-demo-4242");
  const [checkout, setCheckout] = useState<Checkout>();
  const [quote, setQuote] = useState<Quote>();
  const [payment, setPayment] = useState<Payment>();
  const [busy, setBusy] = useState(false);
  const [mounted, setMounted] = useState(false);
  useEffect(() => setMounted(true), []);
  const [error, setError] = useState("");
  const token = useRef<string | undefined>(undefined);
  const reservationKey = useRef<{ request: string; id: string } | undefined>(undefined);
  const locked = useRef(false);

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
      setPayment(await api<Payment>(`/payments/${payment.id}`, t));
    });
  }

  return (
    <main className="shell checkout">
      <h1>תשלום חשבון</h1>
      <div className="card form">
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
        {checkout && <p className="muted">סכום החשבון: {money(checkout.billAmountMinor, checkout.billCurrency)}</p>}
        {!quote && <button className="primary" disabled={busy || !billId.trim()} onClick={loadQuote}>הצגת סכום לחיוב</button>}
        {quote && <>
          <div className="total"><span>הסכום לחיוב</span><strong>{money(quote.amountMinor, quote.currency)}</strong></div>
          <label>אמצעי תשלום
            <select value={instrument} disabled={busy || !!payment} onChange={(e) => setInstrument(e.target.value)}>
              <option value="card-demo-4242">כרטיס דמו •••• 4242</option>
              <option value="wallet-demo-01">ארנק דמו</option>
            </select>
          </label>
          {!payment && <button className="primary" disabled={busy} onClick={pay}>אישור ותשלום</button>}
          {!payment && <button disabled={busy} onClick={loadQuote}>רענון הצעת מחיר</button>}
        </>}
        {payment && <section className="notice" aria-live="polite">
          <strong>{labels[payment.status]}</strong>
          <small dir="ltr">{payment.id}</small>
          {payment.status === "WaitingForProvider" && <div className="chips">
            <button disabled={busy} onClick={() => provider("charged")}>דמה חיוב מוצלח</button>
            <button disabled={busy} onClick={() => provider("declined")}>דמה דחייה</button>
          </div>}
          {payment.status === "Declined" && <button disabled={busy} onClick={() => {
            reservationKey.current = undefined;
            setPayment(undefined);
            setError("");
          }}>ניסיון נוסף</button>}
          <button disabled={busy} onClick={() => run(async (t) => setPayment(await api<Payment>(`/payments/${payment.id}`, t)))}>רענון סטטוס</button>
        </section>}
        {error && <p className="error" role="alert">{error}</p>}
        {checkout && <button className="text-button" disabled={busy} onClick={() => {
          setCheckout(undefined); setQuote(undefined); setPayment(undefined); setBillId(""); setError("");
          reservationKey.current = undefined;
        }}>התחלת Checkout חדש</button>}
      </div>
    </main>
  );
}
