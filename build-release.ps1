<#
.SYNOPSIS
    Builds the EmptySpace release artifacts: the end-user installer and a portable zip.

.DESCRIPTION
    1. Builds EmptySpace.Plugin for x64 Release (the plugin is x64-only).
    2. Downloads the bundled prerequisites into installer\redist (cached; gitignored).
    3. Compiles installer\EmptySpace.iss with Inno Setup.
    4. Zips the deploy folder for users who install manually.

    Output lands in dist\. The version comes from <Version> in EmptySpace.Plugin.csproj,
    so that stays the single place it is set.

.EXAMPLE
    .\build-release.ps1
    .\build-release.ps1 -SkipDownload      # reuse whatever is already in installer\redist
#>
[CmdletBinding()]
param(
    [switch]$SkipDownload,
    [switch]$SkipZip
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$pluginProject = Join-Path $root 'EmptySpace.Plugin\EmptySpace.Plugin.csproj'
$deployDir     = Join-Path $root 'EmptySpace.Plugin\bin\x64\Release\net10.0-windows\deploy'
$issFile       = Join-Path $root 'installer\EmptySpace.iss'
$redistDir     = Join-Path $root 'installer\redist'
$distDir       = Join-Path $root 'dist'

# Prerequisites bundled into the installer. Both are permanent Microsoft "latest" redirects.
$prerequisites = @(
    @{ Name = 'VC_redist.x64.exe'
       Url  = 'https://aka.ms/vs/17/release/vc_redist.x64.exe'
       What = 'Visual C++ 2015-2022 Redistributable (x64)' },
    @{ Name = 'windowsdesktop-runtime-win-x64.exe'
       Url  = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe'
       What = '.NET 10 Desktop Runtime (x64)' }
)

function Write-Step($message)
{
    Write-Host ''
    Write-Host "==> $message" -ForegroundColor Cyan
}

function Format-Size($bytes)
{
    return '{0:N1} MB' -f ($bytes / 1MB)
}

# --- version ------------------------------------------------------------------------------

[xml]$csproj = Get-Content $pluginProject
$version = ($csproj.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
if (-not $version)
{
    throw "Could not read <Version> from $pluginProject."
}
$version = $version.Trim()
Write-Step "Building EmptySpace $version"

# --- 1. plugin ----------------------------------------------------------------------------

Write-Step 'Building the plugin (x64 Release)'
& dotnet build $pluginProject -c Release -p:Platform=x64 --nologo -v minimal
if ($LASTEXITCODE -ne 0)
{
    throw "dotnet build failed with exit code $LASTEXITCODE."
}

if (-not (Test-Path $deployDir))
{
    throw "Deploy folder not found: $deployDir"
}

# Release deploy should carry no symbols; the Debug-only copy target can leave them behind
# if the folder was previously built in Debug and the output paths were reused.
Get-ChildItem $deployDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

$bridge = Join-Path $deployDir 'EmptySpace.Plugin.dll'
if (-not (Test-Path $bridge))
{
    throw "The native bridge is missing from the deploy folder: $bridge"
}
$deployBytes = (Get-ChildItem $deployDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
Write-Host ("    deploy: {0} files, {1}" -f (Get-ChildItem $deployDir -Recurse -File).Count, (Format-Size $deployBytes))

# --- 2. prerequisites ---------------------------------------------------------------------

Write-Step 'Preparing bundled prerequisites'
if (-not (Test-Path $redistDir))
{
    New-Item -ItemType Directory -Path $redistDir -Force | Out-Null
}

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

foreach ($prerequisite in $prerequisites)
{
    $target = Join-Path $redistDir $prerequisite.Name
    if (Test-Path $target)
    {
        Write-Host ("    cached   {0} ({1})" -f $prerequisite.Name, (Format-Size (Get-Item $target).Length))
        continue
    }
    if ($SkipDownload)
    {
        throw "$($prerequisite.Name) is missing from $redistDir and -SkipDownload was given."
    }

    Write-Host "    download $($prerequisite.What)..."
    $progressPreferenceBefore = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue'      # Invoke-WebRequest is ~10x faster without it
    try
    {
        Invoke-WebRequest -Uri $prerequisite.Url -OutFile $target -UseBasicParsing
    }
    finally
    {
        $ProgressPreference = $progressPreferenceBefore
    }
    Write-Host ("    saved    {0} ({1})" -f $prerequisite.Name, (Format-Size (Get-Item $target).Length))
}

# --- 3. installer ---------------------------------------------------------------------------

Write-Step 'Compiling the installer'
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc)
{
    throw "Inno Setup 6 not found. Install it with:  winget install --id JRSoftware.InnoSetup"
}

if (-not (Test-Path $distDir))
{
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

& $iscc "/Q" "/DAppVersion=$version" "/DDeployDir=$deployDir" "/DRedistDir=$redistDir" "/DOutputDir=$distDir" $issFile
if ($LASTEXITCODE -ne 0)
{
    throw "ISCC failed with exit code $LASTEXITCODE."
}

$setupExe = Join-Path $distDir "EmptySpace-$version-Setup.exe"
if (-not (Test-Path $setupExe))
{
    throw "The installer was not produced: $setupExe"
}

# --- 4. portable zip -------------------------------------------------------------------------

$zipPath = Join-Path $distDir "EmptySpace-$version-VST2-portable.zip"
if (-not $SkipZip)
{
    Write-Step 'Packing the portable zip'
    if (Test-Path $zipPath)
    {
        Remove-Item $zipPath -Force
    }

    # Stage under an "EmptySpace" folder so the zip extracts into a named folder, not loose DLLs.
    $stage = Join-Path ([IO.Path]::GetTempPath()) ("EmptySpace-zip-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path (Join-Path $stage 'EmptySpace') -Force | Out-Null
    try
    {
        Copy-Item (Join-Path $deployDir '*') (Join-Path $stage 'EmptySpace') -Recurse
        Compress-Archive -Path (Join-Path $stage 'EmptySpace') -DestinationPath $zipPath
    }
    finally
    {
        Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# --- summary ----------------------------------------------------------------------------------

Write-Step 'Done'
Get-ChildItem $distDir -File | Where-Object { $_.Name -like "*$version*" } | ForEach-Object {
    Write-Host ("    {0}  ({1})" -f $_.Name, (Format-Size $_.Length))
}
Write-Host ''
Write-Host "    Upload these to:  https://github.com/simasgg/EmptySpace-Reverb-VST2/releases" -ForegroundColor DarkGray
