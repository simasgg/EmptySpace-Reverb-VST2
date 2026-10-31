; EmptySpace - Inno Setup script for the end-user installer.
;
; One offline .exe that installs, as the user picks:
;
;   * the VST3 plugin                   -> {commoncf64}\VST3\EmptySpace.vst3, the folder every VST3
;                                          host scans (FL Studio included)
;   * the VST2 plugin                   -> {commoncf64}\VST2\EmptySpace, a folder FL Studio scans by
;                                          default
;   * the licences and the uninstaller  -> {commonpf64}\EmptySpace
;
; Both plugins are ticked by default: projects saved with EmptySpace 1.1 use the VST2, and the two
; formats are separate plugins to a host (projects do not migrate between them). The same AppId as
; 1.1 makes this an in-place upgrade; 1.1 kept its uninstaller inside the VST2 folder, so that copy
; is deleted (the new one lives in {app}).
;
; and silently installs what is missing of the two prerequisites (both embedded, so no internet is
; needed at install time):
;
;   * .NET 10 Desktop Runtime (x64) - both plugins are framework-dependent. A self-contained or
;     app-local runtime is NOT an option: VST.NET's ijwhost calls hostfxr_initialize_for_runtime_config,
;     which rejects self-contained configs (0x80008093), and both it and NPlug's VST3 proxy find
;     hostfxr through the machine-wide install registered under
;     HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\x64. Verified empirically, 2026-08-25.
;   * Visual C++ v14 Redistributable (x64) - only for the VST2 plugin: VST.NET's native bridge imports
;     VCRUNTIME140.dll and is linked with a recent toolset, so the installed runtime must be at least
;     the bundled redistributable's version (which the compiler reads from the file). NPlug's VST3
;     proxy is statically linked and needs nothing.
;
; Build it with build-release.ps1 in the repository root, which passes the defines below
; (IncludeVst2 unless -NoVst2). Two more exist for testing: Sandbox=<folder> installs everything
; under that folder without elevation and with an AppId of its own, so it never meets a real
; installation; ForcePrerequisites runs the redistributable installers even when present.

#define AppName       "EmptySpace"
#define AppPublisher  "EmptySpace"
#define AppUrl        "https://github.com/simasgg/EmptySpace"

#ifndef AppVersion
  #define AppVersion  "1.2.0"
#endif
#ifndef Vst3Bundle
  #define Vst3Bundle  "..\EmptySpace.Vst3\bin\x64\Release\net10.0-windows\deploy\EmptySpace.vst3"
#endif
#ifndef Vst2Dir
  #define Vst2Dir     "..\EmptySpace.Vst2\bin\x64\Release\net10.0-windows\deploy"
#endif
#ifndef LicensesDir
  #define LicensesDir "licenses"
#endif
#ifndef RedistDir
  #define RedistDir   "redist"
#endif
#ifndef OutputDir
  #define OutputDir   "..\dist\" + AppVersion
#endif

#define DotNetExe     "windowsdesktop-runtime-win-x64.exe"
#define VcRedistExe   "VC_redist.x64.exe"

#ifdef IncludeVst2
  #if Pos(":", RedistDir) == 0
    #define VcRedistPath AddBackslash(SourcePath) + RedistDir + "\" + VcRedistExe
  #else
    #define VcRedistPath AddBackslash(RedistDir) + VcRedistExe
  #endif
  #define VcRedistVersion GetVersionNumbersString(VcRedistPath)
  #if VcRedistVersion == ""
    #error The bundled Visual C++ redistributable has no version number: check RedistDir.
  #endif
#endif

#ifdef Sandbox
  #define ProgramRoot Sandbox + "\Program Files"
  #define CommonRoot  Sandbox + "\Common Files"
#else
  #define ProgramRoot "{commonpf64}"
  #define CommonRoot  "{commoncf64}"
#endif

[Setup]
#ifdef Sandbox
AppId={{2EC8EF9F-C4CE-4A94-B8FD-8A98217AF018}
#else
AppId={{8F3C4E21-9B7A-4D5E-A6C2-7E1F0B93D4A8}
#endif
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}/releases
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} reverb - VST3 and VST2 plugin installer

