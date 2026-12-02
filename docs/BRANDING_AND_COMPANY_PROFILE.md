# MindMazand Product Identity and Company Profile

## Separation of identities
- Product name is fixed: MindMazand.
- Company/tenant identity is data: default DisplayName = «مازندشت».
- Company profile must never be used as the product executable, assembly or installer name.

## Editable fields
DisplayName, LegalName, Activity, NationalId, RegistrationNumber, EconomicCode, Phone, Mobile, Email, Website, ManagerName, Address, LogoBytes.

## Storage
Company fields are stored in the existing SQLite AppSettings key/value table under the `company.*` namespace. Logo is stored as Base64 text in the same database (maximum 2 MB), so it is included in database backup and restore. No company logo or customer identity is compiled into the installer.

## Authorization
Only the local Administrator role can open and save Company Profile. Other roles cannot mutate organization identity.

## Update procedure
Use Settings > Company Profile. Changing DisplayName affects the application shell label; product identity and data directory remain unchanged. Print modules should read CompanyProfileService.Load() at render time. A future print-template update must not hard-code «مازندشت».

## Migration and compatibility
No schema migration is required because AppSettings already exists. The existing local data path `%LocalAppData%\\Mazandasht` is retained to avoid breaking earlier installations.
