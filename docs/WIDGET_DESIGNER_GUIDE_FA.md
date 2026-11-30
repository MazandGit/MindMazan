# راهنمای طراح چیدمان Widget Designer مازندشت

وضعیت: پیاده‌سازی اولیه در شاخه `feature/executive-command-center`  
هدف: طراحی بومی WPF برای چیدمان TV Wall؛ بدون WebView2، HTML/JavaScript آزاد یا وابستگی خارجی.

## 1. دسترسی و ورود

- طراح از دکمه «طراح چیدمان» در پنجره TV Wall باز می‌شود.
- فقط حساب ADMIN یا MANAGER مجاز است.
- کنترل دسترسی فقط به مخفی‌کردن دکمه متکی نیست؛ `WidgetLayoutService` عملیات Save/Publish و خواندن Layoutهای `MANAGEMENT` را نیز در لایه سرویس بررسی می‌کند. پروفایل `PUBLIC` برای نقش‌های عملیاتی قابل خواندن است.
- TV Wall در زمان اجرا فقط Layout منتشرشده را می‌خواند و هیچ فرمان ویرایشی/عملیاتی از Widget اجرا نمی‌کند.

## 2. انتخاب هدف طراحی

هر Layout با سه کلید مستقل ذخیره می‌شود:

- Display: `PRIMARY` یا `SECONDARY`
- Page: یکی از `ops`, `sorting`, `partner`, `finance`, `inventory`, `cheques`, `workforce`, `rice`, `market`
- Privacy: `PUBLIC` یا `MANAGEMENT`

بنابراین چیدمان صفحه عملیات روی نمایشگر دوم و پروفایل عمومی، با چیدمان همان صفحه روی نمایشگر اصلی یا پروفایل محرمانه تداخل ندارد.

ابعاد مرجع با «پیکسل مرجع طراحی» ثبت می‌شوند. رزولوشن پیشنهادی از Windows Forms Screen API خوانده می‌شود و در نبود نمایشگر دوم، مقدار مرجع 1920×1080 قابل ویرایش است. TV Wall از WPF Viewbox با حفظ نسبت تصویر برای مقیاس‌کردن Layout منتشرشده در ناحیه محتوای پنجره استفاده می‌کند. این مختصات قرارداد هندسی Layout هستند و بدون آزمون DPI نباید پیکسل فیزیکی تضمین‌شده هر نمایشگر تلقی شوند. رفتار DPI ترکیبی/Per-monitor هنوز روی سخت‌افزار واقعی Windows 8.1 آزمون نشده است.

## 3. Grid و Pixel

- مختصات `X` و `Y` و ابعاد `Width` و `Height` در فایل Layout بر حسب پیکسل مرجع هستند.
- گام افقی و عمودی Grid مستقل و قابل تنظیم‌اند؛ بازه مجاز هرکدام 1 تا 512 پیکسل و پیش‌فرض هر دو 20 پیکسل است.
- Snap به Grid قابل روشن/خاموش‌کردن است.
- Zoom محیط طراحی: 25، 35، 45، 55، 65، 75 و 90 درصد.
- حداقل ابعاد بوم: 640×480 و حداکثر هر ضلع 16384 پیکسل.
- حداقل ابعاد Widget: 120×80 پیکسل.
- حداکثر تعداد Widget در هر صفحه: 50.
- سیاست جلوگیری از هم‌پوشانی به‌صورت پیش‌فرض فعال است؛ مدیر می‌تواند آن را خاموش کند.

## 4. تعامل‌های طراح

- انتخاب Widget از کتابخانه و افزودن به بوم.
- Drag برای جابه‌جایی.
- دستگیره گوشه پایین Widget برای تغییر اندازه؛ رویدادهای افزایشی DragDelta در طول حرکت جمع می‌شوند، سپس بر اساس Zoom به مختصات مرجع تبدیل، Snap و در محدوده مجاز محدود می‌شوند.
- ویرایش دقیق X/Y/Width/Height در پنل Properties.
- تکثیر و حذف Widget.
- Undo/Redo با حداکثر 50 گام.
- Preview طراحی در پنجره مستقل. Preview عمداً داده عملیاتی واقعی را بارگذاری نمی‌کند؛ بنابراین اعداد یا نمودارهای ساختگی به‌عنوان داده واقعی نمایش داده نمی‌شوند.
- Save Draft فقط پیش‌نویس هدف بارگذاری‌شده را ذخیره می‌کند و Layout فعال TV Wall را تغییر نمی‌دهد. اگر انتخاب نمایشگر/صفحه/حریم خصوصی پس از بارگذاری تغییر کرده باشد، ذخیره مستقیم متوقف می‌شود تا مدیر ابتدا هدف جدید را بارگذاری کند.
- Publish نسخه فعال را تغییر می‌دهد و Snapshot نسخه قبلی را در تاریخچه نگه می‌دارد.
- Restore Previous نسخه قبلی را به‌عنوان Draft بارگذاری می‌کند؛ برای فعال‌سازی مجدد باید Publish انجام شود.

