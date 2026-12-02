# MindMazand Windows 8.1 x64 Installer

- Script: `MindMazand.iss`
- Build: `./build.ps1 -AppVersion 0.2.0`
- Minimum OS: Windows 8.1 Update x64 (6.3.9600)
- Runtime: .NET Framework 4.8, bundled offline
- Database: SQLite x64
- WebView2: not used
- Product: MindMazand
- Default company profile: مازندشت

The build script verifies the Microsoft .NET Framework 4.8 offline installer SHA-256 and Authenticode signature, downloads pinned Vazirmatn fonts and verifies Git blob SHA-1, runs tests, builds x64, verifies SQLite native interop, compiles the installer and writes a SHA-256 manifest.
