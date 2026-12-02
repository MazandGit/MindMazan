# Build و انتشار MindMazand برای Windows 8.1 x64

## هدف سازگاری
Windows 8.1 Update x64؛ RAM مرجع 4GB؛ اجرای آفلاین. پشته هدف .NET Framework 4.8 و WPF x64 است.

## ساخت
- Build باید در Windows runner با Visual Studio Build Tools و .NET Framework 4.8 Developer Pack انجام شود.
- NuGet packages باید نسخه‌قفل‌شده و در Release قابل دریافت/بسته‌بندی آفلاین باشند.
- Platform Target: x64؛ Prefer 32-bit خاموش.
- خروجی Release با تمام native dependencyهای SQLite بسته‌بندی شود.
- تست روی Windows 8.1 واقعی یا VM تمیز ضروری است؛ موفقیت CI جدیدتر به‌تنهایی اثبات سازگاری 8.1 نیست.

## Installer
نسخه نصب نهایی باید شامل برنامه، SQLite native x64، Runtime لازم، دیتابیس خالی/Schema، تعاریف پایه عمومی، Uninstaller، مسیر Backup و راهنمای نصب باشد. هیچ داده عملیاتی نمونه‌ای داخل نصب‌کننده نباشد.

## Gate انتشار
1. Restore موفق
2. Build Release x64 موفق
3. Unit/Integration tests موفق
4. بررسی dependency و مجوزها
5. نصب روی Windows 8.1 Update x64 تمیز
6. اجرای آفلاین و ثبت/تأیید/گزارش/Backup/Restore
7. تست 4GB RAM و رزولوشن‌های هدف
8. تولید SHA-256
9. Release Notes و Known Issues
10. انتشار Installer فقط پس از عبور همه Gateها

## وضعیت فعلی
هیچ Installer یا Release تست‌شده‌ای در این مخزن وجود ندارد. Workflow CI پس از افزوده‌شدن پروژه واقعی می‌تواند Build روی Windows runner را انجام دهد؛ آزمون روی Windows 8.1 باید جداگانه مستند شود.


## تصمیم سازگاری WebView2/Tauri
Microsoft Edge و WebView2 Runtime نسخه 109 را آخرین نسخه سازگار با Windows 8/8.1 اعلام کرده است؛ نسخه‌های بعدی Runtime/SDK این سیستم‌عامل را هدف نمی‌گیرند و WebView2 109 نیز دیگر به‌روزرسانی امنیتی و رفع اشکال دریافت نمی‌کند. به همین دلیل، Tauri 2 + WebView2 برای الزام قطعی Windows 8.1 انتخاب نشده است. WPF Native از WebView2 مستقل است.

## نام محصول و پروفایل شرکت
- Product/App/Setup: MindMazand.
- CompanyProfile پیش‌فرض: مازندشت؛ نام حقوقی، شناسه‌ها، لوگو و تماس‌ها در دیتابیس و از طریق تنظیمات شرکت قابل تغییرند.
- مسیر داده قدیمی `%LocalAppData%\\Mazandasht` حفظ می‌شود تا نصب جدید دیتابیس قبلی را گم نکند.

## بسته آفلاین
- `MindMazand-Setup-<version>-Windows81-x64.exe` شامل برنامه، فونت فارسی محلی، SQLite native x64، فایل‌های راهنما و .NET Framework 4.8 Offline Installer است.
- فایل نصب به‌صورت x64 و با `MinVersion=6.3.9600` کامپایل می‌شود.
- هیچ دیتابیس عملیاتی یا رکورد نمونه واقعی در Installer قرار نمی‌گیرد.
- .NET Framework 4.8 آخرین نسخه .NET Framework قابل نصب روی Windows 8.1 است؛ این موضوع به معنای پشتیبانی امنیتی خود Windows 8.1 نیست.


## بسته‌بندی و مجوز
- Compiler: NSIS 3.12.0.
- Language: Farsi و English؛ زبان فارسی در Setup قابل انتخاب است.
- Compression: zlib؛ از LZMA برای جلوگیری از واردکردن مجوز CPL در ماژول فشرده‌سازی استفاده نمی‌شود.
- Inno Setup استفاده نمی‌شود؛ استفاده تجاری از نسخه‌های فعلی آن نیازمند مجوز تجاری است.
