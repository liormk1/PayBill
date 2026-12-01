---
doc_id: QA
version: "1.0"
status: baseline
category: verification
owner: QA
---

# מטריצת קבלה ובדיקות

[אינדקס](../README.md) · [תרחישי דמו והגשה](../delivery/pilot-and-submission.md) · [סטאק לבדיקות](../architecture/technology.md)

המיפוי שלהלן מקשר כל סעיף במטלה המקורית לבדיקה שאפשר להריץ או לתוצר שאפשר לסקור. ההרחבות של הדמו מופיעות בהמשך.

| סעיף במטלה | דרישות | בדיקה ועדות |
|---|---|---|
| A1 · API | [API-01](../interfaces/api-events.md#api-01), [PAY-02](../domain/payments.md#pay-02) | [smoke-payments](../../scripts/smoke-payments.ps1) בודק `POST /payments`, שימוש חוזר במפתח, מפתחות מתחרים לאותו חוב וקריאת `GET /payments/{id}` לפי בעלות. [smoke-reservation-race](../../scripts/smoke-reservation-race.ps1) עוצר שתי בקשות לאותו חוב לפני הכתיבה. עם מפתח זהה מתקבלים `202` ו־`200`. עם `-DifferentKeys` מתקבלים `202` ו־`409` מחוסר זמינות החוב לשריון נוסף. בשני המקרים נשמר שריון אחד ונרשמת פנייה אחת לספק המדומה. [smoke-webhooks](../../scripts/smoke-webhooks.ps1) שולח לנתיב ה־callback המקורי. |
| A2 · מכונת מצבים | [PAY-05](../domain/payments.md#pay-05) | [PaymentTests](../../tests/PayBill.Domain.Tests/PaymentTests.cs) כולל `CompletionRequiresBothChargeAndCoreAcknowledgement` ו־`LaterProviderOutcomesDoNotChangeAnAttempt`. בדיקת ה־Webhook מאמתת `ChargedAwaitingCore` אחרי כתיבה שלא אושרה, ו־`-VerifyRestart` מאמת שמצב ממתין ושריון נשמרים אחרי אתחול. |
| A3 · מערכת ליבה | [ADR-0001](../architecture/decisions/0001-legacy-gateway.md), [PAY-05](../domain/payments.md#pay-05) | [חוזי המתאמים](../../src/PayBill.Application/PaymentPorts.cs) מפרידים קריאה וכתיבה. `smoke-payments` מאמת התאוששות מ־timeout בקריאה ו־503 בכשל מתמשך. `smoke-webhooks -VerifyStorage` מאמת timeout לאחר commit, רשומה אחת ב־PostgreSQL וקריאת כתיבה אחת בלוג, גם אחרי callback חוזר. ניסיון נוסף על אותו חוב מקבל 409. |
| A4 · Webhook | [API-02](../interfaces/api-events.md#api-02), [SEC-02](../security/access-and-validation.md#sec-02) | [smoke-webhooks](../../scripts/smoke-webhooks.ps1) בודק חתימה שגויה, callbacks כפולים ומקבילים, מזהה אירוע ששויך לניסיון אחר, ואירועים מנוגדים בשני הסדרים. PostgreSQL מאמת אפס כתיבות לפני חיוב מאומת או אחרי דחייה, וכתיבה אחת אחרי חיוב. [smoke-validation](../../scripts/smoke-validation.ps1) בודק גם גוף שגוי ופרטי ספק לא תואמים. |
| A5 · ארבעת תרחישי החובה | השורות A1–A4 | מכונת מצבים ב־`PaymentTests`, אידמפוטנטיות ב־`smoke-payments` וב־`smoke-reservation-race`, כפילות וסדר ב־`smoke-webhooks`, ו־timeout אחרי כתיבה מוצלחת ב־`smoke-webhooks -VerifyStorage`. |
| A6 · README | [README](../../README.md), [הרצה והגשה](../delivery/pilot-and-submission.md#delivery-01) | סקירת הוראות הרצה, פקודות בדיקה, טבלת מצבים, הנחות ומגבלות הדמו. פקודות הבדיקה אומתו מול Compose וכתובות Swagger נבדקו ב־Development. |
| B1 · ארכיטקטורה | [חלק ב׳, B1](../delivery/part-b.md#b1--architecture-decision) | סקירת התרשים של Mobile, Web ו־Branch וההמלצה להתחיל מול ה־Gateway. סעיף B1 מפרט אומדן להקמה, להעברת הקריאות בהמשך ולמחיר ההמתנה. |
| B2 · מסירה | [חלק ב׳, B2](../delivery/part-b.md#b2--ten-week-pilot) | סקירת חבילות העבודה ל־10 שבועות, תלויות ומועדים לחמשת הצוותים, שלושה סיכונים ופעולות מענה, וחלוקת עבודה לראש הצוות, שלושת המפתחים ו־QA. |
| C · שימוש ב־AI | [הערות חלק ג׳](../delivery/part-c.md), [יצוא שיחה](../../ai-sessions/README.md) | סקירת התמליל מול היסטוריית Codex, תיאור השימוש ב־AI, דוגמה להפיכת בדיקת התחרות לדטרמיניסטית ושלושת כללי הצוות. |

| הרחבה | בדיקת קבלה |
|---|---|
| [PAY-03](../domain/payments.md#pay-03), [PAY-04](../domain/payments.md#pay-04) | Unit להמרה, מרווח ועיגול. Integration למיצוי שלוש דחיות, דחיית ניסיון רביעי לפני ספק, מעבר לאמצעי אחר, שימור מחיר מאושר והחלפת הצעה שפגה. |
| [PAY-06](../domain/payments.md#pay-06), [SEC-01](../security/access-and-validation.md#sec-01) | שני סדרי חסימה מול שריון, אפס פניות לספק כשהחסימה קדמה לניסיון, בדיקת בעלות ותפקיד מפעיל ו־Audit לחסימה. |
| [SEC-03](../security/access-and-validation.md#sec-03) | [ולידציה וערכי קצה](#ac-sec-03) בקליינט, ב־API וב־PostgreSQL. |
| [OBS-01](../operations/observability.md#obs-01), [OBS-03](../operations/observability.md#obs-03) | קריאה פנימית מקשרת TraceId עם זמני ביצוע ומזהי שירות ושלב. webhook מאוחר ו־timeout בליבה מתחברים למזהה ניסיון על פני traces נפרדים. |
| [UX-01](../frontend/experience.md#ux-01), [UX-02](../frontend/experience.md#ux-02) | Playwright דרך ה־Gateway מכסה Checkout, לחיצה חוזרת, עדכון אחרי callback חתום וחסימה ממסוף מורשה. |
| [UX-04](../frontend/experience.md#ux-04) | [שחזור ועדכון סטטוס תחת התחברות תקפה](#ac-ux-04), כולל מעבר בין לשוניות והפרדה בין לקוחות. |
| [הרצה מקומית](../delivery/implementation-plan.md) | בדיקת עשן מוודאת עלייה ב־Compose של כל הרכיבים, עלייה של שירות אחד עם התלויות שלו, והרצה ישירה של שירות על המחשב עם הגדרות מקומיות. |

### AC-UX-04

- משתמש מחובר פותח לשונית חדשה, סוגר את הלשוניות ופותח את הדף שוב. מוצג אותו מזהה תשלום, ומופיע מחוון טעינה עד לקבלת התשובה מהשרת.
- webhook שמתקבל מחוץ למסך משנה את הסטטוס שמופיע בקליינט באופן אוטומטי. במצב סופי ההמתנה מסתיימת.
- מבקר מנותק מקבל מסך התחברות ו־`401` בנתיב השחזור. לקוח אחר רואה רק את התשלום האחרון שבבעלותו, וקריאה ישירה לתשלום של הלקוח הראשון מחזירה `404`.
- התנתקות בלשונית אחת מעלימה את פרטי התשלום גם בלשונית השנייה.

### AC-SEC-03

- בדיקות יחידה מכסות סכום ושער אפסיים או שליליים, מרווח שלילי, חריגה מטווח האחסון וכללי עיגול, וכן אירועי ספק חוזרים לאחר הכרעת ניסיון.
- בדיקות אינטגרציה אוכפות שדות חובה, ערכי קצה, JSON שגוי, מפתח אידמפוטנטיות יחיד, תפוגת הצעת מחיר ובעלות על Checkout והצעת מחיר. PostgreSQL מאמת אפס רשומות תשלום לפני השליחה התקינה ורשומה יחידה אחריה.
- בדיקות תפעול ו־Webhook מכסות ערכי סטטוס, מיון, תאריכים, סיבת חסימה, הרשאות, מגבלת גוף ופרטים חתומים שאינם תואמים לניסיון. מצב התשלום נשמר אחרי אירועים דחויים.
- דפדפן אמיתי מאמת הודעת שדה, התאוששות מחשבון סגור או כשל זמני בליבה, שליחה יחידה בלחיצה חוזרת ודחיית סכום ששונה בבקשה.

## תוצאות גרסת הדמו

- בניית ‎.NET ו־Next.js עברה. כל ששת רכיבי Compose פעלו.
- 21 מקרי xUnit מכסים מעברי מצב, אירועים חוזרים, שגיאות קלט וכללי המרה ועיגול.
- ארבעה סקריפטי אינטגרציה עברו מול Gateway ו־PostgreSQL. סקריפט הוולידציה כולל 62 בדיקות HTTP עם שמות מפורשים, ובנוסף בדיקות מסד וסטטוס. בדיקת התחרות הדטרמיניסטית מאמתת שתי המתנות ב־PostgreSQL לפני שחרור המחסום. סקריפטי התשלום וה־Webhook בודקים גם אירועים כפולים ומחוץ לסדר, כתיבה אחת לליבה למרות timeout וקורלציה בין הלוג ל־Audit.
- בדיקות המטלה אומתו גם עם `smoke-payments -VerifyProviderLog -VerifyRestart` ו־`smoke-webhooks -VerifyStorage`. חבילת ההגשה שומרת היסטוריית Git ואת מסמכי A6, B ו־C.
- 13 תרחישי Playwright עברו בדסקטופ ובמובייל, 26 הרצות בסך הכול. הם כוללים שחזור בלשוניות, עדכון אוטומטי בעקבות webhook, הפרדת גישה, חסימה, ולידציה בקליינט, התאוששות משגיאת שרת וחיווי מגבלת התוצאות עם בדיקת הגישה האופקית לכפתור הפרטים.
