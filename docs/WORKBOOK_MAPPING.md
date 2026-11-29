# نقشه تطبیق Workbookها

## فایل‌های مرجع معرفی‌شده
INFO.xlsx، Baskol.xlsx، Transactions.xlsx، Sales.xlsx، Purchases.xlsx، Expenses.xlsx، Employees.xlsx، Baskets.xlsx، Cheques.xlsx، Accounting.xlsx، صورت حساب بانک.xlsx، داده های واقعی ثبت سبد.xlsx، داده های واقعی فروش.xlsx و فایل شراکتی.

## وضعیت
نام فایل‌ها و حوزه‌های کاری شناخته شده‌اند؛ اما Sheet Name، Header Row، ترتیب ستون، فرمول‌ها، Data Validation، Conditional Formatting، Named Range، روابط و ستون‌های کد داخلی هنوز از خود فایل‌های باینری استخراج و تأیید نشده‌اند.

## روش ممیزی اجباری
برای هر فایل:
1. Hash و نسخه منبع ثبت شود.
2. همه Sheetها و Hidden/VeryHiddenها فهرست شوند.
3. ردیف Header و محدوده داده تشخیص داده شود.
4. فرمول‌ها و وابستگی‌های بین شیت‌ها استخراج شوند.
5. Data Validation، Dropdown، Named Range و Conditional Formatting استخراج شوند.
6. ستون‌های نام نمایشی و کد داخلی تفکیک شوند.
7. فرمول و رنگ به‌عنوان منطق کسب‌وکار/هشدار بررسی شود.
8. روابط با سایر Workbookها ثبت شود.
9. نمونه داده شخصی/مالی ناشناس‌سازی شود.
10. مالک هر نگاشت و وضعیت تأیید ثبت شود.

هیچ Sheet یا Headerی در این سند حدس زده نشده است. فایل‌های واقعی نباید در Git Commit شوند.
