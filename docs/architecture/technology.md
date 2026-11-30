---
doc_id: TECH
version: "1.0"
status: baseline
category: architecture
owner: Platform
---

# סטאק וסביבות

[אינדקס](../README.md) · [שירותים](services.md) · [API ו־Swagger](../interfaces/api-events.md) · [קבלה](../verification/acceptance.md)

גרסאות הייחוס נבדקו ב־30 בנובמבר 2026. בשלב ההקמה נוודא תאימות וננעל את הגרסאות שנבנו ונבדקו בפועל.

| תחום | בחירה ונימוק |
|---|---|
| קליינט | Next.js 16.4.6 App Router, ‏React 19.3.1 ו־Tailwind CSS 4.3.5 לנתיבים, לשימוש חוזר ברכיבים ול־design tokens. [Next.js](https://github.com/vercel/next.js/releases/tag/v16.4.6) · [React](https://github.com/react/react/releases/tag/v19.3.1) · [Tailwind](https://github.com/tailwindlabs/tailwindcss/releases/tag/v4.3.5) |
| הידור והרצה | TypeScript 6.0.3 במצב strict ו־Node.js 26 LTS. מסלול הבנייה הרגיל של Next.js בגרסה שנבחרה משתמש ב־Compiler API של TypeScript 6. [תאימות הקומפיילר](https://raw.githubusercontent.com/vercel/next.js/v16.4.6/packages/next/src/lib/verify-typescript-setup.ts) · [Node.js](https://nodejs.org/en/about/previous-releases) |
| שרת | ‎.NET 11 STS, ‏C# 15, ‏ASP.NET Core Minimal APIs, ‏DI, ‏JWT Bearer, ‏ProblemDetails ו־ILogger. ‏YARP 2.3.0 מחבר את שירותי ‎.NET לכתובת כניסה אחת. [‎.NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [YARP](https://www.nuget.org/packages/Yarp.ReverseProxy/) |
| מסד | PostgreSQL 19.0, ‏EF Core 11 ו־Npgsql 11.0.0. אותו מנוע משמש מקומית ובבדיקות, עם טרנזקציות, אילוצי שריון והרשאת קריאה למסוף. בסקר Stack Overflow לשנת 2026 דיווחו 57.9% מהמשיבים לשאלת מסד נתונים על עבודה נרחבת עם PostgreSQL, ‏42.1% עם SQLite ו־27.1% עם SQL Server. [גרסאות PostgreSQL](https://www.postgresql.org/support/versioning/) · [Npgsql](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/) · [נתוני הסקר](https://survey.stackoverflow.co/2026/technology/data) |
| מיפוי | Mapster 10.0.14 ברישיון MIT עם מיפויים מפורשים בגבול ה־API. בעת הבדיקה היו בקירוב 91 מיליון הורדות מצטברות ל־Mapster, ‏1.2 מיליארד ל־AutoMapper וכ־41 מיליון ל־Mapperly. AutoMapper דורש בחינת תנאי רישוי. Mapperly מייצר מיפויים בזמן הידור. אפשר להחליף מיפוי נקודתי בכתיבה ידנית בהתאם למורכבות או למדידה. [Mapster](https://www.nuget.org/packages/Mapster/) · [AutoMapper](https://www.nuget.org/packages/AutoMapper/) · [רישוי](https://docs.automapper.io/en/stable/15.0-Upgrade-Guide.html) · [Mapperly](https://www.nuget.org/packages/Riok.Mapperly/) |
| חוזים | OpenAPI מובנה ב־ASP.NET Core, ‏Swagger UI 11.0.1 לבדיקה בפיתוח, ו־openapi-typescript 7.13.0 להפקת טיפוסים עבור הקליינט. [Swagger UI](https://www.nuget.org/packages/Swashbuckle.AspNetCore.SwaggerUI/11.0.1) · [openapi-typescript](https://github.com/openapi-ts/openapi-typescript/releases) |
| ניטור | OpenTelemetry .NET 1.21.0 ו־ILogger לחקירה מקומית. אפשר לייצא ל־Collector דרך OTLP ביעד. [OpenTelemetry](https://github.com/open-telemetry/opentelemetry-dotnet/releases/tag/core-1.21.0) |
| בדיקות | xUnit v3 ‏4.0.3, ‏WebApplicationFactory מ־ASP.NET Core Testing 11, ‏Testcontainers 4.17.0 למסד אמיתי מבודד, ו־Playwright 1.65.1 ב־TypeScript עם Chromium. [xUnit](https://www.nuget.org/packages/xunit.v3.mtp-v2/) · [ASP.NET Core Testing](https://www.nuget.org/packages/Microsoft.AspNetCore.Mvc.Testing/) · [Testcontainers](https://www.nuget.org/packages/Testcontainers.PostgreSql) · [Playwright](https://github.com/microsoft/playwright/releases/tag/v1.65.1) |
| סביבות | Compose למסד מקומי או חיבור PostgreSQL קיים, ו־npm ci להתקנה מתוך lockfile. Cognito מחובר דרך תצורת OIDC בפריסת היעד. [Compose](https://docs.docker.com/compose/) · [npm ci](https://docs.npmjs.com/cli/commands/npm-ci/) · [Cognito](https://docs.aws.amazon.com/cognito/latest/developerguide/amazon-cognito-user-pools-using-tokens-verifying-a-jwt.html) |

| פרופיל | תצורה |
|---|---|
| Development | Docker Compose כברירת מחדל לכל שירותי ‎.NET, ‏Next.js ו־PostgreSQL, עם ספקי דמו, זהות מקומית חתומה, Swagger ולוגים מקומיים. אפשר להריץ שירות יחיד ותלויות חיוניות ב־Compose או להריצו ישירות על המחשב לצורך דיבוג. |
| Test | PostgreSQL מבודד, זהות בטסטים ובקרת תשובות של ספקים מדומים. |
| Production | תצורה חיצונית, מסד וזהות מוגדרים, תחילת עבודה מותנית באימות ההגדרות. |

דרישות הפיתוח הן SDK 11, ‏Node.js 26 ו־PostgreSQL 19. ננעל את הגרסאות באמצעות `global.json`, ‏`Directory.Packages.props` וקובצי נעילה. שער הקבלה כולל restore, בניית ‎.NET, ‏npm ci, בדיקת טיפוסים, בניית Next.js ובדיקות PostgreSQL.

מחולל טיפוסי OpenAPI נמצא ב־`tools/api-types` עם TypeScript 5.9.3, בהתאם לתלות שהמחולל מצהיר עליה. אפליקציית Next.js ממשיכה להיבנות עם TypeScript 6.0.3.
