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
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Remove duplicate HardwareHelper subfolder copied by build target so we share the app's .NET runtime
$legacyHelperDir = Join-Path $OutputDir "HardwareHelper"
if (Test-Path $legacyHelperDir) {
    Remove-Item -Path $legacyHelperDir -Recurse -Force
}

Write-Host "3. Publishing DashboardTool.HardwareHelper (framework-dependent, sharing app runtime)..."
$helperStageDir = Join-Path $env:TEMP ("DashboardTool-HelperStage-" + [Guid]::NewGuid().ToString("N"))
try {
    & $dotnet publish "$root\src\DashboardTool.HardwareHelper\DashboardTool.HardwareHelper.csproj" `
        -c $Configuration `
        -r win-x64 `
        --self-contained false `
        -p:PublishTrimmed=false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $helperStageDir

    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    # Copy helper files into the app root so it shares hostfxr.dll/coreclr.dll/BCL directly
    Get-ChildItem -Path $helperStageDir -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($helperStageDir.Length).TrimStart('\', '/')
        $dest = Join-Path $OutputDir $rel
        $destParent = Split-Path -Path $dest -Parent
        if (!(Test-Path $destParent)) {
            New-Item -ItemType Directory -Path $destParent -Force | Out-Null
        }
        if (!(Test-Path $dest) -or $_.Name -like "DashboardTool.HardwareHelper*") {
            Copy-Item -Path $_.FullName -Destination $dest -Force
        }
    }

    # Embed includedFrameworks from DashboardTool.App.runtimeconfig.json so the helper
    # can boot completely self-contained even on machines with NO .NET runtime installed.
    $appRcPath = Join-Path $OutputDir "DashboardTool.App.runtimeconfig.json"
    $helperRcPath = Join-Path $OutputDir "DashboardTool.HardwareHelper.runtimeconfig.json"
    if ((Test-Path $appRcPath) -and (Test-Path $helperRcPath)) {
        $appRc = Get-Content $appRcPath -Raw | ConvertFrom-Json
        $helperRc = Get-Content $helperRcPath -Raw | ConvertFrom-Json
        if ($appRc.runtimeOptions.includedFrameworks) {
            $coreFramework = $appRc.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq "Microsoft.NETCore.App" }
            if ($coreFramework) {
                $helperRc.runtimeOptions.PSObject.Properties.Remove("framework")
                $helperRc.runtimeOptions.PSObject.Properties.Remove("frameworks")
                $helperRc.runtimeOptions | Add-Member -NotePropertyName "includedFrameworks" -NotePropertyValue @($coreFramework) -Force
                $helperRc | ConvertTo-Json -Depth 10 | Set-Content -Path $helperRcPath -Encoding UTF8
            }
        }
    }
}
finally {
    if (Test-Path $helperStageDir) {
        Remove-Item -Path $helperStageDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Write-Host "4. Removing non-win-x64 native runtimes, unused locales, and debug symbols..."
$pluginsDir = Join-Path $OutputDir "Plugins"
if (Test-Path $pluginsDir) {
    Get-ChildItem -Path $pluginsDir -Directory -Recurse |
        Where-Object { $_.Parent.Name -eq "runtimes" -and $_.Name -ne "win-x64" } |
        ForEach-Object { Remove-Item -Path $_.FullName -Recurse -Force }
}

$keepLocales = @("en", "vi")
$knownSatelliteLocales = @("cs", "de", "es", "fr", "it", "ja", "ko", "pl", "pt-BR", "ru", "tr", "zh-Hans", "zh-Hant")
foreach ($loc in $knownSatelliteLocales) {
    if ($keepLocales -notcontains $loc) {
        $locDir = Join-Path $OutputDir $loc
        if (Test-Path $locDir) {
            Remove-Item -Path $locDir -Recurse -Force
        }
    }
}

Get-ChildItem -Path $OutputDir -Recurse -Filter "*.pdb" | Remove-Item -Force -ErrorAction SilentlyContinue

$totalMb = (Get-ChildItem -Path $OutputDir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Publish completed at: {0} ({1:N2} MB)" -f $OutputDir, $totalMb)
