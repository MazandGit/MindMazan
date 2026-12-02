# MindMazand Windows 8.1 x64 Installer

- Compiler: NSIS 3.12.0
- Script: `MindMazand.nsi`
- Build: `./build.ps1 -AppVersion 0.2.0`
- Minimum OS: Windows 8.1 Update x64
- Runtime: .NET Framework 4.8, bundled offline
- Database: SQLite x64
- UI language: Farsi + English
- Compression: zlib (commercial-use-friendly license)
- WebView2: not used
- Product: MindMazand
- Default company profile: مازندشت

The build script verifies the Microsoft .NET Framework 4.8 offline installer SHA-256 and Authenticode signature, downloads pinned Vazirmatn fonts and verifies Git blob SHA-1, runs tests, builds x64, verifies SQLite native interop, compiles NSIS and writes a SHA-256 manifest.
