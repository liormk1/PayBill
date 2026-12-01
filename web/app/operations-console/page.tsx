"use client";

import { useEffect, useRef, useState } from "react";
import { api, demoToken, labels, money, type Payment } from "../../lib/demo-api";

type Row = Payment & { blocked: boolean };
type Detail = {
  checkout: { id: string; billId: string; blockedAt?: string; blockReason?: string };
  attempts: { attemptId: string; status: string; method: string; providerReference?: string }[];
  timeline: { id: number; event: string; actor: string; reason: string; traceId?: string; at: string }[];
};

export default function OperationsConsole() {
  const [rows, setRows] = useState<Row[]>([]);
  const [summary, setSummary] = useState<Record<string, number>>();
  const [detail, setDetail] = useState<Detail>();
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("");
  const [method, setMethod] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [reason, setReason] = useState("");
  const [error, setError] = useState("");
  const [partial, setPartial] = useState(false);
  const [busy, setBusy] = useState(false);
  const [signedIn, setSignedIn] = useState(false);
  const [mounted, setMounted] = useState(false);
  useEffect(() => setMounted(true), []);
  const token = useRef<string | undefined>(undefined);

  async function run(action: (token: string) => Promise<void>) {
    setBusy(true);
    setError("");
    try {
      token.current ??= await demoToken("operator");
      await action(token.current);
    } catch (err) {
      setError(err instanceof Error ? err.message : "הפעולה נכשלה");
    } finally { setBusy(false); }
  }

  async function load(t: string) {
    const params = new URLSearchParams();
    for (const [key, value] of Object.entries({ search, status, method })) {
      if (value) params.set(key, value);
    }
    if (from) params.set("from", new Date(`${from}T00:00:00`).toISOString());
    if (to) {
      const end = new Date(`${to}T00:00:00`);
      end.setDate(end.getDate() + 1);
      params.set("to", end.toISOString());
    }
    const result = await api<{ payments: Row[]; summary?: Record<string, number> }>(`/operations-dashboard?${params}`, t);
    setRows(result.payments);
    setSummary(result.summary);
    setPartial(!result.summary);
    setSignedIn(true);
  }

  return <main className="shell">
    <h1>מסוף תפעול</h1>
    {!signedIn && <button className="primary" disabled={!mounted || busy} onClick={() => run(load)}>כניסה כמפעיל דמו</button>}
    {signedIn && <>
      <section className="metrics" aria-label="סיכום תשלומים">
        {Object.entries(labels).map(([key, label]) => <div className="card" key={key}><span>{label}</span><strong>{summary ? summary[key] ?? 0 : "—"}</strong></div>)}
      </section>
      {partial && <p className="notice">נתוני הסיכום אינם זמינים כרגע.</p>}
      <form className="card filters" onSubmit={(e) => { e.preventDefault(); void run(load); }}>
        <label>חיפוש<input dir="ltr" value={search} onChange={(e) => setSearch(e.target.value)} /></label>
        <label>סטטוס<select value={status} onChange={(e) => setStatus(e.target.value)}>
          <option value="">הכול</option>{Object.entries(labels).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
        </select></label>
        <label>אמצעי<select value={method} onChange={(e) => setMethod(e.target.value)}><option value="">הכול</option><option value="card">כרטיס</option><option value="wallet">ארנק</option></select></label>
        <label>מתאריך<input type="date" value={from} onChange={(e) => setFrom(e.target.value)} /></label>
        <label>עד תאריך<input type="date" value={to} onChange={(e) => setTo(e.target.value)} /></label>
        <button className="primary" disabled={busy}>סינון</button>
      </form>
      <div className="card table-wrap">
        {rows.length >= 100 && <p className="muted" role="status">הרשימה מציגה עד 100 תוצאות לפי הסינון.</p>}
        <table className="operations-table"><thead><tr><th scope="col">פעולה</th><th scope="col">חשבון</th><th scope="col">סטטוס</th><th scope="col">סכום</th><th scope="col">אמצעי</th></tr></thead>
          <tbody>{rows.map((r) => <tr key={r.id}>
            <td><button disabled={busy} onClick={() => run(async (t) => {
              setDetail(await api<Detail>(`/operations/checkouts/${r.checkoutId}`, t));
              setReason("");
            })}>פרטים</button></td>
            <td className="operations-bill" dir="ltr">{r.billId}</td><td>{labels[r.status]}{r.blocked ? " · חסום" : ""}</td>
            <td>{money(r.amountMinor, r.currency)}</td><td>{r.method === "card" ? "כרטיס" : "ארנק"}</td>
          </tr>)}</tbody></table>
        {!rows.length && <p>אין תשלומים שמתאימים לסינון.</p>}
      </div>
      {detail && <section className="card details">
        <h2>פרטי Checkout</h2><p dir="ltr">{detail.checkout.billId}</p>
        {detail.checkout.blockedAt ? <p className="notice">Checkout חסום · {detail.checkout.blockReason}</p> :
          <form className="filters" onSubmit={(e) => {
            e.preventDefault();
            void run(async (t) => {
              const id = detail.checkout.id;
              await api<void>(`/operations/checkouts/${id}/block`, t, { reason });
              setDetail(await api<Detail>(`/operations/checkouts/${id}`, t));
              await load(t);
            });
          }}>
            <label>סיבת חסימה<input required maxLength={240} value={reason} onChange={(e) => setReason(e.target.value)} /></label>
            <button className="danger" disabled={busy || !reason.trim()}>חסימת ניסיונות נוספים</button>
          </form>}
        <h3>ניסיונות תשלום</h3>
        <ul>{detail.attempts.map((a) => <li key={a.attemptId}>{labels[a.status]} · {a.method === "card" ? "כרטיס" : "ארנק"} · <code dir="ltr">{a.providerReference ?? a.attemptId}</code></li>)}</ul>
        <h3>Audit</h3>
        <ol>{detail.timeline.map((item) => <li key={item.id}><strong>{item.event}</strong> · {item.actor} · {item.reason}
          <div><time dateTime={item.at}>{new Date(item.at).toLocaleString("he-IL")}</time></div>
          {item.traceId && <div><code dir="ltr">{item.traceId}</code></div>}</li>)}</ol>
      </section>}
    </>}
    {error && <p className="error" role="alert">{error}</p>}
  </main>;
}
