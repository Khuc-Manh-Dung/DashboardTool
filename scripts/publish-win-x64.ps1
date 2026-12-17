param(
    [string]$Configuration = "Release",
    [string]$OutputDir = "$PSScriptRoot\..\artifacts\publish\win-x64"
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path "$PSScriptRoot\.."
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "C:\Program Files\dotnet\dotnet.exe" }

Write-Host "1. Building solution ($Configuration) so all plugins are up-to-date..."
& $dotnet build "$root\DashboardTool.slnx" -c $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Stop-Process -Name "DashboardTool.App", "DashboardTool.HardwareHelper" -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500

if (Test-Path $OutputDir) {
    Get-ChildItem -Path $OutputDir -Force | Remove-Item -Recurse -Force
}

Write-Host "2. Publishing DashboardTool.App (self-contained, win-x64, no trimming)..."
& $dotnet publish "$root\src\DashboardTool.App\DashboardTool.App.csproj" `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishTrimmed=false `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$helperOutDir = Join-Path $OutputDir "HardwareHelper"
if (Test-Path $helperOutDir) {
    Get-ChildItem -Path $helperOutDir -Force | Remove-Item -Recurse -Force
}

Write-Host "3. Publishing DashboardTool.HardwareHelper (self-contained, win-x64, no trimming)..."
& $dotnet publish "$root\src\DashboardTool.HardwareHelper\DashboardTool.HardwareHelper.csproj" `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishTrimmed=false `
    -o $helperOutDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Publish completed at: $OutputDir"
