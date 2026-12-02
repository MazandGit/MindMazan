## 0.2.0 — MindMazand Windows 8.1 Release Foundation
- تغییر نام محصول در رابط و فایل اجرایی به MindMazand.
- افزودن پروفایل قابل ویرایش شرکت و ذخیره اطلاعات/لوگوی شرکت در AppSettings دیتابیس.
- افزودن فونت فارسی Vazirmatn به‌صورت Resource محلی و آفلاین همراه مجوز OFL.
- افزودن تولید آیکون و تصویر Wizard نصب در Build.
- افزودن Installer مستقل Windows 8.1 x64 با .NET Framework 4.8 Offline Prerequisite.
- حذف وابستگی به WebView2 و Tauri از مسیر سازگار با Windows 8.1.

# Changelog

## 0.1.0-foundation — 2026-11-29
- Initialized private product repository and engineering documentation.
- Added WPF/.NET Framework 4.8 x64 solution and local SQLite database.
- Added first-run administrator setup and login.
- Added PBKDF2 password hashing and per-user private-key issuance/rotation (SHA-256 hash stored).
- Added party quick-add, product-group/product quick-add, base bank and operation catalogs.
- Added weigh-ticket intake with gross/tare/net validation and REVIEW status.
- Added manager review queue; approval changes status only, no financial/inventory posting yet.
- Added SQLite online backup, integrity verification, SHA-256, retention and backup on exit.
- Added administrator-only restore with backup-before-restore and schema/admin compatibility checks.
- Added administrator-only reset with preview, exact confirmation, pre-reset backup and audit event.
- Added 9 automated domain tests; Windows Server 2022 CI Build and tests passed.
- Added Inno Setup Foundation Alpha installer with .NET Framework 4.8 offline prerequisite.
- Production modules still pending: purchase, sales, sorting, inventory, basket custody, banking, cheques, settlements, double-entry accounting and Excel/CSV import/export.


## [Unreleased] — Executive Command Center
- Added native WPF dual-display TV Wall foundation.
- Added 9-page read-only TV Wall with public and manager-gated management profiles.
- Added seven-day real weighbridge trend chart; labels include REVIEW records and avoid implying posted inventory.
- Added automatic second-screen launch, display hot-plug handling, and subtle translucent Executive glass surfaces.
- Added source and local fetch timestamps, explicit IRT/Toman vs IRR/Rial display, TLS 1.2 and bounded API response reading.
- Added persisted TV Wall rotation/page/provider settings.
- Added native WPF Widget Designer with Grid + Pixel reference geometry, snap, drag/resize, precise properties, duplicate/delete, 50-step undo/redo and design-only preview.
- Added manager-gated layout drafts, transactional publish snapshots, version history and restore-previous-to-draft.
- Added initial live widget registry for real operations aggregates and cached market quotes; TV Wall now renders published layouts read-only.
- Added SQLite DashboardLayouts and DashboardLayoutVersions tables and layout validation tests.
- Added optional NerkhAra, Tabloo and Frankfurter v2 market data readers with local cache.
- Added anonymous HTTPS JSON custom-provider adapter with URL validation.
- Applied Executive Dark palette and main-window TV Wall entry point.
- Mixed-DPI Windows 8.1 hardware acceptance, threshold approval, developer key recovery and full operational report modules remain pending.
