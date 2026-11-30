---
doc_id: API
version: "1.0"
status: baseline
category: contracts
owner: Backend
---

# חוזי API ואירועים

[אינדקס](../README.md) · [כללי תשלום](../domain/payments.md) · [אבטחה](../security/access-and-validation.md) · [בדיקות](../verification/acceptance.md)

### API-01

**ה־API שהמטלה דורשת.**

| נתיב דרך ה־Gateway | חוזה |
|---|---|
| `POST /payments` | מתחיל תשלום עם `Idempotency-Key`. השרת מאמת את החוב והסכום, משריין ושומר ניסיון לפני פנייה לספק. מסלול הקליינט משתמש גם ב־Checkout ובהצעת מחיר מאושרת. תהיה דוגמת הרצה עצמאית ל־API. |
| `GET /payments/{id}` | מחזיר סטטוס ותוצאה למשתמש שהתחיל את התשלום. מסוף התפעול קורא דרך ממשק והרשאה ייעודיים. |
| `GET /payments/current` | מאתר את התשלום האחרון בבעלות המשתמש המאומת ומחזיר את הסטטוס ואת נתוני ה־Checkout לשחזור לפי [UX-04](../frontend/experience.md#ux-04). מחזיר `204` כשאין תשלום ו־`401` ללא התחברות תקפה. זו קריאה בלבד. |
| `POST /webhooks/payment-provider` | עובר לשירות קליטה נפרד עם החוזה של [API-02](#api-02). |

פתיחת תשלום מקבלת `billId`, ‏`amountMinor`, ‏`currency` ו־`instrumentId`. תשובת `202` כוללת מזהי תשלום, ניסיון ו־Checkout ומצב `WaitingForProvider`. בקשה זהה עם אותו מפתח מחזירה `200` ואת התשלום הקיים. ה־API מחזיר `404` לקריאת תשלום שאינו בבעלות המבקש.

ממשקי ההרחבה מיועדים לפתיחת Checkout, הפקת הצעת מחיר, חיפוש וסיכום תשלומים ופקודת חסימה. Swagger מתעד את החוזים והקודים. שגיאות מוחזרות בפורמט ProblemDetails עם מזהה מעקב. תוכן שונה עם אותו מפתח אידמפוטנטיות מחזיר `409`.

### API-02

**קבלת callback.** השירות מאמת HMAC-SHA256 על הגוף המקורי לפי [SEC-02](../security/access-and-validation.md#sec-02), משייך לניסיון לפי ההפניה הפנימית ומזהי הספק, ומשווה סכום ומטבע אם נכללו. לחוזה הספק המדומה יש מזהה אירוע והגדרה ברורה של תוצאה סופית. החזרה לספק מתבצעת אחרי שמירה עמידה. עיבוד כפוף לזהות האירוע, לסדר ולמצב הקודם. יש לכסות אירוע כפול, מקביל, מאוחר או כזה שהגיע לפני תגובת השליחה. שתי קבלות מאומתות לא יפתחו שתי פעולות mark-paid.

בדמו כותרת החתימה היא `X-PayBill-Signature` בקידוד hex. גוף הבקשה כולל `eventId`, ‏`attemptId`, ‏`providerReference`, ‏`amountMinor`, ‏`currency` ו־`outcome`. שתי התוצאות `charged` ו־`declined` סופיות בחוזה הספק המדומה. האירוע הסופי הראשון לניסיון מכריע, ואירועים מאוחרים לא הופכים מצב סופי. ניסיון שהחיוב שלו אושר ולא התקבל אישור כתיבה מהליבה נשאר בהמתנה לתפעול.

### API-03

**אירועים עסקיים.** הדמו מפיק `PaymentStarted`, ‏`ChargeConfirmed`, ‏`CoreUpdateUnconfirmed` ו־`PaymentCompleted`. השלמה נוצרת אחרי אישור הליבה. מצב ורשומת Audit נשמרים יחד. בארכיטקטורת היעד אירועים לפרסום נכתבים ל־Transactional Outbox בטרנזקציה של מעבר המצב, מתפרסמים ל־broker ונצרכים באופן אידמפוטנטי. [חוזה תפעולי](../operations/observability.md)

### API-04

**Swagger ו־OpenAPI.** ב־Development כל API חושף מקומית `/swagger` ו־`/openapi/v1.json`. זה כולל Payments, Webhooks, Operations ונתיבי איסוף שמוגדרים ב־Gateway עצמו. ה־README יכלול כתובות והדגמה עם טוקן דמו או בקשת webhook חתומה. קריאות מתוך Swagger כפופות לאימות ולמדיניות הרגילים. נתיבי התיעוד בזמן ריצה זמינים ב־Development בלבד. [כלי המפרט והמיפוי](../architecture/technology.md)
