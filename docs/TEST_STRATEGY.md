# راهبرد آزمون

## Unit
Money rounding/conversion، weight precision/net، journal balance، document state transitions، code generation و duplicate detection.

## Integration
SQLite migrations، FK، atomic document + detail insertion، idempotency، rollback، user key issuance/revocation، backup integrity/restore، inventory ledger، bank ledger و cheque lifecycle.

## Acceptance
First-run setup، login، user roles، quick add، search by code, dropdown, review/approval, import preview, export, reports, backup on exit, restore, reset admin-only.

## Windows 8.1
- Clean VM with Windows 8.1 Update x64 and 4GB RAM.
- Install prerequisites offline.
- Install/uninstall/upgrade.
- Run without network.
- Test screen scaling, Persian fonts, RTL, printer, display monitor, file paths, SQLite native x64.
- Test database migration and restore from backup.
- Record OS build, .NET Release registry, hardware, test data fixture hash, screenshots and logs.

## Evidence
هر تست باید فرمان، Commit SHA، Runner/OS، نتیجه و Artifact مرتبط داشته باشد. CI Windows 2022 جایگزین تست Windows 8.1 نیست.
