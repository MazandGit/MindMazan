# معماری فنی

## سبک
Modular Monolith با لایه‌های Presentation (WPF/MVVM)، Application (Use Cases)، Domain (قواعد پایدار) و Infrastructure (SQLite، فایل، چاپ، Import/Export). از Microservice، سرویس ابری اجباری و معماری پیچیده غیرضروری اجتناب شود.

## پشته هدف
- Windows 8.1 Update x64
- .NET Framework 4.8 و C# 7.3
- WPF
- SQLite با Foreign Keys و WAL
- NuGet dependencies نسخه‌قفل‌شده
- Build در Windows runner و تست روی سیستم هدف

## ماژول‌ها
Identity, MasterData, Weighbridge, Purchasing, Sales, Sorting, Inventory, BasketCustody, Partnership, Expenses, Banking, Cheques, Settlement, Accounting, Reporting, ImportExport, Backup, Audit, Settings.

## قواعد وابستگی
- MasterData و Identity از ماژول‌های دیگر مستقل‌اند.
- اسناد عملیاتی به MasterData ارجاع می‌دهند.
- عملیات قطعی از طریق Posting Service به Inventory Ledger و Accounting Journal متصل می‌شود.
- Banking و Cheques فقط از طریق تراکنش‌های ثبت‌شده و سند منبع اثر حسابداری ایجاد می‌کنند.
- گزارش‌ها فقط Read Model/Query هستند و نباید منطق ثبت را تغییر دهند.
- Import ابتدا Staging است؛ سپس Use Caseهای واقعی را فراخوانی می‌کند.

## تراکنش و تکرارپذیری
تأیید سند، درج PostedDocument، ایجاد StockMovements و JournalEntries باید در یک تراکنش واحد انجام شود. Unique SourceDocumentId و IdempotencyKey مانع اثر تکراری می‌شوند. شکست هر بخش کل تراکنش را Rollback می‌کند.

## نمایشگر دوم
پنجره WPF مستقل با انتخاب Screen از System.Windows.Forms.Screen؛ فقط Queryهای Read-only؛ اتصال/قطع مانیتور بدون توقف پنجره اصلی.

## سازگاری
هر Package باید Target Framework، نسخه، معماری CPU، پشتیبانی Windows 8.1، نیاز Runtime و روش بسته‌بندی آفلاین داشته باشد. از APIهای فقط Windows 10/11 و WebView2 اجباری اجتناب شود.


## معماری نمایشگر همراه (Mobile Read-only Portal)

### مرزبندی
Mobile Portal یک سطح دسترسی راه دور مستقل و فقط‌خواندنی است؛ نه Remote Desktop، نه کنترل از راه دور و نه پنجره دوم WPF. هسته عملیاتی همچنان WPF + SQLite محلی و آفلاین باقی می‌ماند. TV Wall نمایشگر دوم دسکتاپ است و سیاست چرخش ۱۰ ثانیه‌ای آن مستقل از Mobile Portal است.

### الگوی انتشار و دریافت دستی
1. کاربر مجاز در دسکتاپ، فرمان صریح «انتشار داده برای نمایشگر همراه» را اجرا می‌کند.
2. لایه Application فقط Projection/DTOهای سفیدفهرست‌شده را از Read Model محلی استخراج می‌کند؛ هرگز فایل SQLite، Backup یا جدول‌های خام را ارسال نمی‌کند.
3. Snapshot نسخه‌دار، دارای CompanyId، زمان تولید UTC، زمان آخرین داده منبع، نسخه Schema، دامنه داده و Hash محتوا از طریق HTTPS به مخزن نمایشی ارسال می‌شود.
4. کاربر موبایل دکمه «تازه‌سازی» را می‌زند؛ API فقط آخرین Snapshot منتشرشده و مجاز برای همان کاربر را برمی‌گرداند.
5. هیچ زمان‌بند، Polling، Push، Auto-refresh هنگام بازشدن/بازگشت برنامه یا Background Sync مجاز نیست.
6. اگر Snapshot تازه‌ای منتشر نشده باشد، همان نسخه قبلی با برچسب زمان انتشار نمایش داده می‌شود؛ رابط هرگز آن را داده زنده معرفی نمی‌کند.

### هویت و مجوزها
- هویت موبایل به یک کاربر شناخته‌شده متصل می‌شود، اما احراز هویت موبایل و عضویت در گروه‌های موبایل مستقل و صریح است.
- عضویت در نقش دسکتاپ به‌تنهایی دسترسی موبایل ایجاد نمی‌کند.
- MobileAccessGroup، MobileUserGroup، MobilePermission، MobileDataScope و MobilePrivacyPolicy مفاهیم دامنه‌اند؛ جزئیات فیزیکی Schema تا طراحی Migration جداگانه تثبیت می‌شود.
- اصل Default Deny است. مجوزها در سطح API و Query اعمال می‌شوند؛ گروه‌های مجاز به‌صورت صریح تعیین می‌شوند و Deny صریح بر Grant غلبه می‌کند.
- دامنه داده می‌تواند محدود به خلاصه تجمیعی شرکت، اشخاص تخصیص‌یافته، واحد/بخش مجاز یا داده کامل مجاز باشد.
- فیلدهای حساس مانند کد ملی، تلفن، شماره حساب، اطلاعات چک و مبالغ تفصیلی باید Mask/Redact شوند مگر مجوز مستقل آن فیلد وجود داشته باشد.
- هر پاسخ API باید با UserId، CompanyId، Permission Set، Data Scope و Privacy Class فیلتر شود؛ فیلترکردن صرفاً در رابط موبایل مردود است.

