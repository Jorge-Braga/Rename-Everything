param(
    [string]$Version = "3.0.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$releaseRoot = Join-Path $root "release"
$portableDir = Join-Path $releaseRoot "RenameEverything-Portable-win-x64"
$zipPath = Join-Path $releaseRoot "RenameEverything-v$Version-Portable-win-x64.zip"
$hashPath = Join-Path $releaseRoot "SHA256SUMS.txt"

if (Test-Path $portableDir) { Remove-Item $portableDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null

Write-Host "Restaurando pacotes para win-x64..."
dotnet restore (Join-Path $root "RenameEverything.csproj") `
    -r win-x64 `
    --source https://api.nuget.org/v3/index.json

if ($LASTEXITCODE -ne 0) {
    throw "Falha ao restaurar pacotes para win-x64."
}

Write-Host "Publicando versao portatil autossuficiente (win-x64)..."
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

if ($LASTEXITCODE -ne 0) {
    throw "Falha ao publicar a versao portatil."
}

Copy-Item (Join-Path $root "LICENSE.md") $portableDir -Force
Copy-Item (Join-Path $root "NOTICE.md") $portableDir -Force
Copy-Item (Join-Path $root "README.md") $portableDir -Force

Write-Host "Compactando pacote portatil em $zipPath..."
Compress-Archive -Path (Join-Path $portableDir "*") -DestinationPath $zipPath -Force

$exeHash = (Get-FileHash (Join-Path $portableDir "RenameEverything.exe") -Algorithm SHA256).Hash
$zipHash = (Get-FileHash $zipPath -Algorithm SHA256).Hash

@(
    "$zipHash  $(Split-Path $zipPath -Leaf)"
    "$exeHash  RenameEverything.exe"
) | Set-Content -Path $hashPath -Encoding UTF8

Write-Host ""
Write-Host "Concluido com sucesso!"
Write-Host "Pasta portatil : $portableDir"
Write-Host "Arquivo ZIP    : $zipPath"
Write-Host "SHA256SUMS.txt : $hashPath"
