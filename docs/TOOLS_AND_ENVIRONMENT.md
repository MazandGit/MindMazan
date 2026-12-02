# ابزارها و محیط توسعه

## توسعه
- Visual Studio 2019/2022 یا Build Tools با WPF و .NET Framework 4.8 Developer Pack.
- .NET SDK 8 فقط برای اجرای SDK-style build/test در CI؛ Runtime برنامه .NET Framework 4.8 است.
- Git و GitHub برای نسخه‌بندی و Pull Request.
- NuGet برای Restore وابستگی‌های قفل‌شده.
- Inno Setup 6 برای ساخت Installer.
- Windows 8.1 Update x64 واقعی یا VM برای آزمون سازگاری نهایی.

## سیستم هدف
RAM مرجع 4GB؛ SSD توصیه می‌شود؛ نمایشگر 1366×768 یا بالاتر. برای اجرای آفلاین، فایل نصب‌کننده و Runtime موردنیاز باید از قبل در اختیار سیستم باشد.

## ممنوعیت‌ها
- هیچ سرویس آنلاین برای عملیات روزمره اجباری نیست.
- فایل واقعی Excel/CSV و دیتابیس عملیاتی وارد Git نشود.
- از افزونه‌ها و وابستگی‌های غیرضروری، WebView2 اجباری و Runtimeهای ناسازگار Windows 8.1 اجتناب شود.


## انتشار MindMazand برای Windows 8.1
- Desktop UI: WPF Native؛ بدون WebView2.
- Runtime برنامه: .NET Framework 4.8 (آخرین نسخه سازگار .NET Framework برای Windows 8.1؛ خود سیستم‌عامل خارج از پشتیبانی امنیتی Microsoft است).
- SQLite: System.Data.SQLite.Core x64 با native interop در کنار برنامه.
- Installer: NSIS 3.12.0، x64، نصب آفلاین با رابط Farsi و فشرده‌سازی zlib؛ zlib/libpng license برای کاربرد تجاری مجاز است.
- فونت: Vazirmatn TTFهای محلی در Resource اسمبلی؛ مجوز OFL همراه محصول.
- برای توسعه از Windows 10/11 یا Windows Server runner استفاده می‌شود؛ پذیرش نهایی باید روی Windows 8.1 Update x64 واقعی یا VM تمیز انجام شود.

**عدم استفاده از Tauri 2/WebView2:** Microsoft اعلام کرده WebView2 Runtime نسخه 109 آخرین نسخه Windows 8/8.1 است و SDK نسخه‌های بالاتر از 1.0.1519.0 این سیستم‌عامل‌ها را پشتیبانی نمی‌کند. بنابراین Tauri 2 + WebView2 مسیر معتبر و قابل نگهداری برای الزام Windows 8.1 نیست.


## مجوز ابزار بسته‌بندی
Inno Setup در نسخه‌های فعلی برای استفاده تجاری نیازمند خرید مجوز است؛ به‌جای تحمیل هزینه یا استفاده خارج از مجوز، مسیر انتشار به NSIS 3.12.0 تغییر کرده است. NSIS با فشرده‌سازی zlib ساخته می‌شود (نه LZMA/CPL) و متن COPYING آن در بسته مستندات مجوز قرار می‌گیرد.
