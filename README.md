# MindMazan

نرم‌افزار دسکتاپ مدیریت سورتینگ و بازرگانی محصولات کشاورزی؛ آفلاین‌محور برای Windows 8.1 Update x64 به بالا.

## فناوری
- WPF Native / C# 7.3 / .NET Framework 4.8
- SQLite محلی x64
- عملیات اصلی بدون نیاز به اینترنت
- APIهای بیرونی اختیاری و دارای Cache؛ اینترنت شرط اجرای عملیات پایه نیست.

## وضعیت
مخزن در حال توسعه است. شاخه فعال فاز عملیات، باسکول، کارکرد، فاکتور، تسویه و حسابداری در Pull Request شماره 4 به‌صورت Draft نگهداری می‌شود.

قابلیت‌های موجود در شاخه شامل Migration/Backup/Rollback، باسکول Direct/Indirect با Serial Adapter قابل پیکربندی، کارکرد روزانه گروهی، فاکتورهای اولیه خرید/فروش، هزینه/چک و دفتر کل پایه است.

**محدودیت‌های مهم:** تخصیص پرداخت داخل فاکتور، رسید چاپی نهایی، Rule Designer چندخطی، Posting کامل رویدادهای چک، UI انفرادی کارکنان، refactor صفحات به میزکار یک‌پنجره‌ای، تست واقعی TETA 10-A و تست Windows 8.1 هنوز کامل نیستند. این شاخه نسخه عملیاتی نهایی نیست.

## مستندات مهم
- `MASTER_PROMPT_FA.md` — دستور مادر پروژه
- `AGENTS.md` — استاندارد توسعه و تقسیم وظایف
- `docs/PAGE_BY_PAGE_IMPLEMENTATION_SPEC_FA.md` — مشخصات صفحه‌به‌صفحه
- `docs/RECEIPTS_SETTLEMENT_AND_MULTILINE_POSTING_FA.md` — پرداخت، رسید و حسابداری چندخطی
- `docs/TETA10A_SERIAL_PROFILE_FA.md` — پروفایل باسکول TETA 10-A
- `docs/IMPLEMENTATION_STATUS_2026-12-03.md` — وضعیت واقعی پیاده‌سازی
- `docs/SCREENSHOT_INDEX_FA.md` — فهرست پیش‌نمایش صفحات
- `assets/screenshots/` — پیش‌نمایش‌های UI (Concept، نه Screenshot اجرای واقعی)
- `prompts/agents/` — نقش‌های تخصصی ایجنت‌ها
- `database/migrations/` — Migrationهای افزایشی و immutable

## Build و Test
```powershell
dotnet restore Mazandasht.sln
dotnet test tests/Mazandasht.Core.Tests/Mazandasht.Core.Tests.csproj -c Release
dotnet build src/Mazandasht.Desktop/Mazandasht.Desktop.csproj -c Release -p:PlatformTarget=x64
```

GitHub Actions روی Windows runner برای Restore، تست هسته دامنه و Build دسکتاپ استفاده می‌شود. CI جایگزین تست نصب و اجرای واقعی Windows 8.1 یا دستگاه باسکول نیست.

## امنیت داده
- داده واقعی اشخاص، بانک و تراکنش در Git یا Seed قرار نمی‌گیرد.
- کلید API و رمز در سورس/لاگ ذخیره نمی‌شود.
- Migration فقط پس از Backup معتبر و تست روی کپی دیتابیس اجرا می‌شود.
- اسناد POSTED immutable هستند؛ اصلاح از مسیر سند اصلاحی/برگشت.