; {app} only holds the licences and the uninstaller; the plugins go to the fixed folders hosts scan.
; Not the previous folder: 1.1 used the VST2 folder itself as {app}.
DefaultDirName={#ProgramRoot}\{#AppName}
UsePreviousAppDir=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
AllowNoIcons=yes

; Program Files, Common Files and the prerequisite installers all need elevation.
#ifdef Sandbox
PrivilegesRequired=lowest
CreateUninstallRegKey=no
#else
PrivilegesRequired=admin
#endif
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

; Offer to close a DAW that has a plugin file locked, instead of failing with "file in use".
CloseApplications=yes
RestartApplications=no

OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-Setup
; The bundled redistributables are already compressed; leaving them raw keeps compile fast.
Compression=lzma2/max
SolidCompression=no
WizardStyle=modern
UninstallDisplayName={#AppName} {#AppVersion}
SetupLogging=yes
#ifdef SignTool
SignTool={#SignTool}
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel2=This will install [name/ver] on your computer.%n%nEmptySpace is a reverb effect for FL Studio and any other 64-bit VST3 or VST2 host. Anything else it needs (the Microsoft .NET 10 Desktop Runtime, and for the VST2 plugin the Visual C++ runtime) is installed automatically - you do not need to download anything else.%n%nPlease close FL Studio before continuing.
FinishedLabel=EmptySpace has been installed.%n%nTo use it in FL Studio:%n%n     1.  Open FL Studio.%n     2.  Go to  Options  >  Manage plugins.%n     3.  Click  "Find installed plugins"  and wait for the scan to finish.%n     4.  EmptySpace now appears under  Effects  - drag it onto a mixer track.%n%nUse the VST3 for new projects; projects made with EmptySpace 1.1 keep using the VST2.
FinishedLabelNoIcons=EmptySpace has been installed.%n%nTo use it in FL Studio:%n%n     1.  Open FL Studio.%n     2.  Go to  Options  >  Manage plugins.%n     3.  Click  "Find installed plugins"  and wait for the scan to finish.%n     4.  EmptySpace now appears under  Effects  - drag it onto a mixer track.%n%nUse the VST3 for new projects; projects made with EmptySpace 1.1 keep using the VST2.

[Types]
#ifdef IncludeVst2
Name: "full"; Description: "VST3 and VST2 (recommended)"
#endif
Name: "vst3"; Description: "VST3 only"
Name: "custom"; Description: "Custom"; Flags: iscustom

[Components]
#ifdef IncludeVst2
Name: "vst3"; Description: "VST3 plugin - FL Studio and any VST3 host"; Types: full vst3 custom
Name: "vst2"; Description: "VST2 plugin - projects made with EmptySpace 1.1, hosts without VST3"; Types: full custom
#else
Name: "vst3"; Description: "VST3 plugin - FL Studio and any VST3 host"; Types: vst3 custom
#endif

[InstallDelete]
; 1.1 kept its uninstaller inside the VST2 folder (that was its {app}); from 1.2 it lives in {app}.
Type: files; Name: "{#CommonRoot}\VST2\{#AppName}\unins000.exe"
Type: files; Name: "{#CommonRoot}\VST2\{#AppName}\unins000.dat"
#ifdef IncludeVst2
; Unticking the VST2 plugin on an upgrade removes the copy an earlier release put there.
Type: filesandordirs; Name: "{#CommonRoot}\VST2\{#AppName}"; Components: not vst2
#else
Type: filesandordirs; Name: "{#CommonRoot}\VST2\{#AppName}"
#endif

[Files]
; The VST3 bundle: NPlug's proxy (EmptySpace.vst3), the assemblies and the runtimeconfig. Keep the
; whole bundle together - the proxy loads everything next to it.
Source: "{#Vst3Bundle}\*"; DestDir: "{#CommonRoot}\VST3\{#AppName}.vst3"; Components: vst3; Excludes: "*.pdb"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

#ifdef IncludeVst2
; The VST2 deploy folder: the native bridge (EmptySpace.Plugin.dll, the file a host loads) and
; everything it boots. Same folder and file names as 1.1, so FL Studio keeps finding it.
Source: "{#Vst2Dir}\*"; DestDir: "{#CommonRoot}\VST2\{#AppName}"; Components: vst2; Excludes: "*.pdb"; \
    Flags: ignoreversion recursesubdirs createallsubdirs
#endif

Source: "{#LicensesDir}\*"; DestDir: "{app}\Licenses"; Flags: ignoreversion

; Prerequisites: embedded, extracted to {tmp} only when actually missing.
Source: "{#RedistDir}\{#DotNetExe}"; Flags: dontcopy noencryption nocompression
#ifdef IncludeVst2
Source: "{#RedistDir}\{#VcRedistExe}"; Flags: dontcopy noencryption nocompression
#endif

[UninstallDelete]
Type: dirifempty; Name: "{#CommonRoot}\VST3\{#AppName}.vst3\Contents\x86_64-win"
Type: dirifempty; Name: "{#CommonRoot}\VST3\{#AppName}.vst3\Contents"
Type: dirifempty; Name: "{#CommonRoot}\VST3\{#AppName}.vst3"
#ifdef IncludeVst2
Type: dirifempty; Name: "{#CommonRoot}\VST2\{#AppName}"
#endif
Type: dirifempty; Name: "{app}"

[Code]
const
  ERROR_SUCCESS_REBOOT_REQUIRED = 3010;
  ERROR_NEWER_VERSION_INSTALLED = 1638;

{ ---- prerequisite detection ------------------------------------------------------------ }

{ True when a released Microsoft.WindowsDesktop.App 10.x shared framework is under the given
  root. A prerelease one (10.0.0-rc.2...) does not count: hostfxr does not roll a release's
  request forward onto a prerelease runtime. }
function HasDesktopRuntime10(installRoot: String): Boolean;
var
  frameworkDir: String;
  findRec: TFindRec;
begin
  Result := False;
  if installRoot = '' then
    exit;

  frameworkDir := AddBackslash(installRoot) + 'shared\Microsoft.WindowsDesktop.App';
  if not DirExists(frameworkDir) then
    exit;

  if FindFirst(frameworkDir + '\10.*', findRec) then
  begin
    try
      repeat
        if ((findRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and (Pos('-', findRec.Name) = 0) then
        begin
          Result := True;
          exit;
        end;
      until not FindNext(findRec);
    finally
      FindClose(findRec);
    end;
  end;
end;

{ Mirrors what hostfxr does: the install location registered in the 32-bit registry view (the
  .NET installer writes it there, under WOW6432Node), the 64-bit view as a fallback, then the
  default folder. }
function IsDotNetDesktop10Installed(): Boolean;
var
  installRoot: String;
begin
  Result := False;
  if RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', installRoot) then
    Result := HasDesktopRuntime10(installRoot);
  if not Result and RegQueryStringValue(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64', 'InstallLocation', installRoot) then
    Result := HasDesktopRuntime10(installRoot);
  if not Result then
    Result := HasDesktopRuntime10(ExpandConstant('{commonpf64}\dotnet'));
end;

{ The installed VC++ v14 x64 runtime's version, from the key its redistributable writes (in the
  given registry view); False when there is none. }
function InstalledVcRuntime(rootKey: Integer; var version: Int64): Boolean;
var
  installed, major, minor, build, rebuild: Cardinal;
  key: String;
begin
  Result := False;
  key := 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  if not RegQueryDWordValue(rootKey, key, 'Installed', installed) then
    exit;
  if installed <> 1 then
    exit;
  if not RegQueryDWordValue(rootKey, key, 'Major', major) then
    exit;
  if not RegQueryDWordValue(rootKey, key, 'Minor', minor) then
    exit;
  if not RegQueryDWordValue(rootKey, key, 'Bld', build) then
    exit;
  if not RegQueryDWordValue(rootKey, key, 'Rbld', rebuild) then
    rebuild := 0;

  version := PackVersionComponents(major, minor, build, rebuild);
  Result := True;
end;

{ True when the installed VC++ v14 x64 runtime is at least the bundled redistributable's
  version (an older 14.x runtime, or a bare vcruntime140.dll another program dropped in System32,
  is not enough for VST.NET's bridge). }
function IsVcRedistInstalled(): Boolean;
var
  installed, bundled: Int64;
begin
  Result := False;
#ifdef IncludeVst2
  if not StrToVersion('{#VcRedistVersion}', bundled) then
    exit;

  if InstalledVcRuntime(HKLM32, installed) or InstalledVcRuntime(HKLM64, installed) then
  begin
    Log('EmptySpace: VC++ x64 runtime ' + VersionToStr(installed) + ', bundled {#VcRedistVersion}');
    Result := ComparePackedVersion(installed, bundled) >= 0;
  end;
#endif
end;

function NeedsVcRedist(): Boolean;
begin
#ifdef IncludeVst2
  Result := WizardIsComponentSelected('vst2');
#else
  Result := False;
#endif
end;

{ ---- prerequisite installation ---------------------------------------------------------- }

procedure SetPreparingText(const text: String);
begin
  WizardForm.PreparingLabel.Caption := text;
  WizardForm.Update();
end;

{ Extracts an embedded redistributable and runs it silently. Returns '' on success or a
  human-readable message describing the failure. }
function RunRedist(const fileName, displayName: String): String;
var
  resultCode: Integer;
begin
  Result := '';

  SetPreparingText('Installing ' + displayName + '. This can take a few minutes...');

  try
    ExtractTemporaryFile(fileName);
  except
    Result := 'Could not unpack ' + displayName + ' from the installer.';
    exit;
  end;

  if not Exec(ExpandConstant('{tmp}\') + fileName, '/install /quiet /norestart', '',
              SW_SHOW, ewWaitUntilTerminated, resultCode) then
  begin
    Result := 'Could not start the ' + displayName + ' installer (' +
              SysErrorMessage(resultCode) + ').';
    exit;
  end;

  Log('EmptySpace: ' + fileName + ' exited with ' + IntToStr(resultCode));
  if (resultCode <> 0) and (resultCode <> ERROR_SUCCESS_REBOOT_REQUIRED) and
     (resultCode <> ERROR_NEWER_VERSION_INSTALLED) then
    Result := displayName + ' could not be installed (error code ' +
              IntToStr(resultCode) + ').' + #13#10#13#10 +
              'Please install it manually, then run this setup again.';
end;

function YesNo(value: Boolean): String;
begin
  if value then
    Result := 'yes'
  else
    Result := 'no';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  hasVcRedist: Boolean;
  hasDotNet: Boolean;
begin
  Result := '';

  { Recorded in the setup log (SetupLogging=yes) so a failed install can be diagnosed from
    the user's %TEMP%\Setup Log*.txt without them having to check anything by hand. }
  hasVcRedist := IsVcRedistInstalled();
  hasDotNet := IsDotNetDesktop10Installed();
#ifdef ForcePrerequisites
  hasVcRedist := False;
  hasDotNet := False;
#endif
  Log('EmptySpace: prerequisites - .NET 10 Desktop Runtime: ' + YesNo(hasDotNet) +
      ', VC++ x64 runtime: ' + YesNo(hasVcRedist) + ' (needed: ' + YesNo(NeedsVcRedist()) + ')');

  if NeedsVcRedist() and not hasVcRedist then
  begin
#ifdef IncludeVst2
    Result := RunRedist('{#VcRedistExe}', 'the Microsoft Visual C++ runtime');
    if Result <> '' then
      exit;
#endif
  end;

  if not hasDotNet then
  begin
    Result := RunRedist('{#DotNetExe}', 'the Microsoft .NET 10 Desktop Runtime');
    if Result <> '' then
      exit;
  end;

  SetPreparingText('');
end;
