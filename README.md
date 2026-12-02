# MindMazand

MindMazand نرم‌افزار دسکتاپ مدیریت عملیات، سورتینگ، خرید، فروش و امور مالی است. نام شرکت استفاده‌کننده و هویت چاپی آن از پروفایل شرکت درون نرم‌افزار تنظیم می‌شود؛ پروفایل پیش‌فرض نصب «مازندشت» است.

## وضعیت فعلی
**0.2.0-mindmazand-foundation — نسخه توسعه‌ای زیرساخت و انتشار Windows 8.1**

در این نسخه پوسته WPF فارسی RTL، ورود مدیر، مدیریت اولیه کاربران و کلید خصوصی، اطلاعات پایه، تعریف سریع شخص/محصول، ثبت قبض باسکول، صف تأیید مدیر، Backup و پاکسازی کنترل‌شده دیتابیس پیاده‌سازی شده است.

خرید، فروش، سورتینگ، انبار، سبد، بانک، چک، تسویه، حسابداری دوطرفه و Import/Export کامل هنوز ساخته نشده‌اند. تا تکمیل آن‌ها از این نسخه برای ثبت عملیات واقعی استفاده نکنید.

## هویت محصول و شرکت
- نام ثابت محصول: MindMazand
- نام شرکت پیش‌فرض: مازندشت (قابل ویرایش از پروفایل شرکت)
- نام حقوقی، شناسه‌ها، لوگو، نشانی، تلفن، مدیر و اطلاعات سربرگ داده‌های قابل تنظیم هستند.
- مسیر داده قدیمی `%LocalAppData%\\Mazandasht` برای حفظ سازگاری و دسترسی به دیتابیس‌های قبلی عمداً حفظ شده است.

## فناوری
- WPF / C# 7.3 / .NET Framework 4.8
- SQLite محلی
- MVVM-oriented modular desktop architecture
- Windows x64
- آفلاین برای عملیات روزمره

## Build و Test
    dotnet restore Mazandasht.sln
    dotnet test tests/Mazandasht.Core.Tests/Mazandasht.Core.Tests.csproj -c Release
    dotnet build src/Mazandasht.Desktop/Mazandasht.Desktop.csproj -c Release -p:PlatformTarget=x64

GitHub Actions روی Windows Server 2022، 22 تست دامنه را PASS کرده و WPF x64 را Build کرده است. این نتیجه تست Windows 8.1 واقعی نیست.

## Windows 8.1 Offline Installer
- شاخه انتشار: `release/mindmazand-windows81`
- Workflow: `Package MindMazand Windows 8.1 x64 Offline Installer`
- خروجی: `MindMazand-Setup-<version>-Windows81-x64.exe` به‌همراه ZIP راهنمای نصب و SHA-256.
- نصب‌کننده NSIS با رابط فارسی، .NET Framework 4.8 Offline Runtime را در خود دارد؛ عملیات روزمره برنامه به اینترنت وابسته نیست.
- موفقیت CI روی Windows Server جدیدتر به‌تنهایی اثبات اجرای واقعی روی Windows 8.1 نیست؛ Gate آزمون میدانی در `docs/RELEASE_WINDOWS81.md` تعریف شده است.

## مستندات اصلی
- MASTER_PROMPT_FA.md — دستور مادر
- AGENTS.md — قوانین ایجنت‌ها
- docs/ — معماری، نیازمندی‌ها، گردش عملیات، فرهنگ داده و تست
- prompts/agents/ — نقش‌های تخصصی
- installer/ — اسکریپت نصب Foundation Alpha
- templates/ — قالب‌های خالی CSV

## داده و امنیت
هیچ داده عملیاتی واقعی در Seed قرار نگرفته است. فایل‌های Excel واقعی، رمزها، کلیدهای خصوصی و دیتابیس عملیاتی نباید وارد Git شوند.


## Executive Command Center — implementation branch
The branch `feature/executive-command-center` introduces the approved native-WPF dual-display foundation:
- Independent read-only TV Wall window with 10-second default rotation.
- Automatic secondary-screen detection, auto-open on the second display, hot-plug fallback and single-screen preview.
- PUBLIC and manager-gated MANAGEMENT display profiles.
- Persisted page/provider settings and versioned widget layouts in local SQLite.
- Native WPF Widget Designer: Grid + Pixel canvas, drag/resize, precise properties, snapping, overlap validation, undo/redo, preview, draft/publish and previous-version restore.
- Initial live widget catalog for real weighbridge/operations aggregates and cached market quotes; other operational pages remain explicitly unavailable until their Ledgers exist.
- Optional NerkhAra, Tabloo and Frankfurter v2 readers with local quote cache, source/fetch timestamps and explicit IRT/IRR units.
- Anonymous HTTPS JSON custom-provider adapter with TLS 1.2, bounded responses and private/reserved destination checks.

This is an incremental development build, not a completed production dashboard. The initial widget designer is implemented on this branch. Mixed-DPI Windows 8.1 hardware acceptance, full operational Ledger pages, custom API secret vault, developer asymmetric key recovery and threshold approval engine remain pending. Do not treat unimplemented pages as operational financial reports.