### مجوزهای پیشنهادی
- mobile.refresh
- mobile.dashboard.operations.read
- mobile.dashboard.sorting.read
- mobile.partners.summary.read
- mobile.partners.details.read
- mobile.finance.summary.read
- mobile.finance.details.read
- mobile.cheques.summary.read
- mobile.cheques.details.read
- mobile.inventory.read
- mobile.workforce.summary.read
- mobile.reports.read
- mobile.snapshot.publish (فقط دسکتاپ و کاربران مجاز)

هیچ مجوز موبایلی برای create/update/delete/approve/post/pay/issue-cheque یا hardware-command تعریف نمی‌شود.

### API و قرارداد
- POST /api/mobile/v1/auth/session — ایجاد نشست احراز هویت‌شده.
- GET /api/mobile/v1/me/permissions — دریافت مجوزها و دامنه‌های مؤثر کاربر.
- POST /api/mobile/v1/snapshots/publish — انتشار دستی Projection از دسکتاپ؛ فقط با مجوز mobile.snapshot.publish و اعتبار دستگاه.
- GET /api/mobile/v1/snapshot — دریافت دستی آخرین Snapshot مجاز؛ پاسخ دارای fetchedAt، publishedAt، sourceDataThrough، schemaVersion و snapshotId است.
- GET /api/mobile/v1/reports/{reportKey} — فقط برای گزارش‌های سفیدفهرست‌شده و مجاز، در صورت نیاز به صفحه‌بندی.
- POST /api/mobile/v1/auth/logout — پایان نشست.
- هیچ Endpoint کسب‌وکاری برای تغییر داده وجود ندارد. POST انتشار صرفاً انتقال Projection مجاز است و مجوزی برای تغییر دیتابیس اصلی ایجاد نمی‌کند.

### امنیت و نگهداری
- ارتباط HTTPS با TLS سازگار با کلاینت هدف؛ گواهی معتبر و چرخش کلید.
- Access Token کوتاه‌عمر، ابطال نشست، محدودیت نرخ و ثبت تلاش ناموفق.
- راز دستگاه/کلید انتشار در مخزن امن سیستم‌عامل نگهداری می‌شود و وارد Git، Snapshot، Log یا Backup قابل اشتراک نمی‌شود.
- API داده شخصی را با Cache-Control: no-store عرضه می‌کند؛ Service Worker فقط App Shell استاتیک را Cache می‌کند.
- داده خصوصی در LocalStorage/IndexedDB/Cache Storage ذخیره نمی‌شود؛ خروج کاربر حافظه نشست را پاک می‌کند.
- سرور فقط Projectionهای مجاز و حداقلی را نگه می‌دارد؛ هیچ فایل کامل دیتابیس، Backup، Workbook یا سند خام عملیاتی بارگذاری نمی‌شود.
- Audit برای ورود، خروج، انتشار، Refresh، دسترسی ردشده، تغییر گروه و تغییر مجوز الزامی است.
- سیاست میزبانی، محل نگهداری، دوره Retention و ارائه‌دهنده پایگاه داده سرور هنوز انتخاب نشده‌اند و نباید در کد Hard-code شوند.

### رفتار رابط
- PWA واکنش‌گرا با زبان فارسی RTL و تاریخ شمسی/ساعت ۲۴ ساعته.
- دکمه Refresh دستی و وضعیت Loading/Success/Error.
- نمایش جداگانه آخرین انتشار دسکتاپ و آخرین دریافت موبایل.
- نمایش هشدار Stale/بدون Snapshot/قطع اینترنت؛ خطا نباید به‌صورت صفر یا داده معتبر نمایش داده شود.
- صفحات فقط در صورت داشتن مجوز ظاهر می‌شوند؛ API مستقل از UI همان مجوز را دوباره بررسی می‌کند.
- TV Wall همچنان چرخش خودکار ۱۰ ثانیه‌ای دارد؛ این سیاست به Mobile Portal سرایت نمی‌کند.

### اثر بر Windows 8.1
کلاینت دسکتاپ همان WPF/.NET Framework 4.8/SQLite باقی می‌ماند. Mobile Portal در مرورگر تلفن اجرا می‌شود و نباید وابستگی WebView2 یا Runtime جدید به نصب‌کننده Windows 8.1 اضافه کند.
