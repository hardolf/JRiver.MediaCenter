; Authors: Bent, with Claude Opus 5.5 (Anthropic)
;
; Inno Setup script for MCReporting for JRiver Media Center.
;   ISCC MCReporting.iss  ->  Output\MCReportingSetup.exe
; BuildSetup.cmd builds the solution in Release and runs this; see docs\MCReporting-design.md
; (Distribution) for the decisions behind it.
;
; Installed per user, without admin rights, into Documents\MCReporting - beside the settings file
; and the database the add-in keeps there. {userdocs} follows a moved Documents folder, as the
; add-in's GetFolderPath(MyDocuments) does. Files written by an installer carry no Mark of the Web,
; so Office does not block the macros or the add-ins.

#define AppNameText "MCReporting for JRiver Media Center"
#ifndef AddInDir
  #define AddInDir "..\MCReporting.AddIn\bin\Release\net48"
#endif

; The version comes from <Version> in MCReporting.AddIn.csproj, through the built MCReporting.dll.
#define DllPath AddBackslash(SourcePath) + AddInDir + "\MCReporting.dll"
#if !FileExists(DllPath)
  #error MCReporting.dll not found - build MCReporting.sln in Release first (BuildSetup.cmd does)
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr GetVersionComponents(DllPath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVer Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)
#define AppCopyrightText GetStringFileInfo(DllPath, "LegalCopyright")

; Code signing is a manual release step (Certum SimplySign must be running), so it is off by default.
#ifdef Sign
  #define SignFlag "signonce"
#else
  #define SignFlag ""
#endif

[Setup]
AppCopyright={#AppCopyrightText}
AppId={{C3E397EB-2769-4A9F-86FF-E25FCE46D0B3}
AppName={#AppNameText}
AppPublisher=Hardolf
AppPublisherURL=https://github.com/hardolf/JRiver.MediaCenter-MCReporting
AppSupportURL=https://github.com/hardolf/JRiver.MediaCenter/issues
AppUpdatesURL=https://github.com/hardolf/JRiver.MediaCenter-MCReporting/releases
AppVersion={#AppVer}
Compression=lzma2/max
DefaultDirName={userdocs}\MCReporting
; The folder is fixed, as the add-in keeps its settings and database there; the page only shows it
DisableDirPage=no
DisableProgramGroupPage=yes
MinVersion=6.1sp1
OutputBaseFilename=MCReportingSetup
OutputDir=Output
PrivilegesRequired=lowest
ShowLanguageDialog=no
SolidCompression=yes
UninstallDisplayName={#AppNameText}
UsePreviousAppDir=no
VersionInfoCopyright={#AppCopyrightText}
VersionInfoVersion={#VerMajor}.{#VerMinor}.{#VerRev}.{#VerBuild}
#ifdef Sign
SignTool=certum
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
; The workbook may hold the user's own changes, so PrepareToInstall renames an existing one before
; a new one is installed.
Source: "..\MCReporting.xlsm"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#AddInDir}\publish\MCReporting.xll"; DestDir: "{app}"; Flags: ignoreversion {#SignFlag}
Source: "{#AddInDir}\publish\MCReporting64.xll"; DestDir: "{app}"; Flags: ignoreversion {#SignFlag}
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\ReleaseNotes.html"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#AppNameText}"; Filename: "{app}\MCReporting.xlsm"

[UninstallDelete]
; The renamed workbooks are useless without the add-ins. MCReporting.ini and MCReporting.db stay.
Type: files; Name: "{app}\MCReporting.*.xlsm"

[Code]
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectDir then
  begin
    WizardForm.DirEdit.ReadOnly := True;
    WizardForm.DirBrowseButton.Visible := False;
  end;
end;


// Excel keeps an add-in loaded until Excel itself closes, so a file that cannot be renamed is in use.
function IsFileInUse(const Path: String): Boolean;
begin
  Result := False;
  if FileExists(Path) then
  begin
    Result := not RenameFile(Path, Path + '.inuse');
    if not Result then
      RenameFile(Path + '.inuse', Path);
  end;
end;

// The user's workbook is kept as MCReporting.<date>.xlsm, with the time added if that name is taken.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Workbook, Backup: String;
begin
  Result := '';
  if IsFileInUse(ExpandConstant('{app}\MCReporting.xlsm'))
    or IsFileInUse(ExpandConstant('{app}\MCReporting.xll'))
    or IsFileInUse(ExpandConstant('{app}\MCReporting64.xll')) then
  begin
    Result := 'MCReporting is in use. Close Excel, then click Back and Next to try again.';
    Exit;
  end;

  Workbook := ExpandConstant('{app}\MCReporting.xlsm');
  if FileExists(Workbook) then
  begin
    Backup := ExpandConstant('{app}\MCReporting.') + GetDateTimeString('yyyy-mm-dd', '-', ':') + '.xlsm';
    if FileExists(Backup) then
      Backup := ExpandConstant('{app}\MCReporting.') + GetDateTimeString('yyyy-mm-dd_hhnnss', '-', ':') + '.xlsm';
    if not RenameFile(Workbook, Backup) then
      Result := 'Your workbook could not be renamed to ' + ExtractFileName(Backup) + '.';
  end;
end;

// Files in use cannot be removed, and the uninstaller would leave them behind.
function InitializeUninstall(): Boolean;
begin
  Result := True;
  while IsFileInUse(ExpandConstant('{app}\MCReporting.xlsm'))
    or IsFileInUse(ExpandConstant('{app}\MCReporting.xll'))
    or IsFileInUse(ExpandConstant('{app}\MCReporting64.xll')) do
  begin
    if MsgBox('MCReporting is in use. Close Excel, then click Retry.', mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;
