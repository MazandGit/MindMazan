param([string]$AppVersion = "0.2.0")
$ErrorActionPreference="Stop"
$root=Split-Path -Parent $PSScriptRoot
$runtime=Join-Path $PSScriptRoot "prerequisites\NDP48-x86-x64-AllOS-ENU.exe"
$runtimeUrl="https://download.microsoft.com/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe"
$expectedRuntimeSha256="0A3A390C47E639D0F7FC65B21195FEE6B7F65B066F80F70C60FAB191D14B7E40"
& (Join-Path $root "scripts\Download-Fonts.ps1")
& (Join-Path $root "scripts\Generate-BrandAssets.ps1")
if (!(Test-Path $runtime)) {
  New-Item -ItemType Directory -Force -Path (Split-Path -Parent $runtime) | Out-Null
  [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
  Invoke-WebRequest -Uri $runtimeUrl -OutFile $runtime
}
$runtimeHash=(Get-FileHash $runtime -Algorithm SHA256).Hash.ToUpperInvariant()
if ($runtimeHash -ne $expectedRuntimeSha256) { throw "Microsoft .NET Framework 4.8 installer SHA-256 mismatch: $runtimeHash" }
$signature=Get-AuthenticodeSignature $runtime
if ($signature.Status -ne "Valid" -or $signature.SignerCertificate.Subject -notmatch "Microsoft") { throw "Invalid Microsoft Authenticode signature on .NET Framework installer." }

Push-Location $root
try {
  dotnet restore (Join-Path $root "Mazandasht.sln")
  if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed: $LASTEXITCODE" }
  dotnet test (Join-Path $root "tests\Mazandasht.Core.Tests\Mazandasht.Core.Tests.csproj") -c Release
  if ($LASTEXITCODE -ne 0) { throw "Domain tests failed: $LASTEXITCODE" }
  dotnet build (Join-Path $root "src\Mazandasht.Desktop\Mazandasht.Desktop.csproj") -c Release -p:PlatformTarget=x64
  if ($LASTEXITCODE -ne 0) { throw "WPF x64 build failed: $LASTEXITCODE" }
} finally { Pop-Location }

$output=Join-Path $root "src\Mazandasht.Desktop\bin\Release\net48"
$exe=Join-Path $output "MindMazand.exe"
if (!(Test-Path $exe)) { throw "MindMazand.exe was not produced." }
$sqliteX64=Join-Path (Join-Path $output "x64") "SQLite.Interop.dll"
if (!(Test-Path $sqliteX64)) { throw "SQLite.Interop.dll x64 native dependency was not found in the build output." }
# The target is x64-only; omit the unused x86 native payload from the installer.
$x86NativeFolder=Join-Path $output "x86"
if (Test-Path $x86NativeFolder) { Remove-Item $x86NativeFolder -Recurse -Force }

$nsisCandidates=@(
  "$env:ProgramFiles\NSIS\makensis.exe",
  "${env:ProgramFiles(x86)}\NSIS\makensis.exe",
  "$env:ChocolateyInstall\lib\nsis.install\tools\NSIS\makensis.exe",
  "$env:ChocolateyInstall\lib\nsis\tools\NSIS\makensis.exe"
)
$makensisCmd=Get-Command makensis.exe -ErrorAction SilentlyContinue
$makensis=$null
if($makensisCmd){$makensis=$makensisCmd.Source}
if(!$makensis){$makensis=$nsisCandidates | Where-Object {Test-Path $_} | Select-Object -First 1}
if(!$makensis){throw "NSIS 3.12.0 makensis.exe not found."}

New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot "Output") | Out-Null
Push-Location $PSScriptRoot
try {
  & $makensis "/INPUTCHARSET" "UTF8" "/DAPP_VERSION=$AppVersion" "/V3" (Join-Path $PSScriptRoot "MindMazand.nsi")
  if($LASTEXITCODE -ne 0){throw "NSIS compilation failed: $LASTEXITCODE"}
} finally {Pop-Location}

$setup=Join-Path $PSScriptRoot ("Output\MindMazand-Setup-"+$AppVersion+"-Windows81-x64.exe")
if(!(Test-Path $setup)){throw "Installer output not found: $setup"}
$setupHash=(Get-FileHash $setup -Algorithm SHA256).Hash.ToUpperInvariant()
$bundle=Join-Path $PSScriptRoot "Output\MindMazand-Windows81-Offline-Bundle"
New-Item -ItemType Directory -Force -Path $bundle | Out-Null
Copy-Item $setup $bundle -Force
Copy-Item (Join-Path $root "README.md") $bundle -Force
Copy-Item (Join-Path $root "docs\MINDMAZAND_WINDOWS81_RELEASE.md") $bundle -Force
Copy-Item (Join-Path $PSScriptRoot "README_INSTALL_FA.md") $bundle -Force
Copy-Item (Join-Path $PSScriptRoot "ACCEPTANCE_CHECKLIST_WINDOWS81_FA.md") $bundle -Force
New-Item -ItemType Directory -Force -Path (Join-Path $bundle "Licenses") | Out-Null
Copy-Item (Join-Path $root "assets\brand\OFL.txt") (Join-Path $bundle "Licenses\OFL.txt") -Force
Copy-Item (Join-Path $root "assets\brand\NSIS-COPYING.txt") (Join-Path $bundle "Licenses\NSIS-COPYING.txt") -Force
@"
$setupHash  $(Split-Path -Leaf $setup)
Runtime .NET Framework 4.8 SHA-256: $runtimeHash
"@ | Set-Content (Join-Path $bundle "SHA256SUMS.txt") -Encoding ASCII
$zip=Join-Path $PSScriptRoot ("Output\MindMazand-Windows81-Offline-v"+$AppVersion+".zip")
if(Test-Path $zip){Remove-Item $zip -Force}
Compress-Archive -Path (Join-Path $bundle "*") -DestinationPath $zip -CompressionLevel Optimal
Write-Host "Installer: $setup" -ForegroundColor Green
Write-Host "SHA-256: $setupHash" -ForegroundColor Green
Write-Host "Offline bundle: $zip" -ForegroundColor Green
Write-Host "SQLite x64 native dependency: $sqliteX64" -ForegroundColor Green
