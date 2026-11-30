import type { Metadata } from "next";
import type { ReactNode } from "react";
import Link from "next/link";
import "./styles.css";

export const metadata: Metadata = {
  title: "PayBill",
  description: "תשלום חשבונות",
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="he" dir="rtl">
      <body>
        <header>
          <div className="topbar">
            <Link className="brand" href="/">Pay<span>Bill</span></Link>
            <nav aria-label="ניווט ראשי">
              <Link href="/">תשלום חשבון</Link>
              <Link href="/operations-console">מסוף תפעול</Link>
              <Link href="/playbook">Playbook</Link>
            </nav>
          </div>
        </header>
        {children}
      </body>
    </html>
  );
}
