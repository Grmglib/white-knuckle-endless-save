param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$manifestPath = Join-Path $root "thunderstore\manifest.json"
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$version = $manifest.version_number
$name = $manifest.name

Write-Host "Building $name v$version ($Configuration)..."
dotnet build (Join-Path $root "EndlessSave.csproj") -c $Configuration -p:Version=$version
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dllPath = Join-Path $root "bin\$Configuration\netstandard2.1\$name.dll"
if (-not (Test-Path $dllPath)) {
    throw "DLL not found at $dllPath"
}

$distDir = Join-Path $root "dist"
$stagingDir = Join-Path $distDir "staging"
$pluginsDir = Join-Path $stagingDir "plugins\$name"
$zipPath = Join-Path $distDir "$name-$version.zip"

if (Test-Path $stagingDir) { Remove-Item $stagingDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null

Copy-Item $manifestPath (Join-Path $stagingDir "manifest.json")
Copy-Item (Join-Path $root "thunderstore\README.md") (Join-Path $stagingDir "README.md")
Copy-Item (Join-Path $root "thunderstore\icon.png") (Join-Path $stagingDir "icon.png")
Copy-Item $dllPath (Join-Path $pluginsDir "$name.dll")

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $stagingDir "*") -DestinationPath $zipPath
Remove-Item $stagingDir -Recurse -Force

Write-Host "Package ready for r2modman import: $zipPath"
