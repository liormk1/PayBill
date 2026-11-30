import { labels } from "../../lib/demo-api";

export default function Playbook() {
  return <main className="shell checkout">
    <h1>Playbook</h1>
    <section className="card form">
      <h2>רכיבי הממשק</h2>
      <label>שדה מזהה חשבון<input readOnly dir="ltr" value="BILL-100" /></label>
      <button className="primary" disabled>פעולה ראשית</button>
      <button className="danger" disabled>פעולת חסימה</button>
      {Object.values(labels).map(label => <p key={label} className="notice">{label}</p>)}
      <p className="error">דוגמת הודעת שגיאה</p>
    </section>
  </main>;
}
