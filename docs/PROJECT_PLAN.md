# برنامه تحویل مرحله‌ای

| Phase | محدوده | معیار پذیرش |
|---|---|---|
| 0 | ممیزی Workbookها و تثبیت دامنه | گزارش واقعی Sheet/Header/Formula و Open Decisions |
| 1 | Design System و Shell | پوسته RTL، صفحه ثابت، Quick Action، مانیتور دوم |
| 2 | دیتابیس و Identity | Migration، اولین مدیر، Role/Permission، Audit |
| 3 | اطلاعات پایه | CRUD، Code Registry، Quick Add و Dropdown |
| 4 | باسکول | ثبت Draft/Review/Approve، وزن و قبض |
| 5 | خرید/فروش | فاکتور، تجمیع، پرداخت و مانده |
| 6 | سورتینگ/انبار | Batch، خروجی، ضایعات، موجودی و گردش |
| 7 | سبد/شراکت | تحویل، برگشت، انتقال، سهم و تسویه |
| 8 | بانک/چک | چرخه تراکنش، چک و مغایرت |
| 9 | حسابداری | Posting دوطرفه، دفتر کل، تراز و سود/زیان |
| 10 | Import/Export | Preview، Mapping، Validation، Commit/Rollback |
| 11 | گزارش/چاپ/Backup | Query واقعی، چاپ، Backup/Restore/Reset |
| 12 | Hardening/Release | تست Regression، Windows 8.1، Installer و مستندات |

هر Phase دارای Branch/PR، تست، گزارش و Gate مستقل است. مرحله بعد فقط پس از PASS مرحله قبل آغاز می‌شود.
