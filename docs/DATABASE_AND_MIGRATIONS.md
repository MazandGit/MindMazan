# پایگاه داده و Migration

## اصول
SQLite محلی؛ PRAGMA foreign_keys=ON؛ WAL در صورت سازگاری فایل‌سیستم؛ busy_timeout؛ تراکنش صریح؛ Migrationهای افزایشی و نسخه‌دار؛ Backup قبل از Migrationهای مخرب.

## جداول پایه پیشنهادی
AppUsers, Roles, Permissions, UserRoles, RolePermissions, UserKeys, AuditEvents, AppSettings, SchemaMigrations, NumberSequences, Parties, PartyContacts, ProductGroups, Products, Units, PackagingTypes, BasketTypes, Banks, BankAccounts, Warehouses, Vehicles, Drivers, Employees, Partners, ExpenseGroups, PaymentMethods, OperationTypes, AccountGroups, Accounts.

## اسناد و گردش کالا
Documents, DocumentLines, DocumentApprovals, WeighTickets, PurchaseDocuments, SalesDocuments, SortingBatches, SortingOutputs, InventoryMovements, InventoryBalances, BasketMovements, PartnerAllocations, ExpenseDocuments.

## مالی
BankTransactions, Cheques, Settlements, JournalEntries, JournalLines, AccountBalances (در صورت استفاده صرفاً Projection قابل بازسازی).

## فیلدهای مشترک سند
Id, DocumentNo, DocumentDate, Status (DRAFT/REVIEW/APPROVED/REJECTED/REVERSED), SourceType, SourceId, CreatedBy, CreatedAt, ApprovedBy, ApprovedAt, ReversalOfId, IdempotencyKey, Notes, RowVersion.

## Audit
ActorUserId، Action، EntityType، EntityId، Timestamp، BeforeJson/AfterJson با حذف Secretها، Reason و CorrelationId. Audit قابل حذف از UI نیست.

## قواعد داده
- Code یکتا و غیرقابل تغییر پس از استفاده؛ DisplayName قابل ویرایش.
- Soft delete برای Master Data استفاده‌شده؛ غیرفعال‌سازی به‌جای حذف.
- سند قطعی immutable؛ اصلاح با Reversal/Adjustment.
- هیچ مانده‌ای بدون Ledger منبع حقیقت نیست.
- Seed فقط بانک‌ها، واحدهای عمومی، گروه‌های پایه و OperationTypeهای نمونه؛ بدون فاکتور، قبض، چک، مانده یا طرف حساب واقعی.
- تمام Migrationها در دیتابیس کپی با Backup/Restore تست شوند.
