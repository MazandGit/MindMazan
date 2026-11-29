# Build و انتشار Windows 8.1 x64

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
