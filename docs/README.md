---
doc_id: SRS
version: "1.0"
status: baseline
category: index
owner: Tech Lead
---

# PayBill · אינדקס אפיון SRS 1.0

PayBill מאפשר ללקוחות מזדמנים לשלם חשבונות, עם אישור מספק התשלומים ועדכון במערכת הליבה. מסוף התפעול מציג תשלומים ומאפשר לעצור ניסיונות נוספים ל־Checkout. גרסת 1.0 מתוכננת להדגמה מקומית עם נתונים מדומים.

[גרסת HTML עם סקיצות הממשק](srs-v1.0.html) · [המשכיות התשלום בגרסת HTML](srs-v1.0.html#ux-04)

דרישת המשכיות התשלום [UX-04](frontend/experience.md#ux-04) מקושרת ל[חוזה השחזור](interfaces/api-events.md#api-01), ל[בדיקת הבעלות](security/access-and-validation.md#sec-01) ול[קריטריוני הקבלה](verification/acceptance.md#ac-ux-04).

| אזור | המסמך הקובע | שימוש במימוש |
|---|---|---|
| מוצר | [מטרה, היקף והנחות](product/scope.md) | הבחנה בין המטלה, ההדגמה ויעד הענן |
| דומיין | [Checkout, כללי כסף ומצבים](domain/payments.md) | לוגיקת ההמרה, שריון, אידמפוטנטיות, ניסיונות ואישור הליבה |
| ארכיטקטורה | [שירותים ועץ פרויקטים](architecture/services.md) | בעלות על מידע, תלויות וזרימות בין שירותים |
| תשתית | [סטאק וסביבות](architecture/technology.md) | גרסאות, נימוקים, מדדי אימוץ והכנת סביבת הרצה |
| החלטות | [ADR 0001 — אינטגרציה עם הליבה](architecture/decisions/0001-legacy-gateway.md) | התחלה דרך ה־gateway ומעבר עתידי של הקריאות |
| חוזים | [נתיבי API ואירועים](interfaces/api-events.md) | שלושת הנתיבים במטלה, Swagger, התנהגות ספק וצרכני אירועים |
| אבטחה | [זהות, הרשאות וקלט](security/access-and-validation.md) | לקוח, מפעיל, webhook, זהות שירות וסודות |
| תפעול | [חוזה תפעולי לשירותים](operations/observability.md) | Audit, לוגים, traces, בדיקות בריאות וחקירת timeout |
| קליינט | [Checkout, מסוף ו־Playbook](frontend/experience.md) | סקיצות, נגישות, [שחזור ועדכון סטטוס](frontend/experience.md#ux-04) |
| בדיקות | [מטריצת קבלה](verification/acceptance.md) | מיפוי A1–C לדרישות ולבדיקות, כולל [ולידציה וערכי קצה](verification/acceptance.md#ac-sec-03) |
| מימוש | [תוכנית ביצוע וגאנט](delivery/implementation-plan.md) | אפיקים, רכיבים, תלויות ושערי קבלה |
| מסירה | [פיילוט, הרצה והגשה](delivery/pilot-and-submission.md) | תוכנית 10 שבועות, תוצרי הגשה והדגמה |
| עבודה עם AI | [סקילים ותיעוד עבודה](delivery/ai-workflow.md) | ארבעה סקילים, תוצרים מתוכננים וראיות לחלק ג׳ |

## איך מתחזקים את האפיון

- לכל מסמך יש כותרת מטא־דאטה ב־YAML עם מזהה, גרסה, מצב, קטגוריה ותפקיד אחראי. מזהים כמו `PAY-03` ו־`API-01` נשארים יציבים ומשמשים כעוגנים ממסמכים אחרים.
- כלל עסקי מופיע במלואו במסמך האחראי עליו. מפרטי השירותים, ה־UI והבדיקות מפנים לכלל. במקרה של שינוי מעדכנים את הכלל, את החוזה אם השתנה ואת בדיקת הקבלה המתאימה.
- `baseline` מציין את האפיון למימוש. `accepted` מציין החלטה מתועדת. סטטוס במסמך מתייחס לאפיון עצמו. מצב הכיסוי בפועל יתועד במטריצת הקבלה לאחר הרצת הבדיקות.
- ניווט משתמש בקישורים יחסיים כדי לעבוד גם לאחר העתקת תיקיית הפרויקט. החלטות ארכיטקטורה נשמרות כ־ADR וריכוז ההנחיות לעבודה נמצא ב־[AGENTS.md](../AGENTS.md).

[קישורים יחסיים ב־GitHub](https://docs.github.com/en/get-started/writing-on-github/getting-started-with-writing-and-formatting-on-github/basic-writing-and-formatting-syntax) · [MADR](https://adr.github.io/madr/) · [AGENTS.md](https://agents.md/)
