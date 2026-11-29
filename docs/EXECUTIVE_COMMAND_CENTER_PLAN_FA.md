# برنامه پیاده‌سازی Executive Command Center

Branch: feature/executive-command-center

## گام 1 — مستندات و قراردادها
- ثبت تصمیمات مالک و معیارهای پذیرش.
- قرارداد داده هر صفحه.
- قرارداد Providerها و محدودیت‌های Windows 8.1.
- مدل امنیت و نقش‌ها.

## گام 2 — زیرساخت WPF دو نمایشگر
- DisplayTopologyService برای تشخیص Screen و DPI.
- TVWallWindow مستقل و فقط‌خواندنی.
- پنجره مدیریت اصلی بدون تغییر در منطق ثبت موجود.
- کنترل نمایشگر دوم و fallback امن.
- صفحات مصوب با وضعیت واقعی ماژول‌ها.

## گام 3 — پروفایل و چیدمان
- ScreenProfile، PageProfile، WidgetInstance.
- Grid + Pixel layout model.
- ذخیره تنظیمات در SQLite.
- تنظیم مدت چرخش و انتخاب صفحات.
- پروفایل عمومی/محرمانه با بازگشت پیش‌فرض به PUBLIC.

## گام 4 — Providerهای بازار
- NerkhAra، Tabloo، Frankfurter v2.
- Cache محلی و freshness.
- Custom HTTPS JSON adapter.
- محدودیت درخواست، timeout، validation، attribution و unit.
- عدم دخالت در عملیات مالی.

## گام 5 — هویت نامتقارن Developer
- RSA key pair و public-key registry.
- challenge/response.
- محافظت کلید خصوصی توسط Windows profile.
- recovery/export/rotation قبل از بهره‌برداری عملیاتی.

## گام 6 — داشبوردهای عملیاتی واقعی
- اتصال صفحات به Queryهای Ledger قطعی پس از تکمیل ماژول‌های اصلی.
- هیچ مقدار فرضی یا hard-coded در KPIها.
- Drill-down به اسناد و گزارش‌ها بر اساس مجوز.

## Acceptance/QA
- Unit test برای parser و واحدها.
- Test برای PUBLIC/CONFIDENTIAL permission.
- Test برای Page rotation و screen fallback.
- Test برای offline/timeout/429/malformed JSON.
- Test برای عدم اجرای mutation از TV Wall.
- Build WPF x64 در Windows CI.
- آزمون دستی روی Windows 8.1 Update x64 و 4GB RAM.
- تست رزولوشن 1366×768 و 1920×1080، DPI 100% و 125%.

## گزارش واقعیت اجرا
هر گام باید با وضعیت PASS / FAIL / BLOCKED و شواهد مشخص شود. CI ویندوز جدید جایگزین تست واقعی Windows 8.1 نیست.