## 5. کاتالوگ فعلی Widgetها

کاتالوگ فقط منابعی را عرضه می‌کند که Query یا Provider واقعی آن‌ها در نسخه فعلی موجود است.

| Type ID | عنوان | منبع |
|---|---|---|
| `ops.pending-documents` | اسناد در انتظار بررسی | شمارش Documents با Status=REVIEW |
| `ops.weigh-tickets-today` | قبض باسکول امروز | WeighTickets و Documents |
| `ops.net-weight-today` | وزن خالص امروز | NetKg قبض‌های امروز؛ شامل REVIEW |
| `ops.active-parties` | طرف‌حساب‌های فعال | Parties با IsActive=1 |
| `ops.weigh-trend-7d` | روند وزن هفت‌روزه | Query واقعی دفتر باسکول |
| `market.quotes` | نرخ‌های بازار بیرونی | Cache محلی Providerهای فعال |

صفحات سورتینگ، همکاران، مالی، انبار، چک، کارکنان و برنج در این مرحله کاتالوگ Widget عملیاتی ندارند؛ زیرا Ledgerهای آن‌ها هنوز پیاده‌سازی نشده‌اند. برای این صفحات داده یا KPI نمونه ساخته نمی‌شود.

## 6. ذخیره‌سازی و نسخه‌بندی

جداول جدید SQLite:

### DashboardLayouts
- `LayoutKey`: کلید ترکیبی نمایشگر/صفحه/حریم خصوصی
- `DisplayKey`, `PageId`, `PrivacyProfile`
- `SchemaVersion`
- `WidthPx`, `HeightPx`
- `GridStepX`, `GridStepY`, `SnapEnabled`, `PreventOverlap`
- `DraftJson`: پیش‌نویس قابل ویرایش
- `PublishedJson`: آخرین نسخه منتشرشده
- `PublishedVersion`: شماره نسخه فعال
- `UpdatedAt`, `UpdatedBy`

### DashboardLayoutVersions
- `LayoutKey`, `VersionNo`, `LayoutJson`, `CreatedAt`, `CreatedBy`
- هر انتشار یک Snapshot جدید و غیرقابل‌ویرایش ایجاد می‌کند.
- تاریخچه در UI فعلی فقط برای بازیابی نسخه قبلی استفاده می‌شود؛ سرویس 20 نسخه آخر را برای نمایش تاریخچه می‌خواند.

Schema فعلی JSON برابر 1 است. Layoutهای فاقد شماره Schema به نسخه 1 ارتقا داده می‌شوند؛ Schema بالاتر از نسخه برنامه رد می‌شود. JSON، محدوده، شناسه‌های تکراری، نوع Widget، صفحه مجاز و هم‌پوشانی قبل از ذخیره/انتشار اعتبارسنجی می‌شوند.

## 7. Backup و بازیابی

جداول Layout در همان SQLite محلی قرار دارند؛ بنابراین Online Backup موجود کل دیتابیس، پیش‌نویس‌ها و نسخه‌های منتشرشده را نیز در بر می‌گیرد. انتقال دستی فایل `mazandasht.db` هنگام اجرای برنامه توصیه نمی‌شود؛ از ابزار Backup خود نرم‌افزار استفاده شود.

## 8. فایل‌ها و محل منطق

- `src/Mazandasht.Core/Domain/DashboardLayoutDocument.cs`: مدل و Factory
- `src/Mazandasht.Core/Domain/DashboardLayoutValidator.cs`: اعتبارسنجی، Snap، Bounds و Overlap
- `src/Mazandasht.Desktop/Views/WidgetDesignerWindow.xaml`: رابط طراح
- `src/Mazandasht.Desktop/Views/WidgetDesignerWindow.xaml.cs`: تعامل‌های طراحی
- `src/Mazandasht.Desktop/Services/WidgetLayoutService.cs`: ذخیره‌سازی، دسترسی و نسخه‌بندی
- `src/Mazandasht.Desktop/Services/Database.cs`: ایجاد جداول غیرمخرب
- `src/Mazandasht.Desktop/Views/TVWallWindow.xaml.cs`: نمایش Layout منتشرشده با داده واقعی

## 9. محدودیت‌های شناخته‌شده

- DPI چندنمایشگری و تغییر رزولوشن حین اجرا هنوز روی Windows 8.1 واقعی تست نشده است.
- Widget Catalog در این نسخه محدود به باسکول/شاخص‌های پایه و بازار است.
- طراح Widget سفارشی با HTML/JS وجود ندارد و عمداً برای Windows 8.1 فعال نیست.
- سیاست جلوگیری از هم‌پوشانی در زمان Drag/Resize در انتهای تعامل اعتبارسنجی می‌شود.
- تست‌های CI روی Windows Server 2022 جایگزین تست نصب و اجرای واقعی Windows 8.1 x64 نیستند.
