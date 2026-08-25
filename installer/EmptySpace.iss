; EmptySpace - Inno Setup script for the end-user installer.
;
; Produces a single offline .exe that installs the VST2 plugin into FL Studio's default
; VST2 folder and silently installs the two prerequisites if they are missing:
;
;   * .NET 10 Desktop Runtime (x64) - the plugin is framework-dependent
;     (deploy\EmptySpace.Plugin.runtimeconfig.json asks for Microsoft.WindowsDesktop.App 10.x).
;     A self-contained/app-local runtime is NOT an option: ijwhost calls
;     hostfxr_initialize_for_runtime_config, which rejects self-contained configs with
;     "Initialization for self-contained components is not supported" (0x80008093), and
;     nethost resolves hostfxr from HKLM\SOFTWARE\dotnet\Setup\InstalledVersions\x64 -
;     i.e. a machine-wide install is required. Verified empirically, 2026-08-25.
;   * Visual C++ 2015-2022 Redistributable (x64) - EmptySpace.Plugin.dll (VST.NET's native
;     bridge) imports VCRUNTIME140.dll.
;
; Build it with build-release.ps1 in the repository root, which passes the defines below.

#define AppName       "EmptySpace"
#define AppPublisher  "EmptySpace"
#define AppUrl        "https://github.com/simasgg/EmptySpace-Reverb-VST2"

#ifndef AppVersion
  #define AppVersion  "1.1.0"
#endif
#ifndef DeployDir
  #define DeployDir   "..\EmptySpace.Plugin\bin\x64\Release\net10.0-windows\deploy"
#endif
#ifndef RedistDir
  #define RedistDir   "redist"
#endif
#ifndef OutputDir
  #define OutputDir   "..\dist"
#endif

#define DotNetExe     "windowsdesktop-runtime-win-x64.exe"
#define VcRedistExe   "VC_redist.x64.exe"

[Setup]
AppId={{8F3C4E21-9B7A-4D5E-A6C2-7E1F0B93D4A8}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}
AppUpdatesURL={#AppUrl}/releases
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} reverb - VST2 plugin installer

; FL Studio scans this folder by default, so the plugin is found without adding a search path.
DefaultDirName={commoncf64}\VST2\{#AppName}
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
DisableReadyPage=no
AllowNoIcons=yes

; Program Files + the prerequisite installers both need elevation.
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0

; Offer to close a DAW that has the plugin DLL locked, instead of failing with "file in use".
CloseApplications=yes
RestartApplications=no

OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-Setup
; The bundled redistributables are already compressed; leaving them raw keeps compile fast.
Compression=lzma2/max
SolidCompression=no
WizardStyle=modern
UninstallDisplayName={#AppName} {#AppVersion} (VST2)
SetupLogging=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel2=This will install [name/ver] on your computer.%n%nEmptySpace is a reverb effect for FL Studio and other 64-bit VST2 hosts. Anything else it needs (the Microsoft .NET 10 Desktop Runtime and the Visual C++ runtime) is installed automatically - you do not need to download anything else.%n%nPlease close FL Studio before continuing.
FinishedLabel=EmptySpace has been installed.%n%nTo use it in FL Studio:%n%n     1.  Open FL Studio.%n     2.  Go to  Options  >  Manage plugins.%n     3.  Click  "Find installed plugins"  and wait for the scan to finish.%n     4.  EmptySpace now appears under  Effects  - drag it onto a mixer track.
FinishedLabelNoIcons=EmptySpace has been installed.%n%nTo use it in FL Studio:%n%n     1.  Open FL Studio.%n     2.  Go to  Options  >  Manage plugins.%n     3.  Click  "Find installed plugins"  and wait for the scan to finish.%n     4.  EmptySpace now appears under  Effects  - drag it onto a mixer track.

[Files]
; The plugin itself. Keep the whole deploy folder together - the host needs all of it.
Source: "{#DeployDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

; Prerequisites: embedded, extracted to {tmp} only when actually missing.
Source: "{#RedistDir}\{#VcRedistExe}"; Flags: dontcopy noencryption nocompression
Source: "{#RedistDir}\{#DotNetExe}";   Flags: dontcopy noencryption nocompression

[UninstallDelete]
Type: dirifempty; Name: "{app}"

[Code]
const
  ERROR_SUCCESS_REBOOT_REQUIRED = 3010;
  ERROR_NEWER_VERSION_INSTALLED = 1638;

{ ---- prerequisite detection ------------------------------------------------------------ }

{ True when a Microsoft.WindowsDesktop.App 10.x shared framework is present machine-wide.
  Mirrors what hostfxr does: read the registered install location, then look for the
  framework folder under it. }
function IsDotNetDesktop10Installed(): Boolean;
var
  installRoot: String;
  frameworkDir: String;
  findRec: TFindRec;
begin
  Result := False;

  if not RegQueryStringValue(HKLM64, 'SOFTWARE\dotnet\Setup\InstalledVersions\x64',
                             'InstallLocation', installRoot) then
    installRoot := ExpandConstant('{commonpf64}\dotnet\');

  if installRoot = '' then
    exit;

  if Copy(installRoot, Length(installRoot), 1) <> '\' then
    installRoot := installRoot + '\';

  frameworkDir := installRoot + 'shared\Microsoft.WindowsDesktop.App';
  if not DirExists(frameworkDir) then
    exit;

  if FindFirst(frameworkDir + '\10.*', findRec) then
  begin
    try
      repeat
        if (findRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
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

{ True when the VC++ 2015-2022 x64 runtime is present. Checks the registry key the
  redistributable writes, in both views, and falls back to the DLL in System32. }
function IsVcRedistInstalled(): Boolean;
var
  installed: Cardinal;
begin
  Result := False;

  if RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64',
                        'Installed', installed) then
    if installed = 1 then
    begin
      Result := True;
      exit;
    end;

  if RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64',
                        'Installed', installed) then
    if installed = 1 then
    begin
      Result := True;
      exit;
    end;

  Result := FileExists(ExpandConstant('{sys}\vcruntime140.dll'));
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
  Log('EmptySpace: prerequisites - VC++ x64 runtime: ' + YesNo(hasVcRedist) +
      ', .NET 10 Desktop Runtime: ' + YesNo(hasDotNet));

  if not hasVcRedist then
  begin
    Result := RunRedist('{#VcRedistExe}', 'the Microsoft Visual C++ runtime');
    if Result <> '' then
      exit;
  end;

  if not hasDotNet then
  begin
    Result := RunRedist('{#DotNetExe}', 'the Microsoft .NET 10 Desktop Runtime');
    if Result <> '' then
      exit;
  end;

  SetPreparingText('');
end;
