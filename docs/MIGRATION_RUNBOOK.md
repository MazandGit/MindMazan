# راهنمای اجرایی Migration و Rollback

## محل‌ها
- دیتابیس: %LOCALAPPDATA%\Mazandasht\mazandasht.db
- Backup عادی: %LOCALAPPDATA%\Mazandasht\Backups
- Backup پیش از Migration: %LOCALAPPDATA%\Mazandasht\MigrationBackups
- نشانگر Rollback: کنار دیتابیس با پسوند .rollback-required

## اجرای عادی
1. برنامه را ببندید و از دیتابیس عملیاتی یک Backup خارج از دستگاه تهیه کنید.
2. نسخه جدید را اجرا کنید.
3. در شروع، MigrationRunner نسخه‌های عقب‌مانده را به ترتیب اعمال می‌کند.
4. در صورت خطا، برنامه راه‌اندازی را متوقف می‌کند؛ متن خطا شماره Migration و مسیر Backup را نشان می‌دهد.
5. تا رفع خطا، فایل دیتابیس را دستی ویرایش نکنید.

## Rollback آخرین Migration
1. فقط مدیر اصلی وارد ابزار مدیریت Migration شود.
2. گزینه Rollback آخرین Migration را انتخاب و هشدار را تأیید کند.
3. سیستم از دیتابیس جاری یک Backup ایمنی می‌سازد.
4. فایل پیش از Migration را از نظر SHA-256 و PRAGMA integrity_check بررسی می‌کند.
5. دیتابیس قبلی را جایگزین و فایل .rollback-required را ایجاد می‌کند.
6. برنامه بسته می‌شود. برای کار با دیتابیس بازیابی‌شده باید Binary نسخه قبلی که با آن Schema سازگار است نصب/اجرا شود.
7. نشانگر Rollback را از روی حدس حذف نکنید؛ فقط بعد از بررسی نسخه نرم‌افزار و Schema مجاز است.

## نکات
- Rollback دیتابیس به‌تنهایی، کد برنامه را به نسخه قبلی برنمی‌گرداند.
- Backupهای Migration مشمول Retention عادی نیستند.
- در صورت نبود فایل Backup یا عدم تطابق Hash، Rollback متوقف می‌شود.
- عملیات روی دیتابیس عملیاتی تا اجرای CI و تست Restore روی کپی داده واقعی مجاز نیست.
