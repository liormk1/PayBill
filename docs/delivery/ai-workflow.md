---
doc_id: AI
version: "1.0"
status: baseline
category: delivery
owner: Tech Lead
---

# סקילי AI ותיעוד השימוש

[אינדקס](../README.md) · [בדיקות](../verification/acceptance.md) · [הגשה](pilot-and-submission.md#delivery-01)

ארבעת הסקילים זמינים ממאגרים ציבוריים ללא רכישת הסקיל. אלה שימושים מתוכננים. חלק ג׳ יתעד אילו מהם שימשו בפועל ואת תוצאת העבודה.

| סקיל | משימה ותוצר לבדיקה |
|---|---|
| `next-dev-loop` של Next.js | בדיקה באפליקציה שרצה. משווים בין מצב הדפדפן למידע משרת הפיתוח ומוודאים תצוגות טעינה, שגיאה וסטטוס Checkout. [סקיל Next.js](https://www.skills.sh/vercel/next.js/next-dev-loop) |
| `vercel-react-best-practices` של Vercel | סקירה של רכיבים משותפים, גבולות Server/Client וקריאות בלתי תלויות. נבחר שינוי אחד שניתן להסביר ולאמת. [סקיל React](https://github.com/vercel-labs/agent-skills/blob/main/skills/react-best-practices/SKILL.md) |
| `security-threat-model` של OpenAI | סקירה ממוקדת של הרשאות, חתימת callback, שריון וחסימה. כל ממצא מתורגם לבקרת שרת ולבדיקה עם נתוני דמו. [סקיל Codex](https://github.com/openai/skills/blob/main/skills/.curated/security-threat-model/SKILL.md) |
| `playwright-cli` של Microsoft | חקירת זרימה בדפדפן והבנת כשל או מצב מעבר. תרחיש שחוזרים עליו נשמר כבדיקת Playwright ב־TypeScript. [סקיל Playwright](https://playwright.dev/agent-cli/skills) |

## חלק ג׳

שומרים את הפרומפטים והתשובות המלאים כפי שהתרחשו, עם הסרת פרטים פרטיים, ב־`ai-sessions/` או בקובץ קישורים. ההערות מציינות שימושים בפועל, החלטה אחת שבה הצעה נבדקה ותוקנה או נדחתה, ושלושה כללי צוות.

1. נותנים לכלי דרישה מפורשת, גבולות פעולה ונתונים סינתטיים.
2. בודקים הצעה מול הקוד, התיעוד המתאים והתרחיש שניתן להריץ. בעל השינוי צריך לדעת להסביר אותו.
3. משאירים תיעוד של שימוש ותיקונים. לפני שמפעילים סקיל חיצוני סוקרים את המקור ואת הפעולות שהוא מבקש.
