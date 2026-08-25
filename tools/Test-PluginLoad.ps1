<#
.SYNOPSIS
    Loads the built (or installed) plugin the way a native VST2 host does, without a DAW.

.DESCRIPTION
    LoadLibraryEx on the native bridge -> GetProcAddress("VSTPluginMain") -> call it with an
    audioMaster callback -> check the returned AEffect* carries the 'VstP' magic.

    This must run under **Windows PowerShell 5.1**, which is a .NET *Framework* process: CoreCLR is
    not already loaded there, so ijwhost has to locate hostfxr and boot the runtime itself, exactly
    as FL Studio makes it. (Under PowerShell 7 a CoreCLR is already in-process and the test would
    prove less; the script relaunches itself under 5.1 if started there.)

    It is the cheapest end-to-end proof that a deploy folder or an installed copy actually loads --
    it catches a missing runtime, a missing VC++ redist, and an incomplete deploy folder.

.EXAMPLE
    .\tools\Test-PluginLoad.ps1
    .\tools\Test-PluginLoad.ps1 -Dll "C:\Program Files\Common Files\VST2\EmptySpace\EmptySpace.Plugin.dll"
#>
[CmdletBinding()]
param(
    [string]$Dll
)

$ErrorActionPreference = 'Stop'

if (-not $Dll)
{
    $Dll = Join-Path $PSScriptRoot '..\EmptySpace.Plugin\bin\x64\Release\net10.0-windows\deploy\EmptySpace.Plugin.dll'
}
$Dll = [IO.Path]::GetFullPath($Dll)
if (-not (Test-Path $Dll))
{
    throw "Plugin not found: $Dll"
}

# Re-launch under Windows PowerShell 5.1 so the runtime bootstrap is actually exercised.
if ($PSVersionTable.PSEdition -eq 'Core')
{
    $ps51 = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
    Write-Host "Relaunching under Windows PowerShell 5.1 (.NET Framework host)..."
    & $ps51 -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Dll $Dll
    exit $LASTEXITCODE
}

$source = @"
using System;
using System.Runtime.InteropServices;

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
"@

Write-Host "Host   : $([System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription) ($([IntPtr]::Size * 8)-bit)"
Write-Host "Plugin : $Dll"
Write-Host ''

Add-Type -TypeDefinition $source -Language CSharp | Out-Null

try
{
    $effect = [VstLoad]::Load($Dll)
}
catch
{
    Write-Host "FAIL - $($_.Exception.Message)" -ForegroundColor Red
    Write-Host '       Usually a missing .NET 10 Desktop Runtime (x64) or VC++ 2015-2022 x64 redist.'
    exit 1
}

if ($effect -eq [IntPtr]::Zero)
{
    Write-Host 'FAIL - VSTPluginMain returned NULL (the runtime started but the plugin did not).' -ForegroundColor Red
    exit 2
}

$magic = [VstLoad]::Magic($effect)
$numParams = [VstLoad]::NumParams($effect)
if ($magic -ne 0x56737450)
{
    Write-Host ("FAIL - bad AEffect magic 0x{0:X8}, expected 0x56737450 ('VstP')." -f $magic) -ForegroundColor Red
    exit 3
}

Write-Host ("PASS - runtime booted, plugin instantiated: AEffect=0x{0:X}, {1} parameters." -f [Int64]$effect, $numParams) -ForegroundColor Green
exit 0
