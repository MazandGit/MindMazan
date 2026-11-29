# بسته‌بندی نصب مازندشت

این اسکریپت برای ساخت **Foundation Alpha** است، نه نسخه نهایی عملیاتی.

## محتویات
- برنامه WPF x64
- SQLite native dependencies که از NuGet در خروجی Build قرار می‌گیرند
- نصب‌کننده آفلاین رسمی .NET Framework 4.8 از Microsoft
- Shortcut و Uninstaller

## پیش‌نیاز Windows 8.1
- Windows 8.1 Update x64 و بسته‌های سرویس موردنیاز سیستم
- .NET Framework 4.8؛ اگر نصب نباشد، Setup فایل Offline Installer رسمی را اجرا می‌کند.
- نصب‌کننده فقط برای Windows x64 ساخته می‌شود.

## Build
PowerShell را در ریشه مخزن اجرا کنید:
`choco install innosetup --yes`
`powershell -ExecutionPolicy Bypass -File .\installer\build.ps1`

خروجی:
`installer/Output/MAZANDASHT-Setup-0.1.0-foundation-x64.exe`

## محدودیت
این بسته هنوز شامل موتور کامل خرید/فروش، سورتینگ، انبار، سبد، بانک، چک، تسویه، حسابداری و Import/Export نهایی نیست. آن را روی داده واقعی استفاده نکنید. اجرای آن روی Windows 8.1 واقعی باید جداگانه ثبت و تأیید شود.
