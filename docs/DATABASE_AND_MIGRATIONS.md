# پایگاه داده و Migration

## فناوری و قواعد پایه
- SQLite محلی، مناسب WPF / .NET Framework 4.8 و Windows 8.1 x64.
- PRAGMA foreign_keys=ON، busy_timeout، WAL و synchronous=FULL در اتصال/راه‌اندازی.
- Migration افزایشی، نسخه‌دار، EmbeddedResource و immutable است.
- هر Migration در یک تراکنش مستقل اجرا می‌شود؛ خطا باعث Rollback همان Migration می‌شود.
- دیتابیس موجود پیش از هر Migration در %LOCALAPPDATA%/Mazandasht/MigrationBackups با SQLite Online Backup و SHA-256 ذخیره می‌شود.
- دیتابیس تازه و خالی برای Migration شماره ۱ Backup غیرضروری نمی‌سازد.
- بعد از هر Migration، PRAGMA foreign_key_check اجرا می‌شود.
- جدول SchemaMigrations نسخه، نام، زمان و SHA-256 اسکریپت را نگه می‌دارد.
- تغییر اسکریپت Migration منتشرشده مجاز نیست؛ تغییر بعدی باید با شماره جدید ارائه شود.

## نسخه‌های فعلی
| نسخه | فایل | محدوده |
|---:|---|---|
| 0001 | 0001_foundation.sql | ساختار Foundation فعلی و SchemaMigrations؛ سازگار با دیتابیس‌های قبلی به‌واسطه CREATE IF NOT EXISTS |
| 0002 | 0002_weighbridge_workforce_tvwall.sql | قرائت‌ها و عملیات باسکول، کارکرد روزانه، گروه کاری، سربار، TV Wall و Provider |
| 0003 | 0003_invoice_sorting_cheques.sql | فاکتور خرید/فروش، گرید، سورتینگ، پرداخت، تخصیص پرداخت و چرخه چک |
| 0004 | 0004_accounting_posting.sql | کدینگ حساب، Posting Rules، دفتر روزنامه/کل، حساب بانکی، هزینه و منبع قبض خرید |

## مسیر اجرای برنامه
App.OnStartup → Database.Initialize → MigrationRunner.ApplyPending → Database.SeedCatalogs → Admin/Login

Database.Initialize ابتدا وجود نشانگر Rollback را کنترل می‌کند، سپس WAL را فعال می‌کند، Migrationها را اعمال می‌کند و در پایان فقط Master Dataهای عمومی را Seed می‌کند. هیچ فاکتور، قبض، مانده، چک یا تراکنش عملیاتی Seed نمی‌شود.

## Backup و Rollback
- پیش از هر Migration روی دیتابیس دارای جدول، یک Backup جداگانه با نام pre_migration_vNNNN_*.db ساخته می‌شود.
- فایل .sha256 کنار Backup، Hash همان نسخه را نگه می‌دارد.
- Backupهای Migration از Retention عادی حذف نمی‌شوند.
- در صورت خطای SQL، تراکنش همان Migration Rollback می‌شود و Backup باقی می‌ماند.
- MigrationRunner.RollbackLastMigration فقط برای Administrator است؛ ابتدا Backup ایمنی از دیتابیس جاری می‌گیرد، Hash و integrity نسخه پیش از Migration را بررسی می‌کند و سپس فایل را جایگزین می‌کند.
- پس از Rollback دستی، فایل .rollback-required کنار دیتابیس ایجاد می‌شود تا Binary جدید همان Migration را بلافاصله دوباره اجرا نکند. برای ادامه کار باید نسخه قبلی برنامه که با Schema بازیابی‌شده سازگار است اجرا شود. نشانگر را فقط پس از بررسی سازگاری و تصمیم مدیر حذف کنید.
- Restore عمومی Backup همچنان از BackupService.RestoreBackup استفاده می‌کند و مسیر مستقل خود را دارد.

## قواعد داده و حسابداری
- کد یکتا پس از استفاده تغییر نمی‌کند؛ نام نمایشی قابل ویرایش است.
- Master Data استفاده‌شده Soft Disable می‌شود.
- اسناد قطعی immutable هستند؛ اصلاح با سند اصلاحی/برگشت و Audit انجام می‌شود.
- REVIEW هیچ اثر قطعی مالی یا انباری ندارد.
- پول در دیتابیس Int64 ریال؛ محاسبات میانی decimal؛ تومان فقط لایه نمایش.
- هیچ مانده‌ای بدون Ledger منبع حقیقت نیست.
- Migration 0004 عمداً Chart of Accounts و Posting Rule فعال Seed نمی‌کند؛ کدینگ واقعی و قواعد فروش امانی/قطعی باید توسط مالک و حسابدار تعریف و تصویب شوند.

## تست‌های Migration
- دیتابیس تازه: اعمال نسخه‌های ۱ تا ۴، چهار ردیف SchemaMigrations و اجرای مجدد بدون اعمال تکراری.
- دیتابیس Legacy: حفظ جدول/داده قبلی و ساخت Backup قبل از Migration پایه.
- Integrity Check و Foreign Key Check بعد از اعمال.
- Rollback دستی فقط با Backup نسخه دقیق و اجرای نسخه نرم‌افزاری سازگار.

## پیش‌نیاز انتشار عملیاتی
1. اجرای CI ویندوزی و تست Migration روی نسخه کپی‌شده از دیتابیس واقعی.
2. تهیه Backup خارج از دستگاه و آزمون Restore.
3. بازبینی کدینگ حساب‌ها و Posting Ruleها توسط حسابدار.
4. آزمون Windows 8.1 Update x64 واقعی؛ CI Windows Server جایگزین این آزمون نیست.
