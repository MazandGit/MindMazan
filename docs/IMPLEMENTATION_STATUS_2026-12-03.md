# وضعیت اجرای شاخه executive TV Wall / Weighbridge / Workforce

تاریخ: 2026-12-03
مخزن: MazandGit/MindMazan
شاخه: feature/executive-tvwall-weighbridge-workforce-invoices
مبنای شاخه: main در commit 330994afa5ddc119e25177d66ffd495314a903f1
آخرین commit این فاز: 85fb6ebe3b7e52f8b0f6c7e01ff566d439f5de6f

## بررسی ورودی‌ها
- Mazandasht_System.zip: ۱۰ فایل Excel؛ آرشیو CRC سالم.
- Mazandasht-Setup.zip: ۴۶ فایل؛ آرشیو CRC سالم. این بسته React/TypeScript + Vite + Node local server است و نسخه نهایی WPF نیست.
- MindMazan_Weighbridge_Workforce_prechange_20261203.zip: نمونه توسعه/پیش‌نمایش شامل صفحات Weighbridge، Workforce، PurchaseInvoice، SaleInvoice و گزارش‌ها؛ ZIP سالم. این بسته به‌عنوان Prototype/Reference شناخته می‌شود و جایگزین سورس WPF نیست.
- فایل‌های Excel اصلی فقط‌خواندنی بررسی شده‌اند. هیچ داده عملیاتی واقعی به Seed یا Git منتقل نشده است.

## شواهد منبع Workbook
- INFO شامل Home, Company, Params, Groups, MainGroups, SubGroups, WorkGroups, Staff, Accounts, Banks, Cheques, TxnTypes, Ops, Products_Buy, Products_Sell, Baskets, Warehouses, Lists و Help است.
- Baskol ستون‌های ثبت توزین، نوع عملیات، جهت، طرف حساب، نوع مرکبات، وزن، تعداد سبد، وزن خالص، مبلغ و توضیحات را دارد.
- Transactions شامل Entry و ۱۰ حساب BANK01..BANK10، واریز/برداشت و تطبیق است.
- Employees شامل Wages, Shares, Report, GroupReport, Summary و Ledger است.
- Purchases و Sales گزارش‌های مشتق‌شده از Baskol/Transactions هستند؛ Expenses از تراکنش‌ها؛ Accounting شامل Trial, Balance, BalanceClassic, Control, Learn, Sync, Calc است.
- Cheques دارای Issues و گزارش سررسید/پاس‌نشده است.
- کدهای OP01..OP08 برای عملیات باسکول، T01..T06 برای نوع تراکنش و G/SG برای گروه/زیرگروه هستند. این فضاهای کد نباید با کدهای نمونه Foundation مخلوط شوند.
- P01 وزن تار سبد ۱٫۵ کیلوگرم و P02 افت پیش‌فرض خرید ۱٪ در نسخه بررسی‌شده فایل مادر هستند؛ فقط Defaults قابل‌تغییرند و باید Snapshot هر سند شوند.

## تغییرات این شاخه
- تصمیم‌های تأییدشده میزکار و TV Wall: executive / two / both / 10 seconds / profiles و ۹ صفحه انتخابی.
- مستندات فاکتور خرید/فروش، صافی بارفروش، سورتینگ/گرید، چک، Import، باسکول و کارکرد روزانه.
- Domain primitives مستقل از UI برای Direct/Indirect weighbridge، جفت‌سازی Loaded/Empty، parser قابل تنظیم، تخصیص نیروی کار، تسهیم دقیق ریال، محاسبات خرید و مقایسه صافی فروش.
- SerialPort adapter با reconnect و Manual adapter؛ هنوز به UI اصلی متصل نشده و روی دستگاه واقعی آزمایش نشده.
- Provider catalog و JSON template برای NerkhAra، Frankfurter، Tabloo، Custom، GDELT، RSS و Weather؛ همه Providerها به‌صورت پیش‌فرض غیرفعال‌اند.
- Migration proposalهای SQLite شماره 0002 و 0003 برای باسکول، نیروی انسانی، TV Wall، فاکتور، سورتینگ و چک.
- نقش‌های جدید Agent برای باسکول/نیروی انسانی و TV Wall/Provider.

## شواهد CI
GitHub Actions Run 46986109184 روی Windows runner با نتیجه SUCCESS:
- Restore: موفق
- Test domain library: موفق
- Build desktop x64: موفق
- Upload desktop build artifact: موفق

