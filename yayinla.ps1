# Yeni sürüm yayınlar: sürüm numarasını yazar, derler, commit + tag atar, GitHub release'e exe'yi yükler.
# Kullanım: .\yayinla.ps1 -Surum 1.0.1 -Notlar "Neler değişti"
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Surum,
    [string]$Notlar = "Hata düzeltmeleri ve iyileştirmeler."
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (git status --porcelain -- src) { Write-Host "src içinde commit edilmemiş değişiklik var; yine de sürüme dahil edilecek." -ForegroundColor Yellow }
if (git tag --list "v$Surum") { throw "v$Surum zaten var." }

$proj = 'src\SistemIzleme.csproj'
(Get-Content $proj -Raw) -replace '<Version>[^<]+</Version>', "<Version>$Surum</Version>" | Set-Content $proj -Encoding utf8 -NoNewline

dotnet publish src -c Release -o _publish
if ($LASTEXITCODE) { throw "Derleme başarısız." }
$exe = '_publish\SistemIzleme.exe'
$ver = (Get-Item $exe).VersionInfo.FileVersion
if (-not $ver.StartsWith($Surum)) { throw "Exe sürümü $ver, beklenen $Surum." }
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash

git add -A
git commit -m "Sürüm $Surum"
git tag "v$Surum"
git push origin HEAD --tags

# The app verifies downloads with GitHub's asset digest; the SHA256 line is the fallback it also understands.
gh release create "v$Surum" $exe --title "Sistem İzleme $Surum" --notes "$Notlar`n`nSHA256: $hash"
Write-Host "Yayınlandı: v$Surum  SHA256 $hash" -ForegroundColor Green
