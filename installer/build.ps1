$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$runtime = Join-Path $PSScriptRoot "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"
$runtimeUrl = "https://download.microsoft.com/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe"

if (!(Test-Path $runtime)) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $runtime) | Out-Null
    Invoke-WebRequest -Uri $runtimeUrl -OutFile $runtime
}

dotnet restore (Join-Path $root "Mazandasht.sln")
dotnet test (Join-Path $root "tests\Mazandasht.Core.Tests\Mazandasht.Core.Tests.csproj") -c Release
dotnet build (Join-Path $root "src\Mazandasht.Desktop\Mazandasht.Desktop.csproj") -c Release -p:PlatformTarget=x64

$pf86 = [Environment]::GetFolderPath("ProgramFilesX86")
$iscc = Join-Path $pf86 "Inno Setup 6\ISCC.exe"
if (!(Test-Path $iscc)) { throw "Inno Setup 6 ISCC.exe not found. Install Inno Setup 6 first." }
& $iscc "/DAppVersion=0.1.0-foundation" (Join-Path $PSScriptRoot "Mazandasht.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE" }

$setup = Join-Path $PSScriptRoot "Output\MAZANDASHT-Setup-0.1.0-foundation-x64.exe"
if (!(Test-Path $setup)) { throw "Installer output not found: $setup" }
Get-FileHash $setup -Algorithm SHA256 | Format-List
