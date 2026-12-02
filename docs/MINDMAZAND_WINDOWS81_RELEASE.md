# MindMazand — Windows 8.1 x64 Offline Release

## تصمیم معماری
این شاخه از WPF Native + C# 7.3 + .NET Framework 4.8 + SQLite x64 استفاده می‌کند.
Tauri 2 + WebView2 انتخاب نشده است؛ مستندات Microsoft، WebView2 را روی نسخه‌های پشتیبانی‌شده Windows 10/11 تعریف می‌کنند و Windows 8.1 از پشتیبانی خارج است. آخرین Microsoft Edge سازگار با Windows 8.1 نسخه 109 بود و پس از پایان پشتیبانی سیستم‌عامل، به‌روزرسانی امنیتی پایدار دریافت نمی‌کند.

## هویت محصول
- Product name: MindMazand
- Executable: MindMazand.exe
- Installer: MindMazand-Setup-<version>-Windows81-x64.exe
- Default company profile: مازندشت
- Company name, legal name, activity, registration identifiers, contact details, manager and logo are editable from Settings > Company Profile.
- Legacy local data directory remains `%LocalAppData%\\Mazandasht` for compatibility.

## محتویات آفلاین
- WPF application and .NET Framework dependencies
- System.Data.SQLite x64 managed/native components
- Vazirmatn Regular/Medium/SemiBold/Bold font resources, fetched from pinned v33.003 with Git blob SHA-1 verification
- SIL Open Font License 1.1
- .NET Framework 4.8 offline installer
- blank CSV import templates and Persian installation guide
- NSIS 3.12.0 uninstaller and Start Menu shortcut

## ساخت محلی
1. Windows 10/11 یا Windows Server برای محیط Build استفاده کن.
2. .NET SDK 8، Git و NSIS 3.12.0 6 را نصب کن.
3. `installer/build.ps1 -AppVersion 0.2.0` را اجرا کن.
4. اسکریپت فونت‌ها و آیکون را تولید، .NET Framework Offline Installer را با SHA-256 و Authenticode اعتبارسنجی، تست‌ها را اجرا، برنامه x64 را Build و Setup را کامپایل می‌کند.
5. خروجی در `installer/Output` قرار می‌گیرد.

## GitHub Actions
Workflow: `.github/workflows/package-mindmazand-windows81.yml`.
Artifact شامل Setup مستقل و ZIP آفلاین به‌همراه راهنمای فارسی و SHA-256 است. CI روی Windows Server 2022 به‌تنهایی اثبات نصب روی Windows 8.1 نیست.

## Gate پذیرش میدانی
- نصب روی Windows 8.1 Update x64 تمیز و بدون اینترنت
- بررسی نصب .NET Framework 4.8 Offline
- اجرای برنامه و بارگذاری SQLite.Interop.dll x64
- کنترل فارسی، فونت محلی، رزولوشن 1366x768 و 1920x1080 و DPI
- کنترل Backup/Restore و حفظ پروفایل شرکت/لوگو
- کنترل چاپگر و نمایشگر دوم و مدل واقعی باسکول
- اطمینان از اینکه Uninstall دیتابیس و Backup را حذف نمی‌کند
- ثبت OS build، SHA-256، نتیجه تست‌ها و اپراتور

## هشدار امنیتی
Windows 8.1 از ۱۰ ژانویه ۲۰۲۳ پشتیبانی امنیتی Microsoft را دریافت نمی‌کند. این بسته فقط سازگاری برنامه را هدف می‌گیرد و پشتیبانی امنیتی سیستم‌عامل را بازنمی‌گرداند. دستگاه عملیاتی را از اینترنت عمومی جدا یا محدود و Backupهای مستقل و آزموده نگهداری کنید.


## Installer License
NSIS 3.12.0 is used with zlib compression only. The installer does not use the LZMA module. NSIS COPYING is included in the release bundle. Inno Setup is not used for commercial release because current Inno Setup terms request a commercial license from commercial users.
