---
doc_id: UX
version: "1.0"
status: baseline
category: frontend
owner: Frontend
---

# Checkout, מסוף תפעול ו־Playbook

[אינדקס](../README.md) · [מצבי תשלום](../domain/payments.md#pay-05) · [API](../interfaces/api-events.md#api-01) · [קבלה](../verification/acceptance.md)

### UX-01

**Checkout.** מוצג מזהה החוב, מטבע וסכום החוב, מטבע חיוב והסכום הסופי. המשתמש בוחר כרטיס דמו או ארנק דמו. רכיב הכרטיס מציג מזהה תצוגה מוסתר, ורכיב הארנק מציג אישור משלו. בדמו משתמשים באמצעים מוכנים לבחירה. ספק אמיתי עשוי לספק רכיב מוטמע. אחרי שליחה הכפתור ושינוי הקלט מושבתים עד שמותר לבצע פעולה נוספת. לאחר דחייה מוצגת הבחירה בין ניסיון נוסף לבין החלפת אמצעי לפי [PAY-03](../domain/payments.md#pay-03).

סימולטור הספק מופיע באזור נפרד מפעולות התשלום. הצגת התוצאה ושחזור העסקה כפופים ל־[UX-04](#ux-04).

```text
PayBill                         Checkout
Bill: BILL-024                  Charge currency: USD
Bill amount: ILS 120.00         Confirmed total: USD 33.60
[ Demo card •••• 4242 ]         [ Demo wallet ]
[ Confirm and pay USD 33.60 ]
Status after submit: charged, waiting for core confirmation
```

### UX-02

**מסוף תפעול.** חיפוש לפי מזהה וסינון לפי טווח זמן, סטטוס ואמצעי תשלום. הסיכום סופר את כלל התשלומים שתואמים לסינון. הרשימה מציגה עד 100 תוצאות, עם חיווי כשהיא מגיעה למגבלה. כל שורה מציגה סכום, מטבע ואמצעי תשלום. כפתור הפרטים מופיע בתחילת השורה ומציג את ניסיונות התשלום ואת ציר ה־Audit עם מזהי מעקב. חסימה דורשת הרשאת מפעיל וסיבה. הפעולה מוגדרת ב־[PAY-06](../domain/payments.md#pay-06).

```text
Operations                                PayBill
[24 completed] [3 declined] [2 waiting for core]
[Search by ID] [Date range] [Status] [Method]
CHK-024       Card     USD 33.60     Waiting for core
CHK-025       Wallet   EUR 28.00     Completed
CHK-026       Card     ILS 95.00     Declined

CHK-026 timeline
10:12 ATT-026-1 declined | 10:14 ATT-026-2 declined
Provider transaction: DEMO-026-B
[ Block further attempts ]  Reason: [____________]
```

### UX-03

**Playbook.** דף דוגמאות בסיסי המציג שדה מזהה חשבון, כפתור ראשי, כפתור חסימה, תוויות מצב ודוגמת שגיאה. בחירת אמצעי התשלום מופיעה במסך Checkout. הטבלה והמסננים מופיעים במסוף התפעול.

### UX-04

**המשכיות התשלום ועדכון סטטוס.** בפתיחת עמוד התשלום, בטעינה מחדש או בחזרה לאחר סגירת לשונית, הקליינט יקבל מהשרת ויציג ללקוח המחובר את התשלום האחרון שבבעלותו. פתיחה בלשונית חדשה משתמשת באותה התחברות תקפה. השחזור הוא קריאה בלבד ומשמר את מזהי התשלום וה־Checkout. למבקר מנותק יוצג מסך התחברות. בהתנתקות פרטי התשלום ייעלמו גם מלשוניות אחרות.

אירועי הספק מעדכנים את השרת. ה־Checkout שולף אוטומטית סטטוס מ־`GET /payments/{id}` בזמן המתנה לספק או לאישור הליבה, משהה בקשות בלשונית מוסתרת ומפסיק במצב סופי. בהפרעת חיבור הקריאות מתחדשות בהדרגה. מחוון טעינה מופיע בשליחת בקשה, בהמתנה לתוצאה ובזמן שחזור. חיבור הדמו נשמר בעוגיית HttpOnly לשעה.

[חוזה השחזור](../interfaces/api-events.md#api-01) · [אבטחת ההתחברות](../security/access-and-validation.md#sec-01) · [תרחישי קבלה](../verification/acceptance.md#ac-ux-04)
