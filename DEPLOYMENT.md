# מדריך פריסה — Password Manager

פריסה ב־**Vercel (לקוח React)** + **Railway (שרת .NET 8)** + **MongoDB Atlas (קיים)**.

---

## ארכיטקטורה

```
┌────────────────┐      HTTPS       ┌────────────────┐      mongodb+srv     ┌──────────────┐
│  Vercel        │ ───────────────► │  Railway       │ ──────────────────► │ MongoDB Atlas │
│  (React/Vite)  │   cookies+JWT    │  (.NET 8 API)  │                     │              │
└────────────────┘                  └────────────────┘                     └──────────────┘
```

---

## שלב 1 — פריסת השרת ב-Railway

1. היכנס ל-[railway.app](https://railway.app) → **New Project** → **Deploy from GitHub repo** → בחר את `Tamar-IL/PasswordManager`.
2. ב-**Settings** של השירות:
   - **Root Directory**: `Server`
   - **Builder**: Dockerfile (יזוהה אוטומטית מ-`Server/Dockerfile`).
3. ב-**Variables** הוסף את משתני הסביבה הבאים:

| משתנה | ערך | חובה |
|-------|------|------|
| `DB_setting__connectionString` | מחרוזת החיבור האמיתית מ-MongoDB Atlas | ✅ |
| `DB_setting__dbName` | שם מסד הנתונים | ✅ |
| `MySetting__JwtSecretKey` | מחרוזת אקראית ארוכה (≥ 32 תווים) | ✅ מומלץ |
| `Cors__AllowedOrigins` | כתובת ה-Vercel, למשל `https://your-app.vercel.app` | ✅ |
| `Security__MasterKeyBase64` | מפתח ראשי קבוע (Base64) — ראה שלב 3 | ✅ מומלץ |
| `Security__InitMatrixBase64` | מטריצת אתחול קבועה (Base64) — ראה שלב 3 | מומלץ |
| `cryptographySetting__PrivateKeyXml` | תוכן XML של מפתח RSA — לשמירת יציבות בין פריסות | מומלץ |

4. לאחר ה-Deploy, ב-**Settings → Networking → Generate Domain** קבל כתובת ציבורית, למשל:
   `https://passwordmanager-production.up.railway.app`
   זו תהיה כתובת ה-API (יש להוסיף `/api/` בסוף בשימוש הלקוח).

> **הערה:** השרת מאזין אוטומטית על ה-`PORT` ש-Railway מזריקה (טופל ב-`Program.cs`).

---

## שלב 2 — פריסת הלקוח ב-Vercel

1. היכנס ל-[vercel.com](https://vercel.com) → **Add New → Project** → בחר את `Tamar-IL/PasswordManager`.
2. **Root Directory**: `Client`
3. Framework Preset: **Vite** (יזוהה אוטומטית; build: `npm run build`, output: `dist`).
4. ב-**Environment Variables** הוסף:

| משתנה | ערך |
|-------|------|
| `VITE_API_URL` | `https://<כתובת-railway>/api/` (עם `/api/` בסוף!) |

5. **Deploy**. בסיום תקבל כתובת כמו `https://your-app.vercel.app`.
6. חזור ל-Railway ועדכן את `Cors__AllowedOrigins` לכתובת ה-Vercel הסופית → Redeploy לשרת.

---

## שלב 3 — יצירת מפתחות הצפנה יציבים (חשוב!)

הדיסק בענן זמני (ephemeral) — בלי מפתחות קבועים, סיסמאות שנשמרו לא ניתנות לפענוח אחרי Redeploy.
צור פעם אחת מפתחות והגדר אותם כמשתני סביבה ב-Railway:

**מפתח ראשי (128 בתים → Base64):**
```bash
openssl rand -base64 128 | tr -d '\n'
```
הצב את הפלט ב-`Security__MasterKeyBase64`.

**מפתח RSA (XML):** ניתן לקבל אותו מנקודת הקצה `GET /api/Passwords/generate-xml-keys` בהרצה ראשונה,
ולשמור את ה-`PrivateKey` ב-`cryptographySetting__PrivateKeyXml`.

> אם לא מגדירים אותם — המערכת תייצר מפתחות חדשים בכל הפעלה ותשמור לקובץ מקומי (עובד, אך לא יציב בין פריסות).

---

## שלב 4 — MongoDB Atlas

ב-Atlas → **Network Access** ודא שמותר חיבור מ-Railway (פשוט ביותר: `0.0.0.0/0`, או טווחי ה-IP של Railway).

---

## בדיקה מקומית (אופציונלי)

```bash
# שרת
cd Server/API && dotnet run

# לקוח (קובץ .env עם VITE_API_URL=https://localhost:7249/api/)
cd Client && npm install && npm run dev
```

---

## אבטחה — לפני פרסום הריפו כ-Public

- ✅ הסודות נקראים ממשתני סביבה (לא בקוד).
- ⚠️ סודות שהיו ב-commits קודמים (JWT key וכו') עדיין קיימים ב-**היסטוריית git**. מומלץ:
  - להחליף/לסובב (rotate) את המפתחות בפועל, **או**
  - לשכתב היסטוריה (`git filter-repo`) לפני פרסום, **או**
  - להשאיר את הריפו Private ולשתף קישור לאתר החי בלבד.
