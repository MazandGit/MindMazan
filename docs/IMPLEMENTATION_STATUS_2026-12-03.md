# وضعیت اجرایی MindMazan — فاز عملیات، تسویه و حسابداری

تاریخ: ۱۴۰۵/۰۹/۱۲
مخزن خصوصی: MazandGit/MindMazan
شاخه: feature/executive-tvwall-weighbridge-workforce-invoices
PR: #3 (Draft؛ ادغام‌نشده)

## پلتفرم
- WPF Native، C# 7.3، .NET Framework 4.8، SQLite x64.
- Windows 8.1 Update x64 حداقل سیستم هدف است.
- عملیات روزمره باید آفلاین باشد.
- Migrationهای 0001 تا 0004 موجودند؛ هیچ Migration منتشرشده‌ای در این تغییر ویرایش نشده است.
- هیچ ردیف عملیاتی یا اطلاعات واقعی اشخاص/بانک در Git/Seed قرار نگرفته است.

## کارهای موجود در شاخه قبل از این تغییر
- MigrationRunner، Backup قبل از تغییر Schema، SHA-256، integrity_check، foreign_key_check، و Rollback مدیرمحور.
- WeighbridgeRuntime و SerialPort adapter با reconnect، Manual fallback، Direct/Indirect و ثبت REVIEW.
- Workforce روزانه با حضور گروهی، تخصیص تناژ و تسهیم سربار بر اساس TONNAGE/WORK_HOURS/PERSON_HOURS/EQUAL_SHARE.
- فاکتور خرید اولیه از قبض‌های ورودی تأییدشده همان طرف حساب.
- فاکتور فروش اولیه از یک قبض خروج تأییدشده و فاکتور نشده؛ جداسازی DeclaredNet و SystemNet؛ Treatment هزینه COMPANY_PAID و DEDUCT_FROM_PROCEEDS.
- Expense/Cheque primitives، ChartOfAccounts، Posting Rules، Journal و General Ledger پایه.
- CI قبلی روی Windows runner موفق بوده است.

## تغییرات این Commit
1. تنظیم پیش‌فرض Serial از روی عکس واقعی K.T.E.Co TETA 10-A: 2400 baud، None parity، 8 data bits، 1 stop bit؛ اتصال همچنان Disabled تا تست پروتکل.
2. توضیح صریح Yaohua به‌عنوان نام قالب انتخاب‌شده روی نمایشگر، نه تضمین پروتکل کامل.
3. اصلاح InvoiceMath.CompareSaleSettlement: محاسبه کمیسیون و SystemCalculatedNet بر مبنای SystemCalculatedGross، نه مبلغ اعلامی. مبلغ اعلامی همچنان مستقل و مبنای سند مالی/مغایرت است.
4. به‌روزرسانی تست برای کنترل اختلاف صافی اعلامی با محاسبه سیستم.
5. مستند صفحه‌به‌صفحه شامل فرم‌ها، فیلدها، کنترل‌ها، قواعد و معیار پذیرش.
6. مستند مستقل پرداخت چندبه‌چند، رسیدها، چک، هزینه و Posting چندخطی.
7. مستند پروفایل سریال TETA 10-A و مراحل تأیید سخت‌افزار.
8. نقش Agent تخصصی Accounting/Settlement/Multi-line Posting.
9. هشت پیش‌نمایش تصویری SVG برای صفحات باسکول مستقیم/غیرمستقیم، کارکرد، خرید/تسویه، فروش/مغایرت، چک/هزینه، دفتر کل چندخطی و Migration.

## وضعیت صادقانه تکمیل قابلیت‌ها
- پرداخت چندبه‌چند: جدول‌های پایه PaymentTransactions و InvoicePaymentAllocations در Schema وجود دارند؛ رابط تخصیص داخل فاکتور و سرویس کامل کنترل سقف تخصیص هنوز کامل نیست.
- رسید تسویه: مشخصات و متن‌های پایه تدوین شده؛ موتور Snapshot/چاپ نهایی هنوز پیاده‌سازی نشده است.
- Posting چندخطی: جدول PostingRuleLines از چند خط پشتیبانی می‌کند، ولی Rule Designer فعلی دوخطی ساده است؛ UI چندخطی و Ruleهای مالیاتی/امانی/چک باید تکمیل شوند.
- هزینه عملیاتی: ExpenseDocument و ExpenseLines و اتصال SourceSaleInvoice موجودند؛ اتصال کامل تمام انواع هزینه به مراکز هزینه، Ruleهای چندخطی و دفتر کل هنوز نیازمند تکمیل/تأیید است.
- کارکرد انفرادی و Payroll کامل نیست.
- UIهای عملیاتی هنوز به‌صورت Window مستقل باز می‌شوند؛ الزام مالک برای نمایش صفحات داخل میزکار اصلی باید در refactor بعدی اجرا شود. فقط Quick Add کوچک و نمایشگر دوم مجاز به پنجره مستقل‌اند.
- TETA 10-A: تنظیمات سریال از عکس خوانده شده؛ نوع سوکت، کابل، COM و نمونه داده خام نامعلوم است. Adapter روی دستگاه واقعی آزمایش نشده.
- Screenshotهای افزوده‌شده Concept Preview هستند، نه تصویر اجرای واقعی WPF.
- نصب و اجرای واقعی روی Windows 8.1 Update x64 انجام نشده است.

## تست
این Commit باید در GitHub Actions روی Windows runner دوباره Restore/Test/Build شود. نتیجه Build runner، تست فیزیکی باسکول یا Windows 8.1 واقعی را اثبات نمی‌کند.

## ایمنی عملیاتی
- هیچ Migration روی دیتابیس واقعی مالک اجرا نشده است.
- تا تکمیل Payment allocation، رسید، Ruleهای چندخطی و تطبیق حسابدار، از این شاخه برای بستن حساب واقعی/صدور رسید قطعی استفاده نشود.
- برای تست باسکول، ابتدا Live Monitor و ثبت Raw Payload؛ سپس تأیید Parser و تطبیق وزن واقعی؛ بعد فعال‌سازی ثبت قبض.
