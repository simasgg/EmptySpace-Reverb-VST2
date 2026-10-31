<#
.SYNOPSIS
    Loads the built (or installed) plugins the way a native host does, without a DAW: the VST2
    plugin through its bridge, the VST3 module through Steinberg's validator.

.DESCRIPTION
    VST2 (a .dll): LoadLibraryEx on the native bridge -> GetProcAddress("VSTPluginMain") -> call it
    with an audioMaster callback -> check the returned AEffect* carries the 'VstP' magic and all 14
    parameters.

    VST3 (a .vst3 bundle folder or file): the module is handed to Steinberg's own validator (the
    VST3 SDK's conformance suite, as NPlug.Validator ships it in nplug_validator.dll), which loads
    NPlug's proxy, lets it boot .NET and runs every test against the module. -Extensive runs the
    validator's long suite too. The full report is saved to -ReportFolder (%TEMP% by default).

    This must run under **Windows PowerShell 5.1**, which is a .NET *Framework* process: CoreCLR is
    not already loaded there, so the plugins' own loaders (VST.NET's ijwhost, NPlug's hostfxr proxy)
    have to locate the runtime and boot it, exactly as FL Studio makes them. (Under PowerShell 7 a
    CoreCLR is already in-process and the test would prove less; the script relaunches itself under
    5.1 if started there.)

    Each plugin runs in its own process unless -SameProcess is given; then the listed plugins load
    one after the other into one process, in the order given — the coexistence check for a DAW with
    both formats (or another .NET plugin, such as Noumenon) open at once. Two VST.NET bridges in one
    process deadlock (a VST.NET limitation), so a same-process list holds at most one VST2 .dll.

    Both loaders find the runtime through DOTNET_ROOT or the machine-wide install registered in
    HKLM\SOFTWARE\dotnet. On a machine with only a user-local SDK (%USERPROFILE%\.dotnet) the script
    sets DOTNET_ROOT to it for this process and says so: a DAW would need the .NET 10 Desktop
    Runtime installed. It is the cheapest end-to-end proof that a build or an installed copy actually
    loads — it catches a missing runtime, a missing VC++ redist, and an incomplete deploy folder or
    bundle.

.EXAMPLE
    .\tools\Test-PluginLoad.ps1                                    # the Release VST2 deploy folder and VST3 bundle
    .\tools\Test-PluginLoad.ps1 -Configuration Debug
    .\tools\Test-PluginLoad.ps1 -Dll "C:\Program Files\Common Files\VST2\EmptySpace\EmptySpace.Plugin.dll"
    .\tools\Test-PluginLoad.ps1 -Dll "C:\Program Files\Common Files\VST3\EmptySpace.vst3" -Extensive
    .\tools\Test-PluginLoad.ps1 -SameProcess                        # both formats in one process
#>
[CmdletBinding()]
param(
    [Alias('Plugin')]
    [string[]]$Dll,
    [string]$Configuration = 'Release',
    [string]$Validator,
    [switch]$Extensive,
    [switch]$SameProcess,
    [string]$ReportFolder = $env:TEMP
)

$ErrorActionPreference = 'Stop'

if (-not $Dll -or $Dll.Count -eq 0)
{
    $Dll = @(
        (Join-Path $PSScriptRoot "..\EmptySpace.Vst2\bin\x64\$Configuration\net10.0-windows\deploy\EmptySpace.Plugin.dll"),
        (Join-Path $PSScriptRoot "..\EmptySpace.Vst3\bin\x64\$Configuration\net10.0-windows\deploy\EmptySpace.vst3")
    )
}
# A parent process hands a same-process list over as one ';'-joined argument.
$Dll = @($Dll | ForEach-Object { $_ -split ';' } | Where-Object { $_ } | ForEach-Object { [IO.Path]::GetFullPath($_) })

