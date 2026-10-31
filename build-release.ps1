<#
.SYNOPSIS
    Builds the EmptySpace release artifacts: the end-user installer, the portable zips and the
    release notes.

.DESCRIPTION
    1. Builds the solution for x64 Release - the build lays out the VST2 deploy folder and the
       VST3 bundle.
    2. Runs both test suites (Steinberg's VST3 validator included) and loads the Release plugins
       natively with tools\Test-PluginLoad.ps1, each on its own and both in one process
       (skip with -SkipTests).
    3. With -SignCommand, signs our binaries (the installer is signed as ISCC writes it).
    4. Downloads the bundled prerequisites into installer\redist (cached; gitignored).
    5. Compiles installer\EmptySpace.iss with Inno Setup 6.
    6. Packs the portable zips (VST3, VST2), each with the licences.
    7. Writes RELEASE-NOTES-<version>.md, the text for the GitHub release: the lead of the version's
       CHANGELOG.md section (the text above its first ### heading; the ### sections under it are
       the full record and stay out), with the file sizes and SHA-256 hashes appended.
    8. With -TestInstall, compiles a sandboxed variant of the installer and installs it silently
       into a temporary folder (no elevation, nothing outside that folder) twice: both plugins over
       what a 1.1 install leaves (its uninstaller inside the VST2 folder, which must go), then the
       VST3 alone over a 1.1 VST2 folder (which must go too). Checks the layout, loads the installed
       plugins with tools\Test-PluginLoad.ps1, uninstalls (also when a check failed) and checks that
       nothing is left.

    Output lands in dist\<version>\, one folder per version. The version comes from <Version> in
    Directory.Build.props, the single place it is set.

.PARAMETER RefreshDownloads
    Downloads the two redistributables again instead of using the copies cached in
    installer\redist (after Microsoft ships a newer runtime).

.PARAMETER NoVst2
    Leaves the VST2 plugin out of the installer and the zips: only the VST3 ships.

.PARAMETER SignCommand
    Signs our binaries and the installer with Authenticode: a command line with $f where the file
    name goes, for example 'signtool sign /fd sha256 /tr http://timestamp.digicert.com /td sha256 /a $f'.
    Without it the release is unsigned and SmartScreen warns on first run.

.EXAMPLE
    .\build-release.ps1
    .\build-release.ps1 -RefreshDownloads -TestInstall
    .\build-release.ps1 -SkipDownload -SkipTests     # reuse installer\redist, skip the test suites
#>
[CmdletBinding()]
param(
    [switch]$SkipDownload,
    [switch]$RefreshDownloads,
    [switch]$SkipTests,
    [switch]$SkipZip,
    [switch]$NoVst2,
    [switch]$TestInstall,
    [string]$SignCommand
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$solution     = Join-Path $root 'EmptySpace.slnx'
$vst3Bundle   = Join-Path $root 'EmptySpace.Vst3\bin\x64\Release\net10.0-windows\deploy\EmptySpace.vst3'
$vst2Deploy   = Join-Path $root 'EmptySpace.Vst2\bin\x64\Release\net10.0-windows\deploy'
$installerDir = Join-Path $root 'installer'
$issFile      = Join-Path $installerDir 'EmptySpace.iss'
$licensesDir  = Join-Path $installerDir 'licenses'
$redistDir    = Join-Path $installerDir 'redist'
$distRoot     = Join-Path $root 'dist'
$changelog    = Join-Path $root 'CHANGELOG.md'
$loadTest     = Join-Path $root 'tools\Test-PluginLoad.ps1'
$ps51         = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"

# Prerequisites bundled into the installer. Both are permanent Microsoft "latest" redirects.
$prerequisites = @(
    @{ Name = 'windowsdesktop-runtime-win-x64.exe'
       Url  = 'https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe'
       What = '.NET 10 Desktop Runtime (x64)' },
    # The v14 channel, not Visual Studio 2022's (aka.ms/vs/17 still serves 14.44): VST.NET's
    # bridge is linked with the 14.5x toolset and needs a runtime at least that new.
    @{ Name = 'VC_redist.x64.exe'
       Url  = 'https://aka.ms/vc14/vc_redist.x64.exe'
       What = 'Visual C++ v14 Redistributable (x64)' }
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

function Invoke-Checked([string]$what, [scriptblock]$command)
{
    & $command
    if ($LASTEXITCODE -ne 0)
    {
        throw "$what failed with exit code $LASTEXITCODE."
    }
}

# The SDK may be a user-local install that is not on PATH, and a machine-wide dotnet.exe may be a
# runtime-only muxer: take the first candidate that actually has a .NET 10 SDK.
function Find-Dotnet
{
    $candidates = @()
    if ($env:DOTNET_ROOT)
    {
        $candidates += Join-Path $env:DOTNET_ROOT 'dotnet.exe'
    }
    $onPath = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($onPath)
    {
        $candidates += $onPath.Source
    }
    $candidates += Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
    $candidates += Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'

    foreach ($candidate in $candidates)
    {
        if (-not (Test-Path $candidate))
        {
            continue
        }
        $sdks = & $candidate --list-sdks 2>$null
        if ($sdks | Where-Object { $_ -match '^10\.' })
        {
            return $candidate
        }
    }
    throw 'No .NET 10 SDK found (looked at DOTNET_ROOT, PATH, %USERPROFILE%\.dotnet and Program Files).'
}

function Find-Iscc
{
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc)
    {
        throw 'Inno Setup 6 not found. Install it with:  winget install --id JRSoftware.InnoSetup -e'
    }
    return $iscc
}

function Remove-Symbols([string]$folder)
{
    Get-ChildItem $folder -Recurse -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force
}

function Assert-File([string]$path, [string]$what)
{
    if (-not (Test-Path $path))
    {
        throw "$what is missing: $path"
    }
}

# Our own binaries - our assemblies and the plugin entry points named after us - are signed;
# third-party DLLs stay as their vendors shipped them.
function Invoke-Sign([string[]]$folders)
{
    foreach ($folder in $folders)
    {
        $files = Get-ChildItem $folder -Recurse -File | Where-Object { $_.Name -like 'EmptySpace*' -and $_.Extension -in '.dll', '.vst3', '.vst2' }
        foreach ($file in $files)
        {
            Write-Host "    sign     $($file.Name)"
            Invoke-Checked "Signing $($file.Name)" { Invoke-Expression ($SignCommand.Replace('$f', "`"$($file.FullName)`"")) }
        }
    }
}

function New-Zip([string]$zipPath, [hashtable]$layout)
{
    if (Test-Path $zipPath)
    {
        Remove-Item $zipPath -Force
    }

    # Staged under named folders so the zip extracts into them, not into loose DLLs.
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('emptyspace-zip-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    try
    {
        foreach ($target in $layout.Keys)
        {
            $destination = Join-Path $stage $target
            New-Item -ItemType Directory -Path $destination -Force | Out-Null
            Copy-Item (Join-Path $layout[$target] '*') $destination -Recurse
        }
        Remove-Symbols $stage
        Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zipPath
    }
    finally
    {
        Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# The release note is the lead of the version's CHANGELOG.md section: the text above its first ###
# heading. The ### sections under it (Added, Changed, Fixed, ...) are the full record.
function Get-ReleaseNotes([string]$version)
{
    if (-not (Test-Path $changelog))
    {
        return "EmptySpace $version"
    }
    $lines = Get-Content $changelog -Encoding UTF8
    $start = -1
    for ($i = 0; $i -lt $lines.Count; $i++)
    {
        if ($lines[$i] -match "^## \[?$([regex]::Escape($version))\]?(\s|$)")
        {
            $start = $i + 1
            break
        }
    }
    if ($start -lt 0)
    {
        Write-Warning "CHANGELOG.md has no section for $version."
        return "EmptySpace $version"
    }
    $end = $lines.Count
    for ($i = $start; $i -lt $lines.Count; $i++)
    {
        if ($lines[$i] -match '^###? ')
        {
            $end = $i
            break
        }
    }
    $lead = if ($start -lt $end) { (($lines[$start..($end - 1)]) -join "`n").Trim() } else { '' }
    if (-not $lead)
    {
        Write-Warning "The CHANGELOG.md section for $version has no text above its first ### heading."
        return "EmptySpace $version"
    }
    return $lead
}

function Invoke-LoadTest([string]$what, [string[]]$plugins, [switch]$SameProcess)
{
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $loadTest, '-Dll', ($plugins -join ';'))
    if ($SameProcess)
    {
        $arguments += '-SameProcess'
    }
    Invoke-Checked $what { & $ps51 @arguments }
}

# --- version ----------------------------------------------------------------------------------

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup.Version | Where-Object { $_ }) | Select-Object -First 1
if (-not $version)
{
    throw 'Could not read <Version> from Directory.Build.props.'
}
$version = $version.Trim()
$distDir = Join-Path $distRoot $version      # one folder per version, so releases never mix
$includeVst2 = -not $NoVst2
$dotnet = Find-Dotnet
Write-Step "Building EmptySpace $version  (dotnet: $dotnet)"

# --- 1. build ---------------------------------------------------------------------------------

Write-Step 'Building the solution (x64 Release)'
Invoke-Checked 'dotnet build' { & $dotnet build $solution -c Release --nologo -v minimal }

# Release folders should carry no symbols; a Debug build reusing the output paths can leave them.
Remove-Symbols $vst3Bundle
Remove-Symbols $vst2Deploy
Assert-File (Join-Path $vst3Bundle 'Contents\x86_64-win\EmptySpace.vst3') 'The VST3 proxy'
Assert-File (Join-Path $vst3Bundle 'Contents\x86_64-win\EmptySpace.dll') 'The VST3 assembly'
Assert-File (Join-Path $vst3Bundle 'Contents\x86_64-win\EmptySpace.runtimeconfig.json') 'The VST3 runtimeconfig'
$vst2Bridge = Join-Path $vst2Deploy 'EmptySpace.Plugin.dll'
if ($includeVst2)
{
    Assert-File $vst2Bridge 'The VST2 bridge'
}
foreach ($folder in @($vst3Bundle) + $(if ($includeVst2) { @($vst2Deploy) } else { @() }))
{
    $files = Get-ChildItem $folder -Recurse -File
    Write-Host ("    {0,-70} {1,3} files, {2}" -f $folder.Substring($root.Length + 1), $files.Count, (Format-Size ($files | Measure-Object -Property Length -Sum).Sum))
}

# --- 2. tests ---------------------------------------------------------------------------------

if (-not $SkipTests)
{
    Write-Step 'Running the test suites'
    Invoke-Checked 'EmptySpace.Tests' { & $dotnet test (Join-Path $root 'EmptySpace.Tests\EmptySpace.Tests.csproj') -c Release --nologo -v quiet }
    Invoke-Checked 'EmptySpace.Vst3.Tests' { & $dotnet test (Join-Path $root 'EmptySpace.Vst3.Tests\EmptySpace.Vst3.Tests.csproj') -c Release -p:Platform=x64 --nologo -v quiet }

    Write-Step 'Loading the Release plugins natively (tools\Test-PluginLoad.ps1)'
    $plugins = @($vst3Bundle)
    if ($includeVst2)
    {
        $plugins += $vst2Bridge
    }
    Invoke-LoadTest 'Test-PluginLoad' $plugins
    if ($includeVst2)
    {
        Invoke-LoadTest 'Test-PluginLoad (both formats in one process)' $plugins -SameProcess
    }
}

# --- 3. sign ----------------------------------------------------------------------------------

if ($SignCommand)
{
    Write-Step 'Signing our binaries'
    $signed = @($vst3Bundle)
    if ($includeVst2)
    {
        $signed += $vst2Deploy
    }
    Invoke-Sign $signed
}

# --- 4. prerequisites -------------------------------------------------------------------------

Write-Step 'Preparing bundled prerequisites'
if (-not (Test-Path $redistDir))
{
    New-Item -ItemType Directory -Path $redistDir -Force | Out-Null
}

[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

foreach ($prerequisite in $prerequisites)
{
    $target = Join-Path $redistDir $prerequisite.Name
    if ($RefreshDownloads -and (Test-Path $target))
    {
        Remove-Item $target -Force
    }
    if (Test-Path $target)
    {
        Write-Host ("    cached   {0} {1} ({2})" -f $prerequisite.Name, (Get-Item $target).VersionInfo.FileVersion, (Format-Size (Get-Item $target).Length))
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
    Write-Host ("    saved    {0} {1} ({2})" -f $prerequisite.Name, (Get-Item $target).VersionInfo.FileVersion, (Format-Size (Get-Item $target).Length))
}

# --- 5. installer -----------------------------------------------------------------------------

Write-Step 'Compiling the installer'
$iscc = Find-Iscc
if (-not (Test-Path $distDir))
{
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

# Whatever an earlier run left for this version goes, so the notes list only what this run made.
Get-ChildItem $distDir -File | Where-Object { $_.Name -like "EmptySpace-$version-*" -or $_.Name -eq "RELEASE-NOTES-$version.md" } | Remove-Item -Force

$artifacts = @()
$defines = @(
    "/DAppVersion=$version",
    "/DVst3Bundle=$vst3Bundle",
    "/DVst2Dir=$vst2Deploy",
    "/DLicensesDir=$licensesDir",
    "/DRedistDir=$redistDir"
)
if ($includeVst2)
{
    $defines += '/DIncludeVst2'
}

# The sign tool's name and its command travel together, and only to the real installer: the
# sandboxed build for -TestInstall is never signed.
$signArguments = @()
if ($SignCommand)
{
    $signArguments += '/DSignTool=emptyspace', "/Semptyspace=$SignCommand"
}

Invoke-Checked 'ISCC' { & $iscc '/Q' @defines @signArguments "/DOutputDir=$distDir" $issFile }
$setupExe = Join-Path $distDir "EmptySpace-$version-Setup.exe"
Assert-File $setupExe 'The installer'
$artifacts += $setupExe

# --- 6. portable zips -------------------------------------------------------------------------

if (-not $SkipZip)
{
    Write-Step 'Packing the portable zips'
    $zip = Join-Path $distDir "EmptySpace-$version-VST3-portable.zip"
    New-Zip $zip @{ 'EmptySpace.vst3' = $vst3Bundle; 'EmptySpace.vst3\Contents\Resources\Licenses' = $licensesDir }
    $artifacts += $zip

    if ($includeVst2)
    {
        $zip = Join-Path $distDir "EmptySpace-$version-VST2-portable.zip"
        New-Zip $zip @{ 'EmptySpace' = $vst2Deploy; 'EmptySpace\Licenses' = $licensesDir }
        $artifacts += $zip
    }
}

# --- 7. release notes -------------------------------------------------------------------------

Write-Step 'Writing the release notes'
$table = @('', '## Files', '', '| File | Size | SHA-256 |', '|---|---|---|')
foreach ($artifact in ($artifacts | ForEach-Object { Get-Item $_ } | Sort-Object Name))
{
    $hash = (Get-FileHash $artifact.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $table += "| ``$($artifact.Name)`` | $(Format-Size $artifact.Length) | ``$hash`` |"
}
$notesPath = Join-Path $distDir "RELEASE-NOTES-$version.md"
$notes = (Get-ReleaseNotes $version) + "`n" + ($table -join "`n") + "`n"
[IO.File]::WriteAllText($notesPath, $notes, (New-Object Text.UTF8Encoding $false))
Write-Host "    $notesPath"

# --- 8. sandboxed install test ----------------------------------------------------------------

if ($TestInstall)
{
    Write-Step 'Testing the installer in a sandbox'
    $sandbox = Join-Path ([IO.Path]::GetTempPath()) ('emptyspace-install-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    $sandboxOut = Join-Path $sandbox 'setup'
    New-Item -ItemType Directory -Path $sandboxOut -Force | Out-Null
    Invoke-Checked 'ISCC (sandbox)' { & $iscc '/Q' @defines "/DSandbox=$sandbox" "/DOutputDir=$sandboxOut" '/FEmptySpace-sandbox-setup' $issFile }

    $app = Join-Path $sandbox 'Program Files\EmptySpace'
    $uninstaller = Join-Path $app 'unins000.exe'
    $bundle = Join-Path $sandbox 'Common Files\VST3\EmptySpace.vst3'
    $vst2Folder = Join-Path $sandbox 'Common Files\VST2\EmptySpace'
    $installedBridge = Join-Path $vst2Folder 'EmptySpace.Plugin.dll'

    $runs = @()
    if ($includeVst2)
    {
        # Both plugins over a 1.1 install: its uninstaller sat inside the VST2 folder and must go.
        $runs += @{ Components = 'vst3,vst2'; Seed = @((Join-Path $vst2Folder 'unins000.exe'), (Join-Path $vst2Folder 'unins000.dat')); Gone = @((Join-Path $vst2Folder 'unins000.exe'), (Join-Path $vst2Folder 'unins000.dat')); Vst2 = $true }
    }
    # The VST3 alone over a 1.1 VST2 folder: an upgrade that unticks the VST2 removes the old copy.
    $runs += @{ Components = 'vst3'; Seed = @((Join-Path $vst2Folder 'EmptySpace.Plugin.dll'), (Join-Path $vst2Folder 'unins000.dat')); Gone = @($vst2Folder); Vst2 = $false }

    try
    {
        foreach ($run in $runs)
        {
            Write-Host "    install  components: $($run.Components)"
            foreach ($file in $run.Seed)
            {
                New-Item -ItemType Directory -Path (Split-Path $file) -Force | Out-Null
                Set-Content -Path $file -Value 'left by EmptySpace 1.1'
            }

            $log = Join-Path $sandboxOut "install-$($run.Components.Replace(',', '-')).log"
            $process = Start-Process (Join-Path $sandboxOut 'EmptySpace-sandbox-setup.exe') -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"", "/COMPONENTS=`"$($run.Components)`"" -Wait -PassThru
            if ($process.ExitCode -ne 0)
            {
                throw "The sandboxed install failed with exit code $($process.ExitCode); see $log."
            }

            $expected = @($uninstaller, (Join-Path $app 'Licenses\THIRD-PARTY-NOTICES.txt'), (Join-Path $bundle 'Contents\x86_64-win\EmptySpace.vst3'), (Join-Path $bundle 'Contents\x86_64-win\EmptySpace.dll'))
            $plugins = @($bundle)
            if ($run.Vst2)
            {
                $expected += $installedBridge
                $plugins += $installedBridge
            }
            foreach ($path in $expected)
            {
                Assert-File $path 'An installed file'
            }
            foreach ($path in $run.Gone)
            {
                if (Test-Path $path)
                {
                    throw "The install left what a 1.1 install put there: $path"
                }
            }
            if (Get-ChildItem $sandbox -Recurse -Filter *.pdb -ErrorAction SilentlyContinue)
            {
                throw 'The install shipped debug symbols.'
            }

            $installed = Get-ChildItem $sandbox -Recurse -File | Where-Object { $_.FullName -notlike "$sandboxOut*" }
            Write-Host ("    installed {0} files, {1}; the 1.1 leftovers went" -f $installed.Count, (Format-Size ($installed | Measure-Object -Property Length -Sum).Sum))
            Invoke-LoadTest 'Test-PluginLoad (installed)' $plugins

            # The uninstaller copies itself to %TEMP% and returns at once; wait for the folder to go.
            Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
            $deadline = (Get-Date).AddSeconds(60)
            while ((Test-Path $uninstaller) -and (Get-Date) -lt $deadline)
            {
                Start-Sleep -Milliseconds 500
            }
            $left = Get-ChildItem $sandbox -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notlike "$sandboxOut*" }
            if ($left)
            {
                throw "The uninstaller left files behind: $(($left | Select-Object -First 5 | ForEach-Object { $_.FullName }) -join ', ')"
            }
            Write-Host '    uninstalled cleanly'
        }
    }
    finally
    {
        if (Test-Path $uninstaller)
        {
            Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
        }
    }

    Remove-Item $sandbox -Recurse -Force -ErrorAction SilentlyContinue
}

# --- summary ----------------------------------------------------------------------------------

Write-Step "Done: $distDir"
Get-ChildItem $distDir -File | ForEach-Object {
    Write-Host ("    {0}  ({1})" -f $_.Name, (Format-Size $_.Length))
}
Write-Host ''
Write-Host '    Upload these to:  https://github.com/simasgg/EmptySpace/releases' -ForegroundColor DarkGray
