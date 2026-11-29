# معماری فنی

## سبک
Modular Monolith با لایه‌های Presentation (WPF/MVVM)، Application (Use Cases)، Domain (قواعد پایدار) و Infrastructure (SQLite، فایل، چاپ، Import/Export). از Microservice، سرویس ابری اجباری و معماری پیچیده غیرضروری اجتناب شود.

## پشته هدف
- Windows 8.1 Update x64
- .NET Framework 4.8 و C# 7.3
- WPF
- SQLite با Foreign Keys و WAL
- NuGet dependencies نسخه‌قفل‌شده
- Build در Windows runner و تست روی سیستم هدف

## ماژول‌ها
Identity, MasterData, Weighbridge, Purchasing, Sales, Sorting, Inventory, BasketCustody, Partnership, Expenses, Banking, Cheques, Settlement, Accounting, Reporting, ImportExport, Backup, Audit, Settings.

## قواعد وابستگی
- MasterData و Identity از ماژول‌های دیگر مستقل‌اند.
- اسناد عملیاتی به MasterData ارجاع می‌دهند.
- عملیات قطعی از طریق Posting Service به Inventory Ledger و Accounting Journal متصل می‌شود.
- Banking و Cheques فقط از طریق تراکنش‌های ثبت‌شده و سند منبع اثر حسابداری ایجاد می‌کنند.
- گزارش‌ها فقط Read Model/Query هستند و نباید منطق ثبت را تغییر دهند.
- Import ابتدا Staging است؛ سپس Use Caseهای واقعی را فراخوانی می‌کند.

## تراکنش و تکرارپذیری
تأیید سند، درج PostedDocument، ایجاد StockMovements و JournalEntries باید در یک تراکنش واحد انجام شود. Unique SourceDocumentId و IdempotencyKey مانع اثر تکراری می‌شوند. شکست هر بخش کل تراکنش را Rollback می‌کند.

## نمایشگر دوم
پنجره WPF مستقل با انتخاب Screen از System.Windows.Forms.Screen؛ فقط Queryهای Read-only؛ اتصال/قطع مانیتور بدون توقف پنجره اصلی.

## سازگاری
هر Package باید Target Framework، نسخه، معماری CPU، پشتیبانی Windows 8.1، نیاز Runtime و روش بسته‌بندی آفلاین داشته باشد. از APIهای فقط Windows 10/11 و WebView2 اجباری اجتناب شود.