function Test-IsVst3([string]$path)
{
    return $path.TrimEnd('\', '/').EndsWith('.vst3', [StringComparison]::OrdinalIgnoreCase)
}

foreach ($path in $Dll)
{
    if (-not (Test-Path $path))
    {
        throw "Plugin not found: $path"
    }
}

# --- the runtime the loaders will look for ------------------------------------------------------

$machineWide = $false
try
{
    $location = (Get-ItemProperty 'HKLM:\SOFTWARE\dotnet\Setup\InstalledVersions\x64' -ErrorAction Stop).InstallLocation
    if ($location -and (Test-Path (Join-Path $location 'host\fxr')))
    {
        $machineWide = $true
    }
}
catch
{
}
if (-not $machineWide -and (Test-Path (Join-Path $env:ProgramFiles 'dotnet\host\fxr')))
{
    $machineWide = $true
}
if (-not $machineWide -and -not $env:DOTNET_ROOT)
{
    $userLocal = Join-Path $env:USERPROFILE '.dotnet'
    if (Test-Path (Join-Path $userLocal 'host\fxr'))
    {
        $env:DOTNET_ROOT = $userLocal
        Write-Warning "No machine-wide .NET runtime is registered. Using DOTNET_ROOT=$userLocal for this process only; a DAW needs the .NET 10 Desktop Runtime (x64) installed."
    }
}

# --- one fresh Windows PowerShell 5.1 process per plugin (or per same-process list) -------------

if ($PSVersionTable.PSEdition -eq 'Core' -or ($Dll.Count -gt 1 -and -not $SameProcess))
{
    $ps51 = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
    $anyFailed = 0
    $groups = if ($SameProcess) { , ($Dll -join ';') } else { $Dll }
    foreach ($one in $groups)
    {
        $names = ($one -split ';' | ForEach-Object { [IO.Path]::GetFileName($_.TrimEnd('\')) }) -join ' + '
        Write-Host ''
        Write-Host "=== $names (fresh Windows PowerShell 5.1 process) ===" -ForegroundColor Cyan
        $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath, '-Configuration', $Configuration, '-ReportFolder', $ReportFolder, '-Dll', $one)
        if ($Extensive)
        {
            $arguments += '-Extensive'
        }
        if ($Validator)
        {
            $arguments += @('-Validator', $Validator)
        }
        if ($SameProcess)
        {
            $arguments += '-SameProcess'
        }
        & $ps51 @arguments
        if ($LASTEXITCODE -ne 0)
        {
            $anyFailed = 1
        }
    }
    Write-Host ''
    if ($anyFailed -eq 0)
    {
        Write-Host "PASS - every plugin loaded$(if ($SameProcess) { ' (all in one process)' } else { ' (each in its own process)' })." -ForegroundColor Green
    }
    else
    {
        Write-Host 'FAIL - at least one plugin did not load; see above.' -ForegroundColor Red
    }
    exit $anyFailed
}

# --- in this process: a minimal VST2 host and Steinberg's validator (C# 5 for the .NET Framework compiler) ---

$source = @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class VstLoad
{
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadLibraryExW(string path, IntPtr reserved, uint flags);
    [DllImport("kernel32", SetLastError = true)]
    public static extern IntPtr GetProcAddress(IntPtr module, string name);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SetDllDirectoryW(string path);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate IntPtr AudioMasterDelegate(IntPtr effect, int opcode, int index, IntPtr value, IntPtr ptr, float opt);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate IntPtr VstMainDelegate(IntPtr audioMaster);

    public static AudioMasterDelegate KeepAlive;

    public static IntPtr AudioMaster(IntPtr effect, int opcode, int index, IntPtr value, IntPtr ptr, float opt)
    {
        if (opcode == 1) return (IntPtr)2400;   // audioMasterVersion
        return IntPtr.Zero;
    }

    public static IntPtr Load(string dll)
    {
        SetDllDirectoryW(System.IO.Path.GetDirectoryName(dll));
        IntPtr module = LoadLibraryExW(dll, IntPtr.Zero, 0x00000008 /* LOAD_WITH_ALTERED_SEARCH_PATH */);
        if (module == IntPtr.Zero)
            throw new Exception("LoadLibraryEx failed, win32=" + Marshal.GetLastWin32Error());

        IntPtr entry = GetProcAddress(module, "VSTPluginMain");
        if (entry == IntPtr.Zero) entry = GetProcAddress(module, "main");
        if (entry == IntPtr.Zero)
            throw new Exception("No VSTPluginMain/main export, win32=" + Marshal.GetLastWin32Error());

        KeepAlive = new AudioMasterDelegate(AudioMaster);
        var main = (VstMainDelegate)Marshal.GetDelegateForFunctionPointer(entry, typeof(VstMainDelegate));
        return main(Marshal.GetFunctionPointerForDelegate(KeepAlive));
    }

    // AEffect layout (x64): magic(4) dispatcher(8@8) process(8) setParameter(8) getParameter(8)
    //                       numPrograms(4@40) numParams(4@44)
    public static int Magic(IntPtr aeffect)     { return Marshal.ReadInt32(aeffect, 0); }
    public static int NumParams(IntPtr aeffect) { return Marshal.ReadInt32(aeffect, 44); }
}

// Steinberg's VST3 validator as NPlug.Validator builds it (nplug_validator.dll, a plain C API): the
// report arrives one character at a time through a callback.
public static class Vst3Validator
{
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadLibraryExW(string path, IntPtr reserved, uint flags);
    [DllImport("kernel32", SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void InitializeDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ValidateDelegate(int argc, IntPtr argv, IntPtr output, IntPtr error);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void CharDelegate(int c);

    private static IntPtr module;
    private static ValidateDelegate validate;
    private static StringBuilder report;
    private static readonly CharDelegate Sink = OnChar;

    private static void OnChar(int c)
    {
        if (report != null) report.Append((char)c);
    }

    public static int Run(string validatorDll, string pluginPath, bool extensive, StringBuilder output)
    {
        if (module == IntPtr.Zero)
        {
            module = LoadLibraryExW(validatorDll, IntPtr.Zero, 0x00000008 /* LOAD_WITH_ALTERED_SEARCH_PATH */);
            if (module == IntPtr.Zero)
                throw new Exception("LoadLibraryEx failed for the validator, win32=" + Marshal.GetLastWin32Error());

            InitializeDelegate initialize = (InitializeDelegate)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module, "nplug_validator_initialize"), typeof(InitializeDelegate));
            initialize();
            validate = (ValidateDelegate)Marshal.GetDelegateForFunctionPointer(GetProcAddress(module, "nplug_validator_validate"), typeof(ValidateDelegate));
        }

        string[] args = extensive ? new string[] { "validator", "-e", pluginPath } : new string[] { "validator", pluginPath };
        IntPtr[] strings = new IntPtr[args.Length];
        IntPtr argv = Marshal.AllocHGlobal(IntPtr.Size * args.Length);
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                strings[i] = Marshal.StringToHGlobalAnsi(args[i]);
                Marshal.WriteIntPtr(argv, i * IntPtr.Size, strings[i]);
            }

            report = output;
            IntPtr sink = Marshal.GetFunctionPointerForDelegate(Sink);
            return validate(args.Length, argv, sink, sink);
        }
        finally
        {
            report = null;
            foreach (IntPtr s in strings)
            {
                if (s != IntPtr.Zero) Marshal.FreeHGlobal(s);
            }
            Marshal.FreeHGlobal(argv);
        }
    }
}
"@

Write-Host "Host   : $([System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription) ($([IntPtr]::Size * 8)-bit)"
Add-Type -TypeDefinition $source -Language CSharp | Out-Null

if (-not $Validator)
{
    $nugetRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }
    $Validator = Join-Path $nugetRoot 'nplug.validator\1.4.1.380\build\win-x64\native\nplug_validator.dll'
    if (-not (Test-Path $Validator))
    {
        $Validator = Join-Path $PSScriptRoot "..\EmptySpace.Vst3.Tests\bin\x64\$Configuration\net10.0-windows\nplug_validator.dll"
    }
}
$Validator = [IO.Path]::GetFullPath($Validator)

$vst2Count = @($Dll | Where-Object { -not (Test-IsVst3 $_) }).Count
if ($vst2Count -gt 1)
{
    Write-Warning "$vst2Count VST2 bridges in one process: VST.NET's second bridge deadlocks while booting .NET; this run will most likely hang."
}

$failures = 0
foreach ($path in $Dll)
{
    Write-Host ''
    Write-Host "Plugin : $path"
    if (Test-IsVst3 $path)
    {
        if (-not (Test-Path $Validator))
        {
            Write-Host "FAIL - the VST3 validator was not found: $Validator (restore EmptySpace.Vst3.Tests, or pass -Validator)" -ForegroundColor Red
            $failures++
            continue
        }

        Write-Host "   validator: $Validator$(if ($Extensive) { ' (extensive)' })"
        $report = New-Object System.Text.StringBuilder
        $started = [DateTime]::UtcNow
        $exitCode = [Vst3Validator]::Run($Validator, $path, [bool]$Extensive, $report)
        $text = $report.ToString()
        $reportFile = Join-Path $ReportFolder ('emptyspace-vst3-validator.txt')
        [IO.File]::WriteAllText($reportFile, $text)
        $result = [regex]::Match($text, 'Result: (\d+) tests passed, (\d+) tests failed')
        # EmptySpace's own module must also have registered as an Fx (FL Studio routes no audio into anything else).
        $ours = [IO.Path]::GetFileName($path.TrimEnd('\')).StartsWith('EmptySpace', [StringComparison]::OrdinalIgnoreCase)
        $passed = $exitCode -eq 0 -and $result.Success -and [int]$result.Groups[2].Value -eq 0 -and [int]$result.Groups[1].Value -gt 0 -and (-not $ours -or $text.Contains('Fx|Reverb'))
        $summary = if ($result.Success) { $result.Value } else { 'no result line' }
        if ($passed)
        {
            Write-Host ("PASS - runtime booted, module validated: {0} ({1:0.0} s; report: {2})." -f $summary, ([DateTime]::UtcNow - $started).TotalSeconds, $reportFile) -ForegroundColor Green
        }
        else
        {
            Write-Host ("FAIL - validator exit code {0}, {1}; report: {2}" -f $exitCode, $summary, $reportFile) -ForegroundColor Red
            Write-Host '       Usually a missing .NET 10 Desktop Runtime (x64) or an incomplete bundle.'
            $failures++
        }
        continue
    }

    try
    {
        $effect = [VstLoad]::Load($path)
    }
    catch
    {
        Write-Host "FAIL - $($_.Exception.Message)" -ForegroundColor Red
        Write-Host '       Usually a missing .NET 10 Desktop Runtime (x64) or VC++ 2015-2022 x64 redist.'
        $failures++
        continue
    }

    if ($effect -eq [IntPtr]::Zero)
    {
        Write-Host 'FAIL - VSTPluginMain returned NULL (the runtime started but the plugin did not).' -ForegroundColor Red
        $failures++
        continue
    }

    # Only EmptySpace's own bridge is held to its 14 parameters; another plugin in a same-process list just has to load.
    $magic = [VstLoad]::Magic($effect)
    $numParams = [VstLoad]::NumParams($effect)
    $ours = [IO.Path]::GetFileName($path).StartsWith('EmptySpace', [StringComparison]::OrdinalIgnoreCase)
    if ($magic -ne 0x56737450 -or ($ours -and $numParams -ne 14))
    {
        Write-Host ("FAIL - AEffect magic 0x{0:X8} (expected 0x56737450 'VstP'), {1} parameters{2}." -f $magic, $numParams, $(if ($ours) { ' (expected 14)' } else { '' })) -ForegroundColor Red
        $failures++
        continue
    }

    Write-Host ("PASS - runtime booted, plugin instantiated: AEffect=0x{0:X}, {1} parameters." -f [Int64]$effect, $numParams) -ForegroundColor Green
}

exit $(if ($failures -eq 0) { 0 } else { 1 })
