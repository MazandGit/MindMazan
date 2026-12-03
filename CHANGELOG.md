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


## Unreleased — Mobile Portal design decision (2026-12-03)
- Approved multi-group mobile access with independent permission sets and data scopes.
- Approved manual-only refresh; no scheduled refresh, polling, push or background sync.
- Specified manual desktop snapshot publication and manual mobile retrieval.
- Documented server-side authorization, default-deny, data minimization, privacy masking and audit requirements.
- Kept mobile portal separate from the existing 10-second TV Wall.
- Documentation only; no mobile API, PWA, cloud storage or desktop publisher implementation is claimed.
