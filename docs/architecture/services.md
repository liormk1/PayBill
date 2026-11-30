---
doc_id: ARCH
version: "1.0"
status: baseline
category: architecture
owner: Tech Lead
---

# שירותים ועץ פרויקטים

[אינדקס](../README.md) · [טכנולוגיות](technology.md) · [חוזי API](../interfaces/api-events.md) · [תפעול](../operations/observability.md)

### ARCH-01

**תרשים היעד.** כל שירות בעל אחריות, חוזים, זהות ותהליך שניתן לפרוס בנפרד. הנתיבים הציבוריים של הספק עוברים בנתיב ייעודי עם מדיניות גישה משלו. קריאות פנימיות ואירועים משתמשים בזהות שירות.

בפיתוח מקומי כל השירותים, הקליינט והמסד עולים ב־Docker Compose. לכל שירות הגדרות, יציאת loopback ונתיבי בריאות משלו. ניתן להעלות שירות יחיד ואת התלויות שהוא צריך, או להריץ אותו ישירות על המחשב עם כתובות מקומיות לצורך דיבוג.

```mermaid
flowchart TB
    Mobile[Mobile] --> Gateway[API Gateway · YARP]
    Web[Web · Next.js checkout] --> Gateway
    Branch[Branch teller] --> Gateway
    Console[Operations console · Next.js] --> Gateway
    Provider[Payment provider] -->|Signed callback| Gateway
    Gateway --> Payments[Payments Service]
    Gateway --> Hooks[Webhook Service]
    Gateway --> Ops[Operations Service]
    Hooks -->|Verified provider event| Payments
    Ops -->|Block checkout command| Payments
    Ops -->|Read only| Store[(PostgreSQL)]
    Payments -->|Writes and audit| Store
    Payments --> Provider
    Payments -->|Reads now and writes| Legacy[Legacy gateway]
    Payments -.->|Reads in 6–9 months| ReadStore[Read-optimized store]
    Store -.->|Transactional Outbox| Broker[Broker and workers]
```

| רכיב | אחריות | כללים ומימוש |
|---|---|---|
| Gateway | כתובת אחת ללקוחות ולספק, ניתוב, מדיניות גישה לפי נתיב ואיסוף נתונים למסך. | [API-01](../interfaces/api-events.md#api-01), [SEC-03](../security/access-and-validation.md#sec-03) |
| Payments | Checkout, הצעות מחיר, שריון, חיוב, מכונת מצבים, כתיבה ל־PostgreSQL ו־Audit. | [PAY-01 עד PAY-06](../domain/payments.md), [API-03](../interfaces/api-events.md#api-03) |
| Webhooks | שירות נפרד לקליטה ואימות חתימה, העברת אירוע מאומת ואישור קבלה רק אחרי שמירה עמידה. | [API-02](../interfaces/api-events.md#api-02), [SEC-02](../security/access-and-validation.md#sec-02) |
| Operations | חיפוש, רשימות, אגרגציות וציר זמן בהרשאת קריאה למסד. פעולת חסימה מועברת ל־Payments. | [PAY-06](../domain/payments.md#pay-06), [UX-02](../frontend/experience.md#ux-02) |
| Web | אפליקציית Next.js עם Checkout, מסוף ו־Playbook. שחזור תשלום ועדכון סטטוס באמצעות קריאות ל־Payments דרך ה־Gateway. | [חוויית משתמש](../frontend/experience.md), [UX-04](../frontend/experience.md#ux-04), [SEC-01](../security/access-and-validation.md#sec-01) |

### ARCH-02

**סקייל ואיסוף נתונים.** ה־Gateway מבצע קריאות בלתי תלויות במקביל ומגדיר timeout לכל קריאה. נתון תצוגה משני יכול לחזור כחסר עם חיווי. אישור סכום וחיוב דורש את הנתונים המחייבים במלואם. בענן אפשר להגדיל בנפרד את ה־API, קליטת webhooks וה־workers, ולהגביל מקביליות מול הליבה. Outbox ו־broker שייכים ליעד הענן. [Gateway Aggregation](https://learn.microsoft.com/en-us/azure/architecture/patterns/gateway-aggregation)

### ARCH-03

**מבנה המאגר.** Domain מחזיק כללים ומצבים. Application מגדיר מקרי שימוש וממשקים, ו־Infrastructure מממש DAL, מתאמים וספקים מדומים. Contracts מחזיק DTOs ואירועים. כל host מחבר מימושים ב־DI. ServiceDefaults מרכז את כללי הטלמטריה והבריאות.

```text
PayBill/
├─ src/
│  ├─ PayBill.Domain
│  ├─ PayBill.Application
│  ├─ PayBill.Infrastructure
│  ├─ PayBill.Contracts
│  ├─ PayBill.ServiceDefaults
│  ├─ PayBill.Gateway
│  ├─ PayBill.Payments.Api
│  ├─ PayBill.Webhooks.Api
│  └─ PayBill.Operations.Api
├─ web/
│  ├─ app/                    # checkout, operations, playbook
│  ├─ components/             # shared UI and payment methods
│  └─ lib/api/                # generated API types and Gateway client
├─ tests/                     # unit, integration, browser
├─ scripts/                   # local start and demo data
├─ compose.yaml               # local PostgreSQL option
├─ docs/
├─ ai-sessions/
└─ README.md
```
