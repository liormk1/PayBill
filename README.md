# PayBill

## מסמך האפיון (SRS)

- [מסמך SRS 1.0 המלא — `docs/srs-v1.0.html`](docs/srs-v1.0.html) כולל את הדרישות, תרשימי הארכיטקטורה, סקיצות המסכים ותוכנית האימות. לתצוגה המלאה, פתח את הקובץ בדפדפן מתוך עותק מקומי של המאגר.
- [אינדקס האפיון ב־Markdown — `docs/README.md`](docs/README.md) נוח לקריאה ישירות ב־GitHub ומקשר למסמכי הדרישות, חוזי ה־API, חוויית המשתמש והבדיקות.

## מסלול מהיר לבודק

1. הרם את הדמו לפי [הוראות Docker Compose](#פיתוח-מקומי-עם-docker-compose).
2. הפעל את שלושת נתיבי המטלה דרך ה־Gateway ב־`http://127.0.0.1:5100`. הנתיבים הם `POST /payments`, ‏`GET /payments/{id}` ו־`POST /webhooks/payment-provider`. [דוגמת הרצה](#בדיקת-ליבת-התשלום)
3. הרץ את ארבעת תרחישי החובה עם הפקודות הבאות. סקריפט ה־Webhook מכסה גם כפילות וסדר וגם timeout אחרי כתיבה מוצלחת. [מיפוי לסעיפי המטלה](docs/verification/acceptance.md)

```powershell
dotnet test --project tests/PayBill.Domain.Tests/PayBill.Domain.Tests.csproj
./scripts/smoke-reservation-race.ps1
./scripts/smoke-reservation-race.ps1 -DifferentKeys
./scripts/smoke-webhooks.ps1 -VerifyStorage
```

סדר הבנייה, הגאנט ושערי הקבלה נמצאים ב־[תוכנית המימוש](docs/delivery/implementation-plan.md). הדמו כולל Checkout, ספק וליבה מדומים, ומסוף תפעול עם Audit וחסימת ניסיונות. ראו גם [חלק ב׳](docs/delivery/part-b.md) ו[חלק ג׳](docs/delivery/part-c.md).

## פיתוח מקומי עם Docker Compose

מתוך תיקיית `paybill`, הפעל את Docker Desktop ואת הפקודות הבאות ב־PowerShell 7. סקריפט ההגדרות יוצר מפתחות מקומיים בקובץ `.env` ומשמר ערכים שכבר קיימים.

```powershell
./scripts/setup-demo.ps1
docker compose up --build
```

להרצת רכיב יחיד, בחר את שמו. Payments יעלה עם PostgreSQL. ‏Operations יעלה עם Payments לצורך הכנת הסכמה והרשאת הקריאה, ולהעברת פקודת חסימה. שירותים שמפעילים זרימה עסקית מלאה צריכים גישה לתלויות שלהם.

```powershell
docker compose up --build webhooks
docker compose up --build payments
```

| רכיב | כתובת מקומית |
|---|---|
| Gateway | `http://127.0.0.1:5100` |
| Payments | `http://127.0.0.1:5101` |
| Webhooks | `http://127.0.0.1:5102` |
| Operations | `http://127.0.0.1:5103` |
| Next.js | `http://127.0.0.1:3000` |
| PostgreSQL | `127.0.0.1:5433` עם מסד ומשתמש בשם `paybill` |

לכל API מקומי זמינים `/health/live`, ‏`/health/ready` ו־`/swagger` בפיתוח. כתובות ה־API הישירות מיועדות לדיבוג מקומי. אפשר לשנות את פורט המסד באמצעות `PAYBILL_POSTGRES_PORT`. קונטיינר הווב מגיש בניית Next.js דרך ה־Gateway. הרצה ישירה של הווב משתמשת ב־Next.js Development.

## הרצה ישירה לצורך דיבוג

להרצה ישירה דרושים ‎.NET SDK 11 לפי [global.json](global.json) ו־Node.js 26 לפי [.node-version](.node-version). ב־Windows, כשהכלים הותקנו ב־`.tools`, מפעילים אותם עם `. .\scripts\use-local-toolchain.ps1`.

עצור קודם את הקונטיינר של הרכיב שאותו תריץ ישירות, כדי לפנות את הפורט. Payments ו־Operations יכולים להמשיך להשתמש ב־PostgreSQL שב־Docker או בחיבור מקומי דרך `ConnectionStrings__PayBill`.

```powershell
docker compose up -d --wait postgres
pwsh -File .\scripts\run-service.ps1 -Service payments
```

עבור Next.js בהרצה ישירה, הרץ `npm ci --prefix web` פעם אחת ואז בחר `-Service web`. כלים וסביבות מתועדים ב־[בחירות הסטאק](docs/architecture/technology.md).

## בדיקת ליבת התשלום

לאחר הרמת ה־Gateway וה־Payments ב־Development, הרץ `./scripts/smoke-payments.ps1` ב־PowerShell 7. הבדיקה שולחת בקשות מתחרות לאותו חיוב סינתטי, מאמתת אידמפוטנטיות ובעלות, ומפעילה גם קלט שגוי ו־timeout מדומה בליבה.

בהרצת Compose אפשר להוסיף `-VerifyProviderLog` כדי לוודא שנרשמה קריאה אחת לספק המדומה. אחרי שינוי בחוזה Payments, מפיקים מחדש טיפוסי קליינט עם `npm ci --prefix tools/api-types` ולאחר מכן `npm run --prefix tools/api-types payments` כשהשירות רץ.

לנסות ידנית, בקש טוקן מ־`POST http://127.0.0.1:5101/_dev/tokens/customer-a`. שלח אל `POST http://127.0.0.1:5100/payments` את הטוקן בכותרת `Authorization: Bearer ...` ומפתח ייחודי בכותרת `Idempotency-Key`.

```json
{ "billId": "BILL-100", "amountMinor": 12000, "currency": "ILS", "instrumentId": "card-demo-4242" }
```

חיובי דמו `BILL-100` עד `BILL-999` הם בסך 120.00 ש״ח. חזרה על המפתח ועל אותם פרטים מחזירה את אותו תשלום. `GET /payments/{id}` מחזיר לבעלים את הסטטוס. כפתורי הספק בדמו מייצרים callback חתום, כך שהעיבוד עובר דרך `POST /webhooks/payment-provider`.

### Payment states and assumptions

| State | Meaning and next step |
|---|---|
| `WaitingForProvider` | The bill is reserved and a charge was requested. A verified final decline moves the attempt to `Declined`. A verified charge moves it to `ChargedAwaitingCore`. |
| `Declined` | This attempt ended without a charge. A retry creates a new attempt and follows the per-instrument limit. |
| `ChargedAwaitingCore` | A charge was confirmed. Only a core acknowledgement moves the payment to `Completed`. A timeout keeps the bill reserved for reconciliation. |
| `Completed` | Both the provider charge and core update were confirmed. Further payment attempts for the bill conflict. |

The core determines the payable balance. The demo assumes a stable bill reference and treats a final decline from the provider as authoritative. A core read can be retried once on timeout. A core write with an uncertain outcome is left pending for reconciliation.

## Demo walkthrough and verification

Open `http://127.0.0.1:5100` and sign in as demo customer A or B. Click **חשבון דמו חדש** for a fresh fixture or **Timeout בעדכון הליבה** to simulate a committed core write with a lost acknowledgement. Select a currency, request the quote and confirm payment. Choose a provider outcome. Three declines for the same card require a different instrument. The Operations console is at `/operations-console`. Sign in as the demo operator, search by the bill reference, open details and review Audit or block additional attempts.

The Checkout polls the payment status endpoint while it is waiting for the provider or core. It pauses in a hidden tab and stops at a terminal state. On opening the page, `GET /payments/current` restores the signed-in customer's latest payment, including in a fresh tab after the original was closed. The local demo uses a one-hour HttpOnly cookie. Signing out clears the demo session in the browser's tabs. The provider simulator is shown separately from payment controls. See the [Checkout requirement](docs/frontend/experience.md#ux-04) and [acceptance scenarios](docs/verification/acceptance.md#ac-ux-04).

```powershell
./scripts/smoke-payments.ps1 -VerifyProviderLog
./scripts/smoke-reservation-race.ps1
./scripts/smoke-reservation-race.ps1 -DifferentKeys
./scripts/smoke-webhooks.ps1 -VerifyStorage
./scripts/smoke-validation.ps1
dotnet test --project tests/PayBill.Domain.Tests/PayBill.Domain.Tests.csproj
npm ci --prefix web
npm exec --prefix web -- playwright install chromium
npm run --prefix web test:e2e
```

Add `-VerifyRestart` to `smoke-payments.ps1` to restart only the local Payments container and verify the existing reservation and payment ID survive.

`smoke-reservation-race.ps1` sends two requests for the same bill through the Gateway. A temporary PostgreSQL trigger gates only a unique synthetic bill. The script waits until PostgreSQL reports both inserts blocked, releases them, and checks one persisted reservation and one demo provider submission across both candidates. With one idempotency key the expected responses are `202` and `200`. With `-DifferentKeys` they are `202` and `409 Bill already reserved`.

Set `PAYBILL_BROWSER_CHANNEL=chrome` to use installed Chrome. Unit tests cover state transitions and currency boundaries. The integration scripts cover reservations, authorization, input validation and signed webhooks. Run `smoke-validation.ps1` against the local Compose stack. It checks invalid requests through the Gateway and confirms payment counts in PostgreSQL. Playwright exercises the same Gateway on desktop and mobile viewports. See the [acceptance matrix](docs/verification/acceptance.md#ac-sec-03).

The demo uses fake provider and core adapters. The timeout fixture intentionally stays pending for operations review. Live processing, automated reconciliation and cloud event delivery are described in the SRS as follow-on work.
