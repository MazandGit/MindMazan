# وضعیت اجرای شاخه executive TV Wall / Weighbridge / Workforce

تاریخ: 2026-12-03
مخزن: `MazandGit/MindMazan`
شاخه: `feature/executive-tvwall-weighbridge-workforce-invoices`
مبنای شاخه: `main` در commit `330994afa5ddc119e25177d66ffd495314a903f1`

## بررسی ورودی‌ها
- `Mazandasht_System.zip`: ۱۰ فایل Excel؛ آرشیو CRC سالم.
- `Mazandasht-Setup.zip`: ۴۶ فایل؛ آرشیو CRC سالم. این بسته React/TypeScript + Vite + Node local server است و نسخه نهایی WPF نیست.
- `MindMazan_Weighbridge_Workforce_prechange_20261203.zip`: نمونه توسعه/پیش‌نمایش شامل صفحات Weighbridge، Workforce، PurchaseInvoice، SaleInvoice و گزارش‌ها؛ ZIP سالم. این بسته به‌عنوان Prototype/Reference شناخته می‌شود و جایگزین سورس WPF نیست.
- فایل‌های Excel اصلی در این مرحله فقط‌خواندنی بررسی شده‌اند. هیچ داده عملیاتی واقعی به Seed یا Git منتقل نشده است.

## شواهد منبع Workbook
- INFO شامل Home, Company, Params, Groups, MainGroups, SubGroups, WorkGroups, Staff, Accounts, Banks, Cheques, TxnTypes, Ops, Products_Buy, Products_Sell, Baskets و Warehouses است.
- Baskol ستون‌های ثبت توزین، نوع عملیات، جهت، طرف حساب، نوع مرکبات، وزن، تعداد سبد، وزن خالص و مبلغ را دارد.
- Transactions شامل ۱۰ حساب BANK01..BANK10 و ردیف‌های واریز/برداشت و تطبیق است.
- Employees شامل Wages, Shares, Report, GroupReport, Summary و Ledger است.
- Purchases و Sales گزارش‌های مشتق‌شده از Baskol/Transactions هستند؛ Expenses از تراکنش‌ها؛ Accounting شامل Trial, Balance, BalanceClassic, Control, Learn, Sync, Calc است.
- Cheques دارای Issues و گزارش سررسید/پاس‌نشده است.
- کدهای OP01..OP08 برای عملیات باسکول در INFO هستند؛ T01..T06 برای نوع تراکنش، G/SG برای گروه/زیرگروه، BANK01..BANK10 برای بانک. این فضاهای کد نباید با کدهای نمونه Foundation ادغام معنایی شوند.
- وزن سبد P01=1.5kg و افت P02=1% در نسخه بررسی‌شده فایل مادر؛ این مقادیر فقط Defaults منبع‌اند و باید به‌صورت تنظیم قابل تغییر و Snapshot هر سند استفاده شوند.

## تغییرات این شاخه
- سند تصمیم‌های تأییدشده طراحی و UI.
- طراحی تفصیلی باسکول مستقیم/غیرمستقیم و ابزار Adapter.
- طراحی کارکرد روزانه، گروه‌های کاری، حضور، تسهیم هزینه و قفل روز.
- طراحی خرید/فروش، صافی بارفروش، سورتینگ و گرید، چک و Import.
- کاتالوگ Providerهای TV Wall و سیاست حریم خصوصی.
- Domain primitives مستقل از UI برای وزن/باسکول، تخصیص نیروی کار و محاسبات فاکتور.
- Migration پیشنهادی SQLite به‌صورت فایل جداگانه.

## مواردی که هنوز انجام نشده‌اند
- اجرای Migration در Database.Initialize و تست Upgrade از DB قبلی.
- اتصال واقعی Serial/TCP به مدل باسکول (مدل/پروتکل دستگاه و نمونه داده لازم است).
- صفحات WPF نهایی و TV Wall runtime.
- Posting واقعی فاکتور خرید/فروش، چک و هزینه‌ها.
- Providerهای آنلاین با کلید/مجوز نهایی و Cache runtime.
- تست Build/Unit در این محیط؛ dotnet/MSBuild در محیط اجرای فعلی نصب نیست. CI ویندوزی باید پس از PR اجرا شود.
- آزمون روی Windows 8.1 Update x64 واقعی.

## ایمنی داده
- هیچ داده واقعی اشخاص/تراکنش/حساب بانکی در Git اضافه نشده است.
- SQL migration به‌صورت proposal ارائه شده و تا اضافه‌شدن runner و تست backup/rollback نباید روی دیتابیس عملیاتی اجرا شود.
- مقادیر Seed صرفاً کاتالوگ و تعاریف بدون تراکنش هستند.
