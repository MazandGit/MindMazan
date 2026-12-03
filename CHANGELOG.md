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


## Unreleased — Dual print and accounting voucher requirements (2026-12-03)
- Added separate external party receipt and internal accounting voucher requirements.
- Added mandatory accountant and manager/delegated-authority signature blocks.
- Specified code-driven document purpose, payment instrument, bank source/destination and ledger-derived balances.
- Specified visible DRAFT queue and distinct draft preview versus final immutable print.
- Audited current branch: receipt snapshot/preview exists partially; internal accounting voucher print and real DRAFT workflow remain gaps.
- Documentation only; no application code, schema migration or new build is claimed.
