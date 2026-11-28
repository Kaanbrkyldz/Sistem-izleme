# Yeni sürüm yayınlar: sürüm numarasını yazar, derler, commit + tag atar, GitHub release'e exe'yi yükler.
# Kullanım: .\yayinla.ps1 -Surum 1.0.1 -Notlar "Neler değişti"
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Surum,
    [string]$Notlar = "Hata düzeltmeleri ve iyileştirmeler."
)
Set-Location $PSScriptRoot

# Native tools write harmless warnings to stderr; judge them by exit code, not by stderr.
function Invoke-Step {
    param([string]$Exe, [string[]]$Arguments)
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Exe $($Arguments -join ' ') başarısız (çıkış kodu $LASTEXITCODE)." }
}

if (git tag --list "v$Surum") { throw "v$Surum zaten var." }

$proj = 'src\SistemIzleme.csproj'
(Get-Content $proj -Raw -Encoding utf8) -replace '<Version>[^<]+</Version>', "<Version>$Surum</Version>" | Set-Content $proj -Encoding utf8 -NoNewline

Invoke-Step dotnet @('publish', 'src', '-c', 'Release', '-o', '_publish')
$exe = '_publish\SistemIzleme.exe'
$ver = (Get-Item $exe).VersionInfo.FileVersion
if (-not $ver.StartsWith($Surum)) { throw "Exe sürümü $ver, beklenen $Surum." }
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash

Invoke-Step git @('add', '-A')
Invoke-Step git @('commit', '-q', '-m', "Sürüm $Surum")
Invoke-Step git @('tag', "v$Surum")
Invoke-Step git @('push', 'origin', 'HEAD', '--tags')

# The app verifies downloads with GitHub's asset digest; the SHA256 line is the fallback it also understands.
Invoke-Step gh @('release', 'create', "v$Surum", $exe, '--title', "Sistem İzleme $Surum", '--notes', "$Notlar`n`nSHA256: $hash")
Write-Host "Yayınlandı: v$Surum  SHA256 $hash" -ForegroundColor Green
