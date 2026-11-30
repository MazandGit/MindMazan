# وضعیت واقعی پروژه

تاریخ: 2026-11-30

## مخزن و شواهد Build
- مخزن خصوصی: https://github.com/MazandGit/Mazandasht
- شاخه اصلی: main
- Solution: WPF / C# 7.3 / .NET Framework 4.8 / x64 / SQLite
- GitHub Actions روی Windows Server 2022: Build موفق.
- تست‌های خودکار: 9 از 9 موفق.
- Installer Foundation Alpha با Inno Setup 6 ساخته و به‌صورت Artifact منتشر شده است.
- Run: 46274481586
- Commit: 4810771b814247c74be73670ae7d4bc965b0de25
- Installer Artifact ID: 15315572633
- Installer SHA-256: 42E1C90197FB359FDB811C9E377A38ABDF414100BBD4FA38F5A923F5BC3FC2E3
- Artifact ZIP SHA-256: 39c71f4a4a9363a2702e78d1447f2c62575287ed7d2ecd434cc397b6905090de
- Artifact retention تا 2027-02-27
- این شواهد Build روی Windows Server 2022 هستند؛ تست Windows 8.1 واقعی هنوز انجام نشده است.

## پیاده‌سازی‌شده
| قابلیت | وضعیت |
|---|---|
| پوسته WPF فارسی RTL، هدر/Sidebar ثابت و اسکرول محتوای داخلی | پیاده‌سازی شده |
| اولین اجرا، ساخت Administrator و ورود | پیاده‌سازی شده |
| رمز Hash/Salt و کلید خصوصی مجزا برای هر کاربر | پیاده‌سازی شده؛ Hash در DB و نمایش خام یک‌باره |
| مدیریت کاربران و نقش‌های پایه | ایجاد کاربر، صدور/چرخش کلید؛ ماتریس مجوز کامل نیست |
| SQLite محلی و Seed داده‌های عمومی | پیاده‌سازی شده؛ داده عملیاتی واقعی خالی |
| فهرست بانک‌ها و انواع عملیات پایه | پیاده‌سازی شده |
| اشخاص و Quick Add | ایجاد و فهرست؛ ویرایش/غیرفعال‌سازی UI کامل نیست |
| گروه محصول و محصول سلسله‌مراتبی | Quick Add و فهرست |
| قبض باسکول | ثبت اتمیک، محاسبه خالص، وضعیت REVIEW و فهرست |
| صف بررسی مدیر | تأیید سند عمومی و باسکول؛ بدون Posting مالی/انباری |
| Backup محلی | Online Backup API، Integrity Check، SHA-256، Retention و Backup هنگام خروج |
| Restore | فقط مدیر؛ بررسی سلامت/ساختار و وجود همان حساب مدیر، Backup پیش از جایگزینی و خروج اجباری برای ورود مجدد |
| پاکسازی دیتابیس | دو حالت، فقط مدیر، Preview تعداد رکورد، عبارت تأیید، Backup اجباری و کنترل تغییر تعداد رکورد |

## ماژول‌های ناقص/ساخته‌نشده
- موتور کامل خرید و فروش، فاکتورها، خطوط سند، هزینه‌ها و تسویه.
- سورتینگ Batch، Yield، ضایعات و تراز جرمی.
- انبار، Ledger موجودی، FIFO/میانگین موزون و جلوگیری از موجودی منفی.
- گردش دوطرفه سبد، شراکت و تسهیم.
- حساب بانکی، تراکنش، انتقال OP08 و مغایرت‌گیری.
- چرخه چک دریافتی/پرداختی و سررسید.
- حسابداری دوطرفه عملیاتی، Posting Rules، دفتر کل/معین، تراز و سود و زیان.
- Import/Export واقعی Excel/CSV با Preview، Mapping، Duplicate، Staging، Commit و Rollback.
- نمایشگر دوم، گزارش‌ساز، نمودارهای تحلیلی نهایی و چاپ فاکتور.
- ماتریس دسترسی کامل و تست امنیت مستقل.
- آزمون نصب و اجرای واقعی روی Windows 8.1 Update x64.

