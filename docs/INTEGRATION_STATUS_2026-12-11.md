# وضعیت ادغام شاخه‌ها و آزمون Windows 8.1

تاریخ بررسی: 2026-12-11 (UTC)

## کار انجام‌شده روی شاخهٔ کاری فعلی

- سه شاخهٔ بدون تعارض ادغام شدند: `docs/user-audit-and-delivery-roadmap`، `feature/receipt-print-and-dispatch` و `feature/weigh-money`.
- شکست CI در PRهای 7، 8 و 9 ناشی از کد تست/Build نبود: تست دامنه و Build دسکتاپ هر سه موفق بودند؛ فقط مرحلهٔ بارگذاری Artifact به‌علت پرشدن سهمیهٔ ذخیره‌سازی GitHub شکست خورد.
- در `.github/workflows/build-windows.yml` بارگذاری خروجی معمول Build حذف شد و به‌جای آن وجود فایل EXE و SHA-256 آن بررسی می‌شود. این workflow دیگر به سهمیهٔ Artifact وابسته نیست.
- یک آزمون SQLite همراه شاخهٔ `feature/weigh-money` با موفقیت اجرا شد.

## ادغام‌های متوقف‌شده

یازده PR باز در مخزن دیده شد. ادغام گروه‌های بزرگ‌تر بدون بازبینی دستی ایمن نیست: شبیه‌سازی ادغام روی شاخهٔ کاری نشان داد شاخه‌های `feature/executive-command-center`، `release/mindmazand-windows81`، `fix/windows81-login-dashboard`، `feature/desktop-ledger-workspace`، `feature/executive-tvwall-weighbridge-workforce-invoices`، `feature/settlement-multiline-teta10a-preview` و `feature/workspace-settlement-ledger-phase3` در ترکیب با تغییرات ادغام‌شده روی فایل‌های مشترک برنامه تعارض دارند؛ از جمله `MainWindow.xaml`, `MainWindow.xaml.cs`, `Database.cs` و فایل‌های UI وزن‌ومالی. این تعارض‌ها به مدل داده، گردش کار و UI مربوط‌اند و به‌صورت خودکار حل نشده‌اند.

PRهای متناظر با این شاخه‌ها در GitHub دست‌نخورده باقی مانده‌اند. برای ادغام آن‌ها باید یک ترتیب/معماری مرجع انتخاب و هر تعارض کد همراه با Build و تست کامل بازبینی شود.

## وضعیت بسته و آزمون سیستم‌عامل

- محیط کاری فعلی ابزار .NET SDK، ویندوز یا Inno Setup ندارد؛ Build WPF، ساخت Installer و اجرای آن در این محیط انجام نشده است.
- GitHub Actions اجرای واقعی روی Windows 8.1 را انجام نمی‌دهد. اجرای موفق Windows Server 2022 یا ساخت Installer به‌تنهایی مدرک سازگاری زمان اجرا در Windows 8.1 نیست.
- آزمون نصب، راه‌اندازی اولین اجرا، ایجاد دیتابیس/پشتیبان و حذف برنامه باید روی Windows 8.1 Update x64 واقعی یا self-hosted runner برچسب‌خورده و تعاملی ثبت شود.
- در زمان بررسی، مخزن 237 Artifact فعال/منقضی‌شده گزارش می‌کرد و دست‌کم چندین Artifact نصب‌کنندهٔ تکراری حدود 123 MB بودند. GitHub در آپلودهای اخیر صریحاً خطای quota داده است؛ Artifactها حذف نشده‌اند. برای ساخت Artifact جدید باید سهمیه پاک شود یا پس از تأیید آزمون، Installer به‌عنوان دارایی GitHub Release منتشر شود.

## نتیجه

این شاخه شامل سه ادغام کم‌تعارض و اصلاح CI است؛ هنوز «تمام شاخه‌ها ادغام شده‌اند»، «Installer تازه منتشر شده» یا «روی Windows 8.1 تست شده» قابل ادعا نیست. مرحلهٔ بعدی پس از فراهم‌شدن runner، اجرای بستهٔ نهایی و ثبت نتیجهٔ آزمون واقعی است.
