---
doc_id: OBS
version: "1.0"
status: baseline
category: operations
owner: Platform
---

# חוזה תפעולי לכל שירות

[אינדקס](../README.md) · [בעלות שירותים](../architecture/services.md) · [אבטחה](../security/access-and-validation.md) · [מטריצת קבלה](../verification/acceptance.md)

### OBS-01

**זהות וקורלציה.** לכל שירות `service.name` יציב ולכל מופע `service.instance.id` ייחודי. מוסיפים זמן UTC, גרסה וסביבה. `TraceId` משותף למסלול של בקשה ו־`SpanId` מזהה שלב. מעבירים הקשר ב־`traceparent` ב־HTTP ובמטא־דאטה של אירועים פנימיים. webhook חיצוני עשוי להתחיל trace חדש. מקשרים לפי `CheckoutId`, ‏`PaymentAttemptId`, מזהה ספק, אירוע או פעולה לפי מה שידוע.

### OBS-02

**לוגים, מדדים ובריאות.** לוג מובנה כולל פעולה, תוצאה, משך וקוד שגיאה. לוגים לרשת מתעדים כשל, timeout וניסיון חוזר. בשגיאות API מחזירים מזהה למעקב. נמדוד זמני תגובה, שגיאות ומספר תשלומים שממתינים לאישור הליבה. `/health/live` בודק שהמופע פועל ו־`/health/ready` בודק מוכנות ותלויות הכרחיות. פרטי כרטיס, סודות וגוף webhook גולמי נשארים מחוץ לנתוני התפעול.

### OBS-03

**Audit וחקירה.** שומרים עם שינוי המצב רשומה עם זמן, מבצע, מקור, סיבה, מזהי פעולה, מצב קודם וחדש. ניסיונות מול ספק או ליבה שדרושים לחקירה מתועדים גם כאשר המצב העסקי אינו משתנה. המפעיל מסנן לתשלומים שחויבו וממתינים לאישור הליבה, מוצא את מזהה הניסיון, ומחפש באמצעותו את אישור הספק, קבלת האירוע ב־Payments, ותוצאת ה־timeout. הלוג מסביר איפה ומתי אירעה התקלה, וה־Audit מתעד את השינוי העסקי.

[מזהי שירות ב־OpenTelemetry](https://opentelemetry.io/docs/specs/semconv/resource/service/) · [W3C Trace Context](https://www.w3.org/TR/trace-context/)
