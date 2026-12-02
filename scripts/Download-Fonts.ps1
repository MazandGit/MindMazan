$ErrorActionPreference="Stop"
$root=Split-Path -Parent $PSScriptRoot
$fontDir=Join-Path $root "src\Mazandasht.Desktop\Assets\Fonts"
New-Item -ItemType Directory -Force -Path $fontDir | Out-Null
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$fonts=@(
 @{Name="Vazirmatn-Regular.ttf";Blob="64e4a8189557a17b63fd7a77794207483e592972";Url="https://raw.githubusercontent.com/rastikerdar/vazirmatn/v33.003/fonts/ttf/Vazirmatn-Regular.ttf"},
 @{Name="Vazirmatn-Medium.ttf";Blob="1e08dd54d90a4879451ef0f80fe0d8068fb7462f";Url="https://raw.githubusercontent.com/rastikerdar/vazirmatn/v33.003/fonts/ttf/Vazirmatn-Medium.ttf"},
 @{Name="Vazirmatn-SemiBold.ttf";Blob="6b3842aca6055c8258404b1758133b81c961a13f";Url="https://raw.githubusercontent.com/rastikerdar/vazirmatn/v33.003/fonts/ttf/Vazirmatn-SemiBold.ttf"},
 @{Name="Vazirmatn-Bold.ttf";Blob="efa9b095da01d299310bdcae293e24e657fe6da9";Url="https://raw.githubusercontent.com/rastikerdar/vazirmatn/v33.003/fonts/ttf/Vazirmatn-Bold.ttf"}
)
foreach($font in $fonts){
 $target=Join-Path $fontDir $font.Name
 if(!(Test-Path $target)){Invoke-WebRequest -Uri $font.Url -OutFile $target}
 $bytes=[System.IO.File]::ReadAllBytes($target)
 $prefix=[System.Text.Encoding]::ASCII.GetBytes(("blob "+$bytes.Length)+[char]0)
 $payload=New-Object byte[] ($prefix.Length+$bytes.Length)
 [Array]::Copy($prefix,0,$payload,0,$prefix.Length);[Array]::Copy($bytes,0,$payload,$prefix.Length,$bytes.Length)
 $sha=[System.Security.Cryptography.SHA1]::Create()
 try{$actual=([BitConverter]::ToString($sha.ComputeHash($payload))).Replace("-","").ToLowerInvariant()}finally{$sha.Dispose()}
 if($actual -ne $font.Blob){Remove-Item $target -Force;throw "Font integrity check failed for $($font.Name): $actual"}
}
Write-Host "Vazirmatn v33.003 fonts downloaded and Git-blob SHA-1 verified." -ForegroundColor Green
