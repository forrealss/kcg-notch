# Merilis versi baru ke GitHub, supaya KCG Notch di komputer lain menawarkan pembaruan. Cara termudah: klik dua kali rilis.cmd.
# Berkas ini sengaja hanya memakai huruf ASCII, karena Windows PowerShell 5.1 membaca berkas tanpa BOM sebagai ANSI.
param([string]$Versi, [string]$Catatan, [string]$Dotnet = 'C:\Program Files\dotnet\dotnet.exe')
$ErrorActionPreference = 'Stop'
$repo = 'forrealss/kcg-notch'
Set-Location (Split-Path $PSScriptRoot)

# Yang dirilis harus sama dengan kode yang tersimpan di GitHub.
if (git status --porcelain) { throw 'Masih ada perubahan yang belum di-commit. Commit dulu, baru rilis.' }
gh auth status --hostname github.com | Out-Null
if ($LASTEXITCODE) { throw 'Belum masuk ke GitHub. Jalankan: gh auth login' }

$lama = ([xml](Get-Content 'Directory.Build.props' -Raw)).Project.PropertyGroup.Version
if (-not $Versi) { $Versi = (Read-Host "Versi sekarang $lama. Versi yang dirilis, atau langsung Enter bila tetap").Trim() }
if (-not $Versi) { $Versi = $lama }
if (-not $Catatan) { $Catatan = (Read-Host 'Apa yang baru? (satu kalimat)').Trim() }
if (-not $Catatan) { $Catatan = "KCG Notch $Versi" }
if (gh release list -R $repo --json tagName --jq '.[].tagName' | Where-Object { $_ -eq "v$Versi" }) { throw "Versi $Versi sudah pernah dirilis. Pakai nomor yang lebih baru." }

# Versi Linux boleh tertinggal, tetapi perbedaannya harus sudah diperiksa dan dicatat.
if ((Get-Content 'LINUX.md' -Raw) -notmatch "(?m)^Terakhir diperiksa untuk versi $([regex]::Escape($Versi))\r?$") { throw "LINUX.md belum diperiksa untuk versi $Versi. Catat dulu perubahan yang belum ada di Linux (skill sinkron-linux), lalu commit." }

Write-Host 'Menjalankan tes...'
& $Dotnet test 'tests\Lekuk.Tests' --nologo -v q
if ($LASTEXITCODE) { throw 'Ada tes yang gagal, jadi tidak dirilis.' }
& "$PSScriptRoot\zip.ps1" -Versi $Versi

if (git status --porcelain) {
    git commit -q -m "KCG Notch $Versi" -- Directory.Build.props
    if ($LASTEXITCODE) { throw 'Nomor versi gagal di-commit.' }
}
git push -q origin HEAD
if ($LASTEXITCODE) { throw 'Push ke GitHub gagal.' }
# HanzDeck 1.7.0 dan yang lebih lama hanya mencari pemasang dengan nama ini. Tanpa salinannya, mereka tidak pernah ditawari pembaruan.
Copy-Item "artifacts\KcgNotch-$Versi-setup.exe" "artifacts\HanzDeck-$Versi-setup.exe" -Force
gh release create "v$Versi" "artifacts\KcgNotch-$Versi-setup.exe" "artifacts\HanzDeck-$Versi-setup.exe" "artifacts\kirim\KcgNotch-$Versi.zip" -R $repo --target (git rev-parse HEAD) --title "KCG Notch $Versi" --notes $Catatan
if ($LASTEXITCODE) { throw 'Rilis gagal dibuat.' }
Write-Host "KCG Notch $Versi sudah dirilis. Komputer lain ditawari dalam sehari." -ForegroundColor Green