این CI نتیجه Build روی runner ویندوزی GitHub است؛ به معنی تست نصب و اجرای واقعی روی Windows 8.1 Update x64 یا تست باسکول فیزیکی نیست.

## تغییرات اجرایی جدید — Migration Foundation
- MigrationRunner نسخه‌های 0001 تا 0004 به مسیر Database.Initialize متصل شد.
- Migrationها Embedded و نسخه‌دار هستند؛ هر نسخه در تراکنش مستقل اجرا می‌شود.
- دیتابیس موجود قبل از هر Migration در MigrationBackups با SHA-256 پشتیبان می‌گیرد.
- Foreign Key Check پس از هر Migration اجرا می‌شود.
- Rollback آخرین Migration فقط برای Administrator تعریف شده؛ Backup ایمنی می‌سازد و پس از بازیابی نشانگر سازگاری نسخه قبلی ایجاد می‌کند.
- 0004 جداول ChartOfAccounts، PostingRules، PostingRuleLines، JournalEntries، JournalLines، BankAccounts، BankTransactions و ExpenseDocuments/Lines را اضافه می‌کند.
- عمداً حساب‌ها و Posting Rule فعال Seed نشده‌اند؛ تا تصویب کدینگ و سیاست مالی، Posting واقعی باید مسدود بماند.
- تست‌های Integration برای دیتابیس تازه، idempotency و ارتقای Legacy اضافه شده‌اند؛ نتیجه CI پس از Commit جداگانه ثبت می‌شود.

## مواردی که هنوز انجام نشده‌اند
- اتصال Migration runner به Database.Initialize و تست Upgrade از DB قبلی با Backup/Rollback.
- اتصال UI باسکول به SerialPort adapter و نمایشگر زنده در میزکار.
- تأیید پروتکل واقعی دستگاه باسکول و تست روی سخت‌افزار.
- پیاده‌سازی نهایی صفحات WPF برای TV Wall، فاکتور خرید/فروش، صافی و کارکرد روزانه.
- Posting واقعی فاکتور، هزینه، چک، سورتینگ و کارکرد به دفتر کل/انبار.
- اجرای Providerهای آنلاین با Cache runtime و کلیدهای امن؛ presetها هنوز فقط تعریف‌اند.
- آزمون نصب/اجرا روی Windows 8.1 Update x64 واقعی.

## ایمنی داده
- هیچ داده واقعی اشخاص/تراکنش/حساب بانکی در Git اضافه نشده است.
- SQL migration به‌صورت proposal ارائه شده و تا اضافه‌شدن runner و تست backup/rollback نباید روی دیتابیس عملیاتی اجرا شود.
- مقادیر Seed صرفاً کاتالوگ و تعاریف بدون تراکنش هستند.
- پیش‌نمایش گرافیکی ساخته‌شده در گفتگو یک Concept Render است، نه Screenshot از برنامه در حال اجرا.


## وضعیت اجرایی پس از Migration و باسکول — ۱۴۰۵/۰۹/۱۲
- Commit زیرساخت Migration: 591b5caab7034abd3a8d0fdd8b253c8137266c93.
- GitHub Actions Run 46991856332: SUCCESS؛ ۲۱ تست موفق، Restore موفق، Build دسکتاپ x64 موفق و Artifact ساخته شد.
- MigrationRunner نسخه‌های 0001 تا 0004 به Database.Initialize متصل شده است.
- پنجره مدیریت نسخه Schema و Rollback مدیرمحور اضافه شده است.
- Runtime باسکول Serial در شروع میزکار فعال می‌شود، تنظیمات در AppSettings نگهداری می‌شوند و در خروج برنامه Adapter متوقف می‌شود.
- فرم ثبت عملیات Direct/Indirect به میزکار متصل شده است؛ ورود دستی همیشه موجود است و قرائت سخت‌افزاری فقط در وضعیت Stable و تازه قابل Capture است.
- رکوردهای جدید در WeighbridgeReadings و WeighbridgeOperations ذخیره و به Documents متصل می‌شوند؛ وضعیت اولیه REVIEW است.
- داشبورد و دفتر باسکول، رکوردهای جدید و قبض‌های قدیمی را با هم می‌خوانند.
- تست سخت‌افزار فیزیکی انجام نشده؛ مدل دستگاه و پروتکل واقعی هنوز لازم است.
- صفحات کارکرد روزانه، فاکتور خرید/فروش و Posting/چک/هزینه/دفتر کل هنوز در حال توسعه‌اند؛ Migration 0004 فقط Schema آن‌ها را آماده کرده است.
