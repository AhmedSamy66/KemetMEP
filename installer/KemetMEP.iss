; Kemet MEP installer (Inno Setup 6) - ONE setup for the whole ribbon tab.
; Do not compile this file by hand: run build-installer.ps1, which builds every project for every Revit version and passes
; /DHas2023 /DHas2024 /DHas2025 /DHas2026 for the versions it built, plus /DAppVersion=x.y.z.
;
; Per-user install (no admin rights). For each selected Revit version the layout is
;   %APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel.addin          the one manifest
;   %APPDATA%\Autodesk\Revit\Addins\<version>\MEPPanel\*.dll          a folder with the same name: the host DLL and every
;                                                                      stand-alone add-in DLL (dist\<version>\*.dll)

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{3BB113E3-B060-4665-92A9-7662E2A5C768}
AppName=Kemet MEP
AppVersion={#AppVersion}
AppPublisher=Ahmed Samy
PrivilegesRequired=lowest
ArchitecturesInstallIn64BitMode=x64
DefaultDirName={localappdata}\KemetMEP\Installer
DisableDirPage=yes
DisableProgramGroupPage=yes
UsePreviousAppDir=no
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputDir=output
OutputBaseFilename=KemetMEP-Setup-{#AppVersion}
UninstallDisplayName=Kemet MEP

[Types]
Name: "custom"; Description: "Choose the Revit versions"; Flags: iscustom

[Components]
#ifdef Has2023
Name: "r2023"; Description: "Revit 2023"; Types: custom
#endif
#ifdef Has2024
Name: "r2024"; Description: "Revit 2024"; Types: custom
#endif
#ifdef Has2025
Name: "r2025"; Description: "Revit 2025"; Types: custom
#endif
#ifdef Has2026
Name: "r2026"; Description: "Revit 2026"; Types: custom
#endif

[Files]
#ifdef Has2023
Source: "..\dist\2023\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\MEPPanel"; Components: r2023; Flags: ignoreversion
Source: "..\src\MEPPanel\MEPPanel.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: r2023; Flags: ignoreversion
#endif
#ifdef Has2024
Source: "..\dist\2024\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\MEPPanel"; Components: r2024; Flags: ignoreversion
Source: "..\src\MEPPanel\MEPPanel.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: r2024; Flags: ignoreversion
#endif
#ifdef Has2025
Source: "..\dist\2025\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\MEPPanel"; Components: r2025; Flags: ignoreversion
Source: "..\src\MEPPanel\MEPPanel.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: r2025; Flags: ignoreversion
#endif
#ifdef Has2026
Source: "..\dist\2026\*.dll"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\MEPPanel"; Components: r2026; Flags: ignoreversion
Source: "..\src\MEPPanel\MEPPanel.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: r2026; Flags: ignoreversion
#endif

[InstallDelete]
; Leftovers of earlier layouts. MepWizard used to ship its own manifest (a leftover MepWizard.addin would start it twice) and the
; DLLs used to sit directly next to the manifest instead of in the MEPPanel folder.
; The MEPPanel folder is emptied of DLLs before the new ones are copied, so an add-in that was dropped from the solution does
; not stay installed (and started) from an older setup. Settings files live elsewhere and are not touched.
#ifdef Has2023
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\MepWizard.addin"; Components: r2023
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\MepWizard.dll"; Components: r2023
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\MEPPanel.dll"; Components: r2023
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2023\MEPPanel\*.dll"; Components: r2023
#endif
#ifdef Has2024
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\MepWizard.addin"; Components: r2024
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\MepWizard.dll"; Components: r2024
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\MEPPanel.dll"; Components: r2024
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2024\MEPPanel\*.dll"; Components: r2024
#endif
#ifdef Has2025
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\MepWizard.addin"; Components: r2025
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\MepWizard.dll"; Components: r2025
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\MEPPanel.dll"; Components: r2025
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2025\MEPPanel\*.dll"; Components: r2025
#endif
#ifdef Has2026
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\MepWizard.addin"; Components: r2026
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\MepWizard.dll"; Components: r2026
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\MEPPanel.dll"; Components: r2026
Type: files; Name: "{userappdata}\Autodesk\Revit\Addins\2026\MEPPanel\*.dll"; Components: r2026
#endif

[UninstallDelete]
Type: files; Name: "{localappdata}\MEPPanel\MEPPanel.log"

[Code]
function IsRevitRunning(): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\cmd.exe'),
                 '/C tasklist /FI "IMAGENAME eq Revit.exe" | find /I "Revit.exe" >nul',
                 '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

function RevitInstalled(const Version: String): Boolean;
begin
  Result := FileExists(ExpandConstant('{commonpf64}\Autodesk\Revit ' + Version + '\Revit.exe')) or
            DirExists(ExpandConstant('{userappdata}\Autodesk\Revit\Addins\' + Version));
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if IsRevitRunning() then
    Result := MsgBox('Revit is running. Close Revit before installing, otherwise the add-in files may be locked.' + #13#10 + #13#10 +
                     'Continue anyway?', mbConfirmation, MB_YESNO) = IDYES;
end;

function InitializeUninstall(): Boolean;
begin
  Result := True;
  if IsRevitRunning() then
    Result := MsgBox('Revit is running. Close Revit before uninstalling, otherwise the add-in files may be locked.' + #13#10 + #13#10 +
                     'Continue anyway?', mbConfirmation, MB_YESNO) = IDYES;
end;

{ Pre-select the Revit versions that are installed on this PC (the user can still change it). }
procedure InitializeWizard();
begin
#ifdef Has2023
  if RevitInstalled('2023') then WizardSelectComponents('r2023') else WizardSelectComponents('!r2023');
#endif
#ifdef Has2024
  if RevitInstalled('2024') then WizardSelectComponents('r2024') else WizardSelectComponents('!r2024');
#endif
#ifdef Has2025
  if RevitInstalled('2025') then WizardSelectComponents('r2025') else WizardSelectComponents('!r2025');
#endif
#ifdef Has2026
  if RevitInstalled('2026') then WizardSelectComponents('r2026') else WizardSelectComponents('!r2026');
#endif
end;

function OldManifestExists(const Version: String): Boolean;
begin
  Result := FileExists(ExpandConstant('{commonappdata}\Autodesk\Revit\Addins\' + Version + '\MEPPanel.addin'));
end;

{ An older all-users copy of the manifest (C:\ProgramData) next to this per-user install would make Revit see the add-in twice. }
procedure WarnAboutOldManifests();
var
  Found: String;
begin
  Found := '';
#ifdef Has2023
  if (Pos('r2023', WizardSelectedComponents(False)) > 0) and OldManifestExists('2023') then Found := Found + '   Revit 2023' + #13#10;
#endif
#ifdef Has2024
  if (Pos('r2024', WizardSelectedComponents(False)) > 0) and OldManifestExists('2024') then Found := Found + '   Revit 2024' + #13#10;
#endif
#ifdef Has2025
  if (Pos('r2025', WizardSelectedComponents(False)) > 0) and OldManifestExists('2025') then Found := Found + '   Revit 2025' + #13#10;
#endif
#ifdef Has2026
  if (Pos('r2026', WizardSelectedComponents(False)) > 0) and OldManifestExists('2026') then Found := Found + '   Revit 2026' + #13#10;
#endif
  if Found <> '' then
    MsgBox('An older all-users copy of MEPPanel.addin was found for:' + #13#10 + #13#10 + Found + #13#10 +
           'Delete it from C:\ProgramData\Autodesk\Revit\Addins\<version> (needs admin rights), otherwise Revit may load the add-in twice.',
           mbInformation, MB_OK);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectComponents then
  begin
    if WizardSelectedComponents(False) = '' then
    begin
      MsgBox('Select at least one Revit version.', mbError, MB_OK);
      Result := False;
    end
    else
      WarnAboutOldManifests();
  end;
end;
