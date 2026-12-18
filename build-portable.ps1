param(
    [string]$Version = "4.0.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$releaseRoot = Join-Path $root "release"

$portableDir = Join-Path $releaseRoot "RenameEverything-Portable-win-x64"
$portableZip = Join-Path $releaseRoot "RenameEverything-v$Version-Portable-win-x64.zip"

$liteDir = Join-Path $releaseRoot "RenameEverything-Lite-win-x64"
$liteZip = Join-Path $releaseRoot "RenameEverything-v$Version-Lite-win-x64.zip"

$hashPath = Join-Path $releaseRoot "SHA256SUMS.txt"

foreach ($p in @($portableDir, $liteDir)) { if (Test-Path $p) { Remove-Item $p -Recurse -Force } }
foreach ($p in @($portableZip, $liteZip)) { if (Test-Path $p) { Remove-Item $p -Force } }
New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null

Write-Host "Restaurando pacotes para win-x64..."
dotnet restore (Join-Path $root "RenameEverything.csproj") `
    -r win-x64 `
    --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw "Falha ao restaurar pacotes para win-x64." }

Write-Host "1/2 Publicando Versao Portatil Completa (self-contained, sem pre-requisitos)..."
dotnet publish (Join-Path $root "RenameEverything.csproj") `
    -c Release `
    -r win-x64 `
    --no-restore `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $portableDir
if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar a versao portatil." }

Write-Host "2/2 Publicando Versao Leve (framework-dependent .NET 8)..."
dotnet publish (Join-Path $root "RenameEverything.csproj") `
    -c Release `
    -r win-x64 `
    --no-restore `
    --self-contained false `
    -p:PublishSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $liteDir
if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar a versao leve." }

foreach ($dir in @($portableDir, $liteDir)) {
    Copy-Item (Join-Path $root "LICENSE.md") $dir -Force
    Copy-Item (Join-Path $root "NOTICE.md") $dir -Force
    Copy-Item (Join-Path $root "README.md") $dir -Force
}

Write-Host "Compactando pacotes..."
Compress-Archive -Path (Join-Path $portableDir "*") -DestinationPath $portableZip -Force
Compress-Archive -Path (Join-Path $liteDir "*") -DestinationPath $liteZip -Force

$standaloneExe = Join-Path $releaseRoot "RenameEverything-v$Version-Portable-win-x64.exe"
Copy-Item (Join-Path $portableDir "RenameEverything.exe") $standaloneExe -Force

# 3/3 Gerar instalador Setup.exe se o Inno Setup 6 (ISCC.exe) estiver disponivel
$setupExe = Join-Path $releaseRoot "RenameEverything-v$Version-Setup.exe"
$isccCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}

if ($iscc) {
    Write-Host "3/3 Compilando instalador Windows (Setup.exe) via Inno Setup..."
    & $iscc "/DAppVersion=$Version" (Join-Path $root "installer\RenameEverything.iss")
    if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o instalador Setup.exe." }
} else {
    Write-Host "Aviso: Inno Setup 6 (ISCC.exe) nao encontrado localmente; pulando Setup.exe (o GitHub Actions gera automaticamente)."
}

$hashLines = New-Object System.Collections.Generic.List[string]
if (Test-Path $setupExe) {
    $sHash = (Get-FileHash $setupExe -Algorithm SHA256).Hash
    $hashLines.Add("$sHash  $(Split-Path $setupExe -Leaf)")
}
$pZipHash = (Get-FileHash $portableZip -Algorithm SHA256).Hash
$lZipHash = (Get-FileHash $liteZip -Algorithm SHA256).Hash
$pExeHash = (Get-FileHash $standaloneExe -Algorithm SHA256).Hash
$lExeHash = (Get-FileHash (Join-Path $liteDir "RenameEverything.exe") -Algorithm SHA256).Hash

$hashLines.Add("$pExeHash  $(Split-Path $standaloneExe -Leaf)")
$hashLines.Add("$pZipHash  $(Split-Path $portableZip -Leaf)")
$hashLines.Add("$lZipHash  $(Split-Path $liteZip -Leaf)")
$hashLines.Add("$lExeHash  Lite/RenameEverything.exe")
$hashLines | Set-Content -Path $hashPath -Encoding UTF8

Write-Host ""
Write-Host "Concluido com sucesso!"
if (Test-Path $setupExe) {
    Write-Host "Instalador Setup  : $setupExe ($([math]::Round((Get-Item $setupExe).Length / 1MB, 1)) MB)"
}
Write-Host "EXE Direto        : $standaloneExe ($([math]::Round((Get-Item $standaloneExe).Length / 1MB, 1)) MB)"
Write-Host "Portatil Completa : $portableZip ($([math]::Round((Get-Item $portableZip).Length / 1MB, 1)) MB)"
Write-Host "Versao Leve       : $liteZip ($([math]::Round((Get-Item $liteZip).Length / 1KB, 0)) KB)"
Write-Host "SHA256SUMS.txt    : $hashPath"
