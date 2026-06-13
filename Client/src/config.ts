// כתובת ה-API. בפרודקשן נקבעת ממשתנה סביבה VITE_API_URL (מוגדר ב-Vercel),
// ובפיתוח נופלת לברירת מחדל המקומית.
const raw = (import.meta.env.VITE_API_URL as string) || 'https://localhost:7249/api/';

// הקוד מצרף נתיבים בצורה `${API_URL}Auth/login`, לכן נוודא סיומת '/'
export const API_URL = raw.endsWith('/') ? raw : `${raw}/`;