## Excelهای منبع
ممیزی ساختاری فایل‌های جدید و بسته Mazandasht_System انجام شده و در docs/WORKBOOK_AUDIT_2026-11-29.md ثبت شده است: نقش Workbookها، Sheetها، ستون‌های اصلی، لینک‌های خارجی، تعارض کدها، ردیف‌های تکراری/متداخل و خطاهای فرمول شناسایی شده‌اند. هنوز تطبیق نهایی تک‌تک ردیف‌ها، اصلاح تاریخ‌ها، تأیید منابع جایگزین و مهاجرت داده به دیتابیس انجام نشده است. فایل‌های واقعی و اطلاعات شخصی به Git وارد نشده‌اند.

## طراحی میز کار و TV Wall
طرح مصوب معماری سه محیط User Workspace، Management Cockpit و TV Wall در docs/DASHBOARD_TV_WALL_DESIGN_BRIEF.md و docs/EXECUTIVE_COMMAND_CENTER_SPEC_FA.md ثبت شده است. Widget Designer بومی WPF در شاخه توسعه پیاده‌سازی اولیه شده است؛ HTML/JS آزاد عمداً در هدف Windows 8.1 اجرا نمی‌شود.

## Executive Command Center — شاخه توسعه
Branch: feature/executive-command-center

### تصمیمات مصوب
Executive Dark، دو نمایشگر، Grid + Pixel، چرخش 10 ثانیه، پروفایل عمومی/محرمانه، Windows 8.1 native WPF، Threshold Approval، نقش معاون با نقش‌های آماده، احراز هویت نامتقارن و Providerهای NerkhAra/Frankfurter/Tabloo/Custom.

### پیاده‌سازی افزوده‌شده در این شاخه
- TVWallWindow مستقل WPF و فقط‌خواندنی.
- تشخیص نمایشگر ثانویه با Windows Forms Screen API، بازشدن خودکار TV Wall در صورت اتصال نمایشگر دوم، Preview تک‌نمایشگر و مدیریت قطع/اتصال مجدد نمایشگر.
- صفحات 9گانه مصوب؛ فقط صفحه عملیات از شاخص‌های موجود DB استفاده می‌کند؛ صفحات فاقد موتور عملیاتی به‌صراحت وضعیت عدم اتصال را نمایش می‌دهند.
- پروفایل PUBLIC پیش‌فرض و پروفایل MANAGEMENT با محدودیت نقش مدیر.
- تنظیمات ذخیره‌شونده صفحات، زمان چرخش و Providerها.
- خواندن اختیاری NerkhAra، Tabloo و Frankfurter v2 و Cache محلی.
- Adapter اولیه Custom HTTPS JSON با مسیرهای قیمت/زمان؛ بدون پشتیبانی از API Key/Headers.
- Widget Designer بومی WPF با Canvas، Grid + Pixel، Snap، Zoom، Drag/Resize، Properties، Duplicate/Delete و Undo/Redo.
- کتابخانه پیشرفته: KPI، نمودار خطی، ستونی، حلقوی و جدول تحلیلی فقط‌خواندنی؛ همه از Queryهای واقعی SQLite تغذیه می‌شوند. جدول دارای مشخصات طرف‌حساب فقط در MANAGEMENT مجاز است.
- مدیریت لایه‌ها: جلو/عقب، بالاترین/پایین‌ترین، گروه‌بندی چندانتخابی، حرکت اتمیک گروه، قفل و پنهان‌سازی.
- قالب‌های آماده عملیاتی، مدیریتی و TV Wall؛ فقط Draft را جایگزین می‌کنند و داده/نسخه منتشرشده را دست‌نخورده نگه می‌دارند.
- پیش‌نمایش هندسی 1920×1080، 2560×1440 و 3840×2160 با حفظ نسبت تصویر؛ شبیه‌سازی DPI واقعی محسوب نمی‌شود.
- اصلاح محاسبه Resize با تجمع رویدادهای incremental، رعایت گام Grid در بازه 1 تا 512 و کنترل هدف قبل از Save Draft.
- JSON Layout Schema 2 با ارتقای غیرمخرب Schema 1 و فیلدهای GroupId/IsLocked/IsVisible.
- کنترل مجوز خواندن Layout محرمانه در Service و سیاست مشترک نقش‌های ADMIN/DEVELOPER/MANAGER برای ورود، ذخیره و انتشار.
- پیش‌نمایش طراحی بدون بارگذاری داده عملیاتی.
- ذخیره Draft و Publish نسخه‌دار در SQLite، تاریخچه Snapshot و بازیابی نسخه قبلی به Draft.
- اتصال TV Wall به Layout منتشرشده با Renderer فقط‌خواندنی.
- کنترل‌های گردکردن وزن خالص قبض باسکول: None/DecimalPlaces/Step و جهت Nearest/Up/Down؛ وزن خام و نهایی و Snapshot سیاست هر قبض در جدول افزایشی WeighTicketRounding نگهداری می‌شود. پیش‌فرض بدون گردکردن است.
- هسته محاسبات فاکتور خرید در PurchaseInvoiceMath: وزن خالص نهایی × نرخ خرید، تخفیف، کرایه، کمیسیون، هزینه جانبی، مبلغ توافقی مستقل و اختلاف توافق با محاسبه؛ گردکردن پول فقط در سطح مبلغ نهایی به ریال صحیح.
- تصمیم‌نامه مدل فاکتور/رسید و نیازمندی‌های Posting در docs/PURCHASE_INVOICE_AND_RECEIPTS_PLAN_FA.md.
- کاتالوگ واقعی فعلی: KPIهای باسکول/عملیات و نرخ‌های Cache بازار؛ صفحات فاقد Ledger همچنان بدون Widget عملیاتی می‌مانند.
- تغییر پالت اصلی به Executive Dark و دکمه ورود به TV Wall.

