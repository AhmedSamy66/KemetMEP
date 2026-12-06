<#
  Builds EVERY project under .\src for every Revit version and packs everything into ONE installer.

  Requirements
    - .NET SDK 8 (dotnet)
    - Inno Setup 6  (https://jrsoftware.org/isdl.php)  - only for the installer step
    - Each Revit version you want in the installer must be installed on THIS machine
      (the build references its RevitAPI.dll / RevitAPIUI.dll). Versions that are not installed are skipped.

  Usage
    .\build-installer.ps1                         # 2023, 2024, 2025, 2026
    .\build-installer.ps1 -Versions 2024,2026     # only these
    .\build-installer.ps1 -NoInstaller            # only build into .\dist\<version>\
    .\build-installer.ps1 -RevitRoot 'D:\Autodesk'   # if Revit is not in C:\Program Files\Autodesk
#>
param(
    [string[]] $Versions = @('2023', '2024', '2025', '2026'),
    [string]   $RevitRoot = (Join-Path $env:ProgramFiles 'Autodesk'),
    [switch]   $NoInstaller
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$hostDll = 'MEPPanel.dll'
$dist = Join-Path $PSScriptRoot 'dist'
$projects = @(Get-ChildItem (Join-Path $PSScriptRoot 'src') -Recurse -Filter '*.csproj')
if ($projects.Count -eq 0) { throw 'No projects found under .\src' }

# The product version lives in Directory.Build.props (<Version>)
$props = Join-Path $PSScriptRoot 'Directory.Build.props'
$version = ([xml](Get-Content $props)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = '1.0.0' }

if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

$built = @()
foreach ($v in $Versions) {
    $revitPath = Join-Path $RevitRoot "Revit $v\"
    if (-not (Test-Path (Join-Path $revitPath 'RevitAPI.dll'))) {
        Write-Warning "Revit $v not found in '$revitPath' - skipped."
        continue
    }

    $outDir = Join-Path $dist $v
    foreach ($project in $projects) {
        Write-Host "== Revit $v : $($project.BaseName) ==" -ForegroundColor Cyan
        # --no-incremental: Revit 2023/2024 share net48 and 2025/2026 share net8, so never reuse old outputs.
        # Paths can contain spaces ("Program Files"), so they are passed as separate, properly quoted arguments
        # and never end with a backslash (a trailing backslash would swallow the closing quote).
        $dotnetArgs = @(
            'build', $project.FullName,
            '-c', 'Release',
            '--no-incremental',
            "-p:RevitVersion=$v",
            "-p:RevitInstallDir=$($revitPath.TrimEnd('\'))",
            '-p:SkipDeploy=true',
            '--output', $outDir
        )
        & dotnet @dotnetArgs
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $($project.BaseName) for Revit $v" }
    }

    if (-not (Test-Path (Join-Path $outDir $hostDll))) { throw "$hostDll was not produced for Revit $v" }
    $built += $v
}

if ($built.Count -eq 0) { throw 'Nothing was built.' }
Write-Host "Built: $($built -join ', ')  ->  $dist" -ForegroundColor Green

if ($NoInstaller) { return }

$iscc = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) was not found. Install it from https://jrsoftware.org/isdl.php or use -NoInstaller.' }

$defines = @("/DAppVersion=$version") + ($built | ForEach-Object { "/DHas$_" })
Write-Host "== Building the installer ==" -ForegroundColor Cyan
& $iscc @defines (Join-Path $PSScriptRoot 'installer\KemetMEP.iss')
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }

Write-Host "Installer: $(Join-Path $PSScriptRoot "installer\output\KemetMEP-Setup-$version.exe")" -ForegroundColor Green
