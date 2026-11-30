---
doc_id: QA
version: "1.0"
status: baseline
category: verification
owner: QA
---

# מטריצת קבלה ובדיקות

[אינדקס](../README.md) · [תרחישי דמו והגשה](../delivery/pilot-and-submission.md) · [סטאק לבדיקות](../architecture/technology.md)

הטבלה מגדירה כיסוי נדרש למימוש. הבדיקות והראיות יורצו ויתועדו במהלך הפיתוח.

| סעיף במטלה | דרישות | בדיקה ועדות |
|---|---|---|
| A1 · API | [API-01](../interfaces/api-events.md#api-01), [PAY-02](../domain/payments.md#pay-02) | Integration מפעיל את כל שלושת הנתיבים דרך ה־Gateway. בקשה זהה חוזרת עם אותו תשלום. אותו מפתח עם פרטים שונים מקבל 409. בשני מפתחות מקבילים לאותו חוב הספק המדומה מקבל בקשת חיוב אחת. |
| A2 · מכונת מצבים | [PAY-05](../domain/payments.md#pay-05) | Unit מכסה מעברים מותרים ודחייה של השלמה לפני חיוב. Integration מכסה תוצאת ספק לא ודאית, שריון לאחר אתחול ו־Audit אטומי. |
| A3 · מערכת ליבה | [ADR-0001](../architecture/decisions/0001-legacy-gateway.md), [PAY-05](../domain/payments.md#pay-05) | Integration מכסה כשל קריאה זמני, כשל מתמשך וכתיבה שמצליחה לפני timeout. התשלום נשאר בהמתנה ואי אפשר לחייב שוב. |
| A4 · Webhook | [API-02](../interfaces/api-events.md#api-02), [SEC-02](../security/access-and-validation.md#sec-02) | Integration דוחה חתימה שגויה, מעבד כפילות או שינוי סדר בלי לשנות תוצאה, ובודק שני אירועים במקביל מול קריאת mark-paid אחת. |
| A5 · ארבעת תרחישי החובה | השורות A1–A4 | מזהים בבירור את בדיקות מכונת המצבים, האידמפוטנטיות, webhook כפול או מחוץ לסדר ו־timeout אחרי כתיבה מוצלחת. |
| A6 · README | [הרצה והגשה](../delivery/pilot-and-submission.md#delivery-01), [API-04](../interfaces/api-events.md#api-04) | הוראות הרצה, דוגמאות API, נתוני דמו, מצבים והנחות. בדיקת אינטגרציה מוודאת זמינות Swagger בפיתוח והגבלת נתיבי התיעוד ב־Production. |
| B1 · ארכיטקטורה | [תרשים](../architecture/services.md#arch-01), [ADR-0001](../architecture/decisions/0001-legacy-gateway.md) | שלושת הערוצים, גבולות שירותים, המלצה ועלות כעת ובהמשך. |
| B2 · מסירה | [פיילוט](../delivery/pilot-and-submission.md#delivery-02) | תוכנית 10 שבועות, חמישה צוותים תלויים, שלושה סיכונים וחלוקת מימוש והאצלה. |
| C · שימוש ב־AI | [סקילים ותיעוד](../delivery/ai-workflow.md) | תמלילים אמיתיים, שימושים, דוגמה להצעה שתוקנה ושלושה כללי צוות. |

| הרחבה | בדיקת קבלה |
|---|---|
| [PAY-03](../domain/payments.md#pay-03), [PAY-04](../domain/payments.md#pay-04) | Unit להמרה, מרווח ועיגול. Integration למיצוי שלוש דחיות, דחיית ניסיון רביעי לפני ספק, מעבר לאמצעי אחר, שימור מחיר מאושר והחלפת הצעה שפגה. |
| [PAY-06](../domain/payments.md#pay-06), [SEC-01](../security/access-and-validation.md#sec-01) | שני סדרי חסימה מול שריון, אפס פניות לספק כשהחסימה קדמה לניסיון, בדיקת בעלות ותפקיד מפעיל ו־Audit לחסימה. |
| [SEC-03](../security/access-and-validation.md#sec-03) | קלט לא חוקי ושדות מיון חריגים נדחים. קריאה ישירה ל־API אוכפת את אותן בדיקות. תשלום עם קלט פסול יוצר אפס חיובים. |
| [OBS-01](../operations/observability.md#obs-01), [OBS-03](../operations/observability.md#obs-03) | קריאה פנימית מקשרת TraceId עם זמני ביצוע ומזהי שירות ושלב. webhook מאוחר ו־timeout בליבה מתחברים למזהה ניסיון על פני traces נפרדים. |
| [UX-01](../frontend/experience.md#ux-01), [UX-02](../frontend/experience.md#ux-02) | Playwright דרך ה־Gateway מכסה Checkout, לחיצה חוזרת, עדכון אחרי callback חתום וחסימה ממסוף מורשה. |
| [הרצה מקומית](../delivery/implementation-plan.md) | בדיקת עשן מוודאת עלייה ב־Compose של כל הרכיבים, עלייה של שירות אחד עם התלויות שלו, והרצה ישירה של שירות על המחשב עם הגדרות מקומיות. |

## תוצאות גרסת הדמו

- בניית ‎.NET ו־Next.js עברה. כל ששת רכיבי Compose פעלו.
- שלוש בדיקות xUnit עברו עבור מעברי מצב, דחייה סופית והמרה עם מרווח ועיגול.
- שני סקריפטי האינטגרציה מול Gateway ו־PostgreSQL עברו. אומתו פנייה אחת לספק תחת תחרות, חתימה, כפילות וסדר, שמירת כתיבה יחידה לליבה למרות timeout, קורלציה בין הלוג ל־Audit, והרשאת קריאה בלבד לחשבון התפעול.
- בדיקות Playwright מכסות גם פתיחה בלשונית חדשה, סגירה ופתיחה מחדש, Loader בזמן שחזור, עדכון אוטומטי בעקבות webhook והפרדת גישה בין מבקר מנותק, בעל התשלום ולקוח דמו אחר. נבדקת גם העלמת פרטי התשלום בלשונית אחרת לאחר התנתקות.
