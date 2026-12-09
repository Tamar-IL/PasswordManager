# מדריך פריסה — Password Manager (שירות אחד)

הלקוח (React) נבנה ומוגש **מתוך שרת ה-.NET** — שירות אחד, כתובת אחת.
אין צורך ב-Vercel, אין בעיות CORS ואין בעיות קוקיז בין דומיינים.

```
 דפדפן ──HTTPS──► [ שירות אחד: .NET 8 API + React (wwwroot) ] ──mongodb+srv──► MongoDB Atlas
                    /        → האתר
                    /api/... → ה-API
```

הבנייה נעשית מה-`Dockerfile` שבשורש הריפו (Node בונה את הלקוח → .NET בונה את השרת → מאחדים).

---

## אפשרות א' — Render (יש מסלול חינמי) — מומלץ

1. היכנס ל-[render.com](https://render.com) והתחבר עם GitHub.
2. **New → Blueprint** → בחר את הריפו `Tamar-IL/PasswordManager`.
   Render יקרא את `render.yaml` ויצור שירות Web אחד מה-Dockerfile.
3. מלא את משתני הסביבה שהוא יבקש (ראה טבלה למטה) → **Apply**.
4. בסיום תקבל כתובת כמו `https://password-manager.onrender.com` — זה הכל.

> במסלול החינמי השירות "נרדם" אחרי זמן ללא שימוש, והפנייה הראשונה לוקחת כחצי דקה.

## אפשרות ב' — Railway

1. [railway.app](https://railway.app) → **New Project → Deploy from GitHub repo** → בחר את הריפו.
2. **Settings → Root Directory**: השאר ריק (שורש הריפו). ה-Dockerfile יזוהה אוטומטית.
3. הוסף את משתני הסביבה (טבלה למטה).
4. **Settings → Networking → Generate Domain**.

---

## משתני סביבה

| משתנה | ערך | חובה |
|-------|------|------|
| `DB_setting__connectionString` | מחרוזת החיבור מ-MongoDB Atlas | ✅ |
| `DB_setting__dbName` | שם מסד הנתונים | ✅ |
| `MySetting__JwtSecretKey` | מחרוזת אקראית ארוכה (≥ 32 תווים). ב-Render נוצרת אוטומטית | ✅ |
| `Security__MasterKeyBase64` | מפתח ראשי קבוע (Base64) — ראה למטה | ✅ מומלץ מאוד |
| `cryptographySetting__PrivateKeyXml` | תוכן XML של מפתח RSA פרטי | מומלץ |

**לא צריך** `VITE_API_URL` ולא צריך `Cors__AllowedOrigins` — הכל באותו דומיין.

### מפתחות הצפנה יציבים (חשוב!)

הדיסק בענן זמני — בלי מפתחות קבועים, סיסמאות שנשמרו **לא יהיו ניתנות לפענוח** אחרי פריסה מחדש.

```bash
openssl rand -base64 128 | tr -d '\n'
```
הצב את הפלט ב-`Security__MasterKeyBase64`.

מפתח RSA: קבל אותו מ-`GET /api/Passwords/generate-xml-keys` בהרצה הראשונה ושמור את ה-`PrivateKey`
ב-`cryptographySetting__PrivateKeyXml`.

## MongoDB Atlas

**Network Access** → אפשר גישה מ-`0.0.0.0/0` (לשרתי ענן אין IP קבוע במסלולים הבסיסיים).

---

## הרצה מקומית

```bash
# שרת
cd Server/API && dotnet run

# לקוח (בפיתוח פונה ל-https://localhost:7249/api/)
cd Client && npm install && npm run dev
```

---

## אבטחה

- ⚠️ ב-`Server/API/appsettings.json` וב-היסטוריית git יש ערכים ישנים (JWT key, AES key).
  בפרודקשן **חובה** להגדיר `MySetting__JwtSecretKey` חדש — הוא דורס את הערך שבקובץ.
- אם הריפו יהפוך ל-Public: החלף (rotate) את סיסמת MongoDB ומפתחות שהיו אי פעם ב-commits.
