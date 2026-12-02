# الحاقیه ممیزی Workbookهای واقعی — ۱۴۰۵/۰۹/۱۲

## ورودی‌های واقعی بررسی‌شده
- Mazandasht_System.zip: دقیقاً ۱۰ Workbook با CRC سالم: INFO، Baskol، Transactions، Sales، Purchases، Expenses، Employees، Baskets، Cheques و Accounting.
- Mazandasht-Setup.zip: ۴۶ فایل و عضو؛ برنامه React/TypeScript، Vite، فایل‌های صفحه، منطق محاسبات/گزارش/بانک/Backup، و سرور محلی Node.js. این بسته نسخه WPF نیست.
- MindMazan_Weighbridge_Workforce_prechange_20261203.zip: نمونه Prototype جداگانه با صفحات Weighbridge، Workforce، PurchaseInvoice، SaleInvoice، Dashboard و لایه محاسبات/گزارش. این بسته مرجع UI/منطق است، نه جایگزین سورس اصلی WPF.

## Workbook و Sheetها
| Workbook | Sheetها | کاربرد داده‌ای |
|---|---|---|
| INFO.xlsx | Home, Company, Params, Groups, MainGroups, SubGroups, WorkGroups, Staff, Accounts, Banks, Cheques, TxnTypes, Ops, Products_Buy, Products_Sell, Baskets, Warehouses, Lists, Help | مرجع مادر شرکت، حساب‌ها، گروه‌ها، عملیات، پارامترها و کاتالوگ‌ها |
| Baskol.xlsx | Baskol, Sync, Help | ردیف‌های توزین ورودی/خروجی؛ سرستون اصلی در ردیف ۷ |
| Transactions.xlsx | Entry, Bank1…Bank10, Summary, Sync, Calc, Help | ورودی تراکنش و تطبیق ۱۰ حساب بانکی |
| Purchases.xlsx | Report, Summary, Sync, Calc, Ledger, Help | گزارش خرید مشتق‌شده از باسکول و تراکنش |
| Sales.xlsx | Report, Sync, Calc, Ledger, Help | گزارش فروش/بارفروش مشتق‌شده از باسکول و تراکنش |
| Expenses.xlsx | Report, Summary, Sync, Calc, Help | طبقه‌بندی و تحلیل هزینه‌ها |
| Employees.xlsx | Wages, Shares, Report, GroupReport, Summary, Sync, Ledger, Help | دستمزد فردی/گروهی و سهم اعضا |
| Baskets.xlsx | Entry, Report, Summary, Sync, Calc, Help | خرید سبد و کارتکس فروشندگان سبد |
| Cheques.xlsx | Issues, Month, Unpaid, Sync, Calc, Help | صدور، سررسید و وضعیت چک‌های پرداختی |
| Accounting.xlsx | Trial, Balance, BalanceClassic, Control, Learn, Sync, Calc, Help | تراز آزمایشی، ترازنامه و کنترل مغایرت |

## سرستون‌های اصلی شناسایی‌شده
### Baskol.xlsx — Baskol (ردیف ۷)
ردیف، تاریخ، ساعت، شماره سند، نوع عملیات، جهت (خودکار)، کد حساب، نام حساب (خودکار)، زیرگروه (اختیاری)، نوع مرکبات، وزن باسکول (kg)، تعداد سبد، وزن خالص (kg)، مبلغ (ریال)، توضیحات.

### Transactions.xlsx — Entry (ردیف ۷)
ردیف، شناسه، تاریخ، ساعت، بانک، نام بانک، کد طرف حساب، نام طرف حساب، نوع طرف حساب، نوع تراکنش، گروه اصلی، زیرگروه، مبلغ واریز (ریال)، مبلغ برداشت (ریال)، موجودی بانک، موجودی سیستم، وضعیت مغایرت، توضیحات و شماره چک/شناسه مرجع. ده شیت Bank1 تا Bank10 گزارش هر حساب را نشان می‌دهند.

