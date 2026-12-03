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


## زیرسیستم اسناد، پیش‌نویس و چاپ دوگانه

### دو خروجی با یک مرجع مالی
- PartyReceipt: رسید بیرونی برای طرف حساب؛ شامل اطلاعات معامله/تسویه، روش و ابزار پرداخت، تخصیص، مانده، وضعیت وصول، متن حقوقی نسخه‌دار و امضاهای مرتبط.
- AccountingVoucher: سند حسابداری داخلی مبتنی بر JournalEntry؛ شامل شماره سند، تاریخ، شرح کدگذاری‌شده، کد/عنوان حساب، طرف حساب/مرکز هزینه، ردیف‌های بدهکار و بستانکار، جمع کنترل و امضاهای سازمانی.
- هر دو به SourceDocumentId و در صورت وجود JournalEntryId مشترک متصل‌اند؛ تولید/چاپ دو خروجی هیچ Posting دوم یا تراکنش مالی جدیدی ایجاد نمی‌کند.

### Snapshot و تغییرناپذیری
- رسید طرف حساب از Snapshot مستقل و هش‌شده صادر می‌شود؛ تغییر بعدی فاکتور یا پرداخت محتوای نسخه قبلی را تغییر نمی‌دهد.
- سند حسابداری نهایی پس از POSTED از JournalEntry/JournalLines یک AccountingVoucherSnapshot نسخه‌دار و هش‌شده می‌سازد.
- نسخه چاپ‌شده نهایی، امضاکنندگان، نقش/اختیار، زمان تأیید، نسخه قالب، Hash، PrintCount و LastPrintedAt را نگه می‌دارد.
- سند قطعی با ویرایش یا حذف اصلاح نمی‌شود؛ سند معکوس/اصلاحی جدید با Audit ساخته می‌شود.
- پیش‌نمایش DRAFT/REVIEW زنده و دارای Watermark است و نباید با Snapshot رسمی اشتباه شود.

### گردش کار
DRAFT → REVIEW → APPROVED → POSTED
- DRAFT: قابل ویرایش توسط ایجادکننده یا نقش مجاز؛ در فهرست پیش‌نویس‌ها دیده می‌شود؛ اثر مالی/انباری ندارد.
- REVIEW: برای کنترل و تأیید ارسال شده؛ در صف بررسی قابل مشاهده است؛ اثر قطعی ندارد.
- APPROVED: تأییدهای لازم ثبت شده‌اند؛ آماده Posting.
- POSTED: Journal متوازن و اثر قطعی در Ledger؛ غیرقابل ویرایش.
- Preview در تمام مراحل مجاز است، اما در DRAFT/REVIEW با برچسب غیرقطعی. چاپ رسمی سند حسابداری فقط پس از POSTED مجاز است.

### اختیار و امضا
- تأیید داخلی باید هویت کاربر، نقش، مجوز، Delegation، زمان و AuditEvent را ذخیره کند.
- امضای الزامی سند مالی: حسابدار + مدیر؛ در غیاب مدیر، معاون/مسئول بالادست فقط با Delegation معتبر.
- رسید بیرونی حسب نوع عملیات علاوه بر امضاهای سازمانی، محل امضای پرداخت‌کننده/دریافت‌کننده یا تحویل‌دهنده/تحویل‌گیرنده دارد.
- نام و سمت چاپی از پروفایل هویتی و اختیار معتبر خوانده می‌شود؛ تصویر امضای دستی یا امضای الکترونیکی پیشرفته موضوعی جدا و نیازمند تصویب امنیتی/حقوقی است.

### کاتالوگ‌های کدگذاری‌شده
DocumentPurposeCode، OperationCode، PaymentMethodCode، BankAccountId، PartyId، CostCenterCode و PostingRuleVersion از تنظیمات/اطلاعات پایه خوانده می‌شوند. شرح استاندارد با انتخاب کد پر می‌شود و شرح تکمیلی آزاد باقی می‌ماند. «مانده حساب» Query دفتر معین/کل است، نه نوع تراکنش یا مبلغی که کاربر دستی وارد کند.

### چیدمان چاپ
- رسید طرف حساب و سند حسابداری داخلی دو قالب جدا هستند.
- سند حسابداری برای چاپ A4 و ترجیحاً یک‌صفحه‌ای طراحی می‌شود؛ اگر تعداد ردیف‌های دفتر روزنامه از ظرفیت صفحه بیشتر شد، ادامه صفحات با شماره صفحه و شماره سند مشترک چاپ می‌شوند.
- پیش‌نمایش باید همان Pagination، فونت، اندازه، سربرگ، امضا و حاشیه چاپ واقعی را نشان دهد.
