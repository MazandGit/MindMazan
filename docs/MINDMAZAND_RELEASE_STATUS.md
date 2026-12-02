# MindMazand Release Branch Status

Branch: `release/mindmazand-windows81`

## Implemented in source
- Product UI/assembly/executable identity changed to MindMazand.
- Native WPF / .NET Framework 4.8 / SQLite x64 retained for Windows 8.1.
- Company profile editor and SQLite AppSettings persistence added; default company DisplayName is «مازندشت».
- Vazirmatn fonts are embedded resources; OFL license is included.
- Build-time icon and installer wizard artwork generation added.
- NSIS 3.12.0 script packages the app, font license, user guide, CSV templates and offline .NET Framework 4.8 prerequisite.
- GitHub Actions workflow builds tests and packages a Windows 8.1 x64 offline bundle.

## Not yet verified
- This commit has not yet been built by GitHub Actions at the time this file was authored.
- No Windows 8.1 installation/launch acceptance test is claimed.
- Printer, second monitor, scale protocol and all offline restore scenarios still require physical/VM acceptance.
- Company logo is stored in the DB and previewed in Company Profile; integration into every existing print template remains follow-up work.

## Acceptance evidence to append
Record GitHub Actions run ID, tested commit, test count, build warnings, artifact IDs, installer SHA-256, OS edition/build, .NET Framework Release registry value, SQLite native load, backup/restore result, and operator/date.

- Inno Setup was superseded before release because its current commercial-use terms require a paid license; the final package uses NSIS with zlib compression.