### Employees.xlsx
- Wages (ردیف ۷): ردیف، تاریخ، نوع دستمزد، شناسه، کد طرف، نام/گروه، مبلغ کل، جمع ریز سهم‌ها، وضعیت، توضیحات.
- Shares (ردیف ۷): ردیف، شناسه رویداد، کد عضو، نام عضو، مبلغ سهم، توضیحات.
- Report و GroupReport مانده فرد/گروه و ریز سهم‌ها را نشان می‌دهند.

### Baskets.xlsx — Entry (ردیف ۷)
ردیف، تاریخ، ساعت، شماره سند، کد فروشنده، نام فروشنده، نوع سبد، تعداد، فی (ریال)، مبلغ، مانده حساب، توضیحات.

### Cheques.xlsx — Issues (ردیف ۷)
ردیف، شماره چک، تاریخ چک، مبلغ (ریال)، ذی‌نفع، وضعیت، توضیحات. شیت‌های Month و Unpaid گزارش سررسید/وضعیت هستند.

### Purchases / Sales / Expenses
این Workbookها عمدتاً گزارش‌های مشتق‌شده و Ledger هستند؛ نباید خروجی فرمولی آن‌ها دوباره به‌عنوان تراکنش مستقل وارد شود.
- Purchases Report: تاریخ، نوع عملیات، سند، نوع مرکبات، وزن باسکول، سبد، خالص، بدهکار، بستانکار و مانده.
- Sales Report: تاریخ، نوع عملیات، مرجع، توضیحات، وزن خالص، بدهکار، بستانکار و مانده.
- Expenses Report: تاریخ/ساعت، بانک، طرف حساب، نوع تراکنش، واریز/برداشت، خالص تجمعی و توضیحات؛ Summary به تفکیک زیرگروه است.

### Accounting.xlsx
- Trial: حساب، کد/کلید، نوع، جمع بدهکار، جمع بستانکار، مانده و وضعیت.
- Balance: بخش، شرح، کد طبقه، مبلغ، درصد از جمع، دوره قبل و اختلاف.
- BalanceClassic: نمایش کلاسیک دارایی در برابر بدهی و حقوق صاحبان.
- Control: ردیف، نوع مشکل، تاریخ، بانک، طرف، نوع تراکنش و مبلغ.
- Learn: توضیح منطق حسابداری فایل و سناریوها.

## کدها و پارامترهای واقعی منبع
- بانک: BANK01 تا BANK10.
- عملیات باسکول: OP01 تا OP08.
- نوع تراکنش: T01 تا T06.
- گروه/زیرگروه تراکنش: G… و SG….
- گروه کاری: WG….
- کارکنان: E…؛ مشتری: C…؛ فروشنده: SL…؛ تأمین‌کننده: S…؛ سایر حساب: X…؛ دارایی ثابت: F…؛ وام: L…؛ سرمایه: CAP….
- P01 وزن تار پیش‌فرض سبد = ۱٫۵ کیلوگرم.
- P02 درصد افت پیش‌فرض خرید = ۱٪.
این کدها و پارامترها باید در Staging تطبیق و سپس به Code Registry مستقل تبدیل شوند؛ کدهای Foundation مانند BANK001 یا OP09 معنای متفاوت دارند و نباید بی‌صدا معادل‌سازی شوند.

## هشدارهای مهاجرت
- INFO مرجع تعریف است؛ Purchases/Sales/Expenses/Accounting خروجی مشتق‌شده‌اند.
- شماره قبض/شماره فاکتور فیزیکی، شناسه داخلی برنامه نیست.
- فایل‌های تراکنش بانکی ممکن است ردیف نمونه/تکراری داشته باشند؛ تشخیص تکراری باید در Staging و با Preview انجام شود.
- Workbookهای دارای لینک خارجی و فرمول‌های کش‌شده، منبع مستقیم مانده حساب نیستند.
- داده واقعی و نمونه باید از هم جدا شوند؛ هیچ ردیف با وضعیت نامشخص به دیتابیس قطعی منتقل نشود.
