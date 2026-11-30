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

**עדכון סטטוס.** אירועי הספק מעדכנים את השרת. ה־Checkout שולף אוטומטית את הסטטוס מ־`GET /payments/{id}` רק במצבי המתנה. הוא משהה בקשות בלשונית נסתרת, מנסה שוב בהדרגה בהפרעת חיבור ומפסיק במצב סופי. במהלך שליחה, המתנה או שחזור מוצג מחוון טעינה. בכניסה לדף, גם בלשונית חדשה, `GET /payments/current` מחזיר את התשלום האחרון של הלקוח שהזדהה. חיבור הדמו נשמר בעוגיית HttpOnly לשעה ומשותף ללשוניות באותו דפדפן. סימולטור הספק מופיע באזור נפרד מפעולות התשלום.

```text
PayBill                         Checkout
Bill: BILL-024                  Charge currency: USD
Bill amount: ILS 120.00         Confirmed total: USD 33.60
[ Demo card •••• 4242 ]         [ Demo wallet ]
[ Confirm and pay USD 33.60 ]
Status after submit: charged, waiting for core confirmation
```

### UX-02

**מסוף תפעול.** רשימה עם טווח זמן, חיפוש לפי מזהה, סטטוס ושיטת תשלום. המפעיל רואה ספירות לפי הסינון, סכום ומטבע בכל שורה, מספר ניסיונות והשיטה שבה התשלום הושלם. בפרטים מוצג ציר זמן של ניסיונות הספק וקריאות ליבה, עם קוד כשל ומזהי מעקב. חסימה דורשת הרשאת מפעיל וסיבה. הפעולה מוגדרת ב־[PAY-06](../domain/payments.md#pay-06).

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

**Playbook.** מגדיר כותרת, כפתור ראשי, פעולת חסימה, שדה תשלום, בחירת שיטה, הודעת שגיאה, תג מצב, טבלה ומסננים. לכל שדה תווית והודעת שגיאה קרובה. הרכיבים מתאימים למסכים צרים, תומכים במקלדת ומציגים פוקוס גלוי. טקסט תגי מצב מובן גם בלי צבע. מצב מופיע מה־API, ותגובות המתייחסות לתשלום אישי אינן נשמרות במטמון משותף.
