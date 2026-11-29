# فرهنگ داده و Field Registry اولیه

این رجیستری اولیه مفهومی است؛ تا زمان استخراج واقعی Headerهای Workbook مرجع، تطبیق با فایل Excel نهایی نشده است.

| Field ID | نام نمایشی | نوع | قاعده |
|---|---|---|---|
| party.code | کد طرف حساب | string | یکتا، داخلی، پایدار |
| party.name | نام طرف حساب | string | اجباری |
| party.national_id | کد ملی | string | اختیاری؛ اعتبارسنجی در صورت ورود |
| party.phone | شماره تماس | string | اختیاری |
| party.address | آدرس | string | اختیاری |
| product_group.code | کد گروه محصول | string | یکتا |
| product_group.name | گروه محصول | string | اجباری |
| product.code | کد محصول | string | یکتا |
| product.name | نام محصول | string | اجباری |
| product.group_id | گروه محصول | FK | اجباری |
| product.base_unit | واحد پایه | string | از Unit Registry |
| weigh.gross_kg | وزن ناخالص | decimal text | غیرمنفی |
| weigh.tare_kg | وزن تار | decimal text | غیرمنفی و <= gross |
| weigh.net_kg | وزن خالص | decimal text | gross - tare |
| document.status | وضعیت کنترل | enum | REVIEW/APPROVED/REJECTED/REVERSED |
| document.amount_rial | مبلغ ریال | Int64 | غیرمنفی؛ محاسبه decimal |
| bank.operation_code | کد عملیات بانکی | string | OP01..OP08 و توسعه‌پذیر |
| journal.debit_rial | بدهکار | Int64 | نامنفی |
| journal.credit_rial | بستانکار | Int64 | نامنفی؛ در هر ردیف فقط یک سمت مثبت |

## قواعد Mapping
- Field ID پایدار است؛ نام نمایشی می‌تواند تغییر کند.
- ستون ناشناخته در Preview نگه داشته شود.
- تبدیل واحد و نام نمایشی به Code باید صریح و قابل بازبینی باشد.
- Headerهای واقعی Excel هنوز استخراج نشده‌اند؛ این جدول را به‌عنوان Schema نهایی Workbook تلقی نکنید.
