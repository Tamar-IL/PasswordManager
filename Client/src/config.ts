// כתובת ה-API.
// - פריסה מאוחדת (הלקוח מוגש מתוך שרת ה-.NET): כתובת יחסית '/api/' - אותו דומיין.
// - ניתן לדרוס עם VITE_API_URL (למשל לפריסה נפרדת).
// - בפיתוח מקומי נופלת לשרת המקומי.
const raw =
  (import.meta.env.VITE_API_URL as string) ||
  (import.meta.env.PROD ? '/api/' : 'https://localhost:7249/api/');

// הקוד מצרף נתיבים בצורה `${API_URL}Auth/login`, לכן נוודא סיומת '/'
export const API_URL = raw.endsWith('/') ? raw : `${raw}/`;
