# TV Wall و کاتالوگ APIهای آنلاین

## ۱. تنظیمات تأییدشده
```json
{
  "product": "MindMazan",
  "identity": "executive",
  "displayCount": 2,
  "layout": "both",
  "rotationSeconds": 10,
  "privacyMode": "profiles",
  "pages": ["ops","sorting","partner","finance","inventory","cheques","workforce","rice","market"],
  "providers": ["nerkhara","frankfurter","tabloo","custom"]
}
```
`both` یعنی میزکار اصلی در نمایشگر اول و TV Wall در نمایشگر دوم. پنجره TV Wall فقط هنگام فعال‌سازی کاربر باز می‌شود. اگر نمایشگر دوم قطع شود، صفحه اصلی بدون اختلال باقی می‌ماند.

## ۲. پروفایل‌های حریم خصوصی
- PublicFloor: بدون نام/موبایل/شماره حساب کامل؛ مبالغ حساس پوشانده یا تجمیع می‌شوند.
- Executive: شاخص‌های تجاری/مالی تجمیعی و نام‌های مجاز.
- FinancePrivate: فقط روی نمایشگر مورداعتماد و با نقش مجاز؛ جزئیات مالی و طرف حساب.
- Custom: مدیر Widgetها، فیلدها و ماسک‌ها را انتخاب می‌کند.
هر Widget باید PrivacyClass و RequiredPermission داشته باشد. پروفایل نباید بتواند مجوز پایگاه داده را دور بزند.

## ۳. Provider Registry
| Provider | Endpoint/روش | کلید | کاربرد و محدودیت |
|---|---|---|---|
| NerkhAra | `https://nerkhara.com/api/v1/latest.json` یا `latest/{id}.json` | ندارد | نرخ بازار آزاد تهران؛ واحد IRT یعنی تومان؛ به‌روزرسانی حدود ۱۰ دقیقه؛ Attribution و زمان دریافت لازم؛ داده رسمی بانک مرکزی نیست. |
| Frankfurter | `https://api.frankfurter.dev/v2/rates?base=EUR&quotes=USD,GBP` | ندارد | نرخ مرجع بانکی/رسمی؛ v1 deprecated است؛ نرخ بازار آزاد ایران نیست. |
| Tabloo | منبع JSON عمومی GitHub؛ endpoint و schema باید در Provider Setting تأیید و Pin شود | معمولاً ندارد | منبع ثانویه/Community؛ وابسته به استخراج TGJU و Cache؛ فقط پس از بررسی License، schema و freshness فعال شود. |
| Custom JSON | Endpoint قابل تعریف + JSONPath/Mapping | اختیاری | مدیر endpoint، header، auth، mapping، timeout، cache و attribution را تعیین می‌کند. |
| GDELT DOC | `https://api.gdeltproject.org/api/v2/doc/doc` با `mode=ArtList&format=json` | ندارد | اخبار/پوشش رسانه‌ای؛ rate-limit؛ Cache و backoff؛ Attribution به GDELT. |
| RSS/Atom | URL feed | معمولاً ندارد | تیتر و لینک خبر؛ محدودیت حقوق نشر، زمان و منبع حفظ شود. |
| Weather | Provider قابل انتخاب | بسته به سرویس | Open-Meteo رایگان عمومی فقط non-commercial است؛ برای کسب‌وکار تجاری باید مجوز/پلن مناسب یا سرویس مجاز دیگر انتخاب شود. |

### سیاست داده آنلاین
- تمام داده‌های بیرونی Snapshot می‌شوند: Provider، RequestKey، FetchedAtUtc، SourceTime، Unit، PayloadHash، Status، StaleAfter و Attribution.
- آخرین مقدار معتبر Cache حتی در حالت Offline نمایش داده می‌شود؛ Stale بودن با برچسب زمان روشن است.
- Timeout، Retry با Backoff، سقف نرخ، Circuit Breaker و لغو درخواست هنگام بستن TV Wall.
- داده API قیمت مرجع برای ثبت خرید/فروش یا سند حسابداری نیست؛ فقط اطلاعات بازار/تحلیل است.
- کلید API از تنظیمات امن سیستم خوانده می‌شود؛ در Git، JSON قابل خروجی، log یا screenshot ذخیره نمی‌شود.

## ۴. Widget Studio
- تعریف Widget از نوع BuiltIn، Chart، KPI، Table، ExternalData یا CustomReadOnly.
- کد سفارشی نباید دسترسی مستقیم به SQLite، فایل سیستم، Registry، Process یا عملیات مالی داشته باشد.
- برای Windows 8.1 مسیر عملیاتی WPF حفظ می‌شود؛ اجرای JavaScript آزاد/WebView2 در مسیر پایه توصیه نمی‌شود. Widgetهای قابل تنظیم با Schema/Declarative Definition پیاده می‌شوند. WebView2 جدید با Windows 8.1 سازگار نیست و نسخه قدیمی آن از ژانویه ۲۰۲۳ به‌روزرسانی امنیتی نمی‌گیرد.
- Widget سفارشی نسخه، Hash، نویسنده، مجوز، Preview، تأیید انتشار و Rollback دارد.

## ۵. زمان و چرخش
- زمان چرخش پیش‌فرض ۱۰ ثانیه؛ برای هر صفحه امکان Override وجود دارد.
- Transition ساده و بدون انیمیشن سنگین؛ کاربر می‌تواند Pause، Next و Previous کند.
- هنگام نمایش صفحه، آخرین داده محلی/Cache نمایش داده شود و بارگیری شبکه پس‌زمینه باشد.
- بازه پیش‌فرض ۷ روز اخیر + امروز؛ بازه‌های سریع و Custom range قابل انتخاب‌اند.