### هنوز پیاده‌سازی نشده یا نیازمند تکمیل
- آزمون DPI ترکیبی/Per-monitor و رزولوشن‌های مختلف روی Windows 8.1 واقعی.
- UI/DB/Service کامل فاکتور خرید، اتصال قبض‌ها به ردیف‌های فاکتور، رسیدهای پرداخت و تخصیص رسیدها هنوز پیاده‌سازی نشده است؛ صفحه خرید فعلاً ComingSoon است. فقط هسته محاسبات دامنه آماده است.
- دفتر حساب اشخاص، Bank Accounts، Payment Receipt Allocations، Journal Entries و Inventory Movements هنوز وجود ندارند؛ هیچ مانده یا Posting قطعی مالی/انباری تولید نمی‌شود.
- نمودارهای تحلیلی مالی/انبار/سورتینگ و سایر صفحات هنوز به Ledgerهای عملیاتی متصل نیستند.
- موتور خرید/فروش، Sorting, Inventory, Basket, Cheque, Banking و Accounting Posting.
- Threshold Approval Engine و ماتریس کامل نقش/تأیید.
- Developer RSA challenge-response و فرآیند Recovery/Export امن کلید خصوصی.
- Secret Store برای API Keyهای اختصاصی.
- اعتبارسنجی DNS/SSRF مستقل و تست امنیتی تخصصی Custom Provider.
- آزمون نصب/اجرا روی Windows 8.1 واقعی، دو مانیتور و DPI ترکیبی.

### شواهد Build و Test
- GitHub Actions Run #192: PASS روی Windows Server 2022، commit 2494e69b6f2deb6b63ddfcd71887b7165287513e.
- Restore: PASS.
- تست‌های خودکار دامنه: 52/52 PASS، صفر شکست و صفر Skip؛ شامل Layout، Geometry، Resize، Permission، Weight Rounding و Purchase Invoice Math.
- Build دسکتاپ WPF x64: PASS؛ صفر هشدار و صفر خطای کامپایل.
- Artifact: mazandasht-foundation-win-x64، ID=15425049170، اندازه 2,347,389 bytes.
- SHA-256 فایل ZIP Artifact: e89f4333548f34cc4057eb9216ff4d8f0616f9426458574e8aa822844d233928.
- اعتبار Artifact تا 2026-12-14 21:46 UTC.
- این شواهد Build روی Windows Server 2022 هستند؛ آزمون نصب/اجرای Windows 8.1 واقعی، دو مانیتور فیزیکی و DPI ترکیبی هنوز انجام نشده است.

## هشدار استفاده
این نسخه Foundation Alpha برای ارزیابی نصب، ورود، اطلاعات پایه، باسکول اولیه، Backup، Restore و Reset است؛ برای عملیات مالی/بازرگانی واقعی استفاده نشود. تأیید سند در این نسخه فقط وضعیت را تغییر می‌دهد و Posting ایجاد نمی‌کند.
