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

; BuildSetup.cmd copies the committed workbook here and, when signing, signs its VBA project.
#define WorkbookPath "Output\Staging\MCReporting.xlsm"
#if !FileExists(AddBackslash(SourcePath) + WorkbookPath)
  #error Output\Staging\MCReporting.xlsm not found - run BuildSetup.cmd, which stages the workbook
#endif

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
; a new one is installed. When security software forbids that, the existing one is left alone and
; the dontcopy copy is written beside it under a new name instead (see CurStepChanged).
Source: "{#WorkbookPath}"; DestDir: "{app}"; Flags: ignoreversion; Check: not IsWorkbookBlocked
Source: "{#WorkbookPath}"; Flags: dontcopy ignoreversion
Source: "{#AddInDir}\publish\MCReporting.xll"; DestDir: "{app}"; Flags: ignoreversion {#SignFlag}
Source: "{#AddInDir}\publish\MCReporting64.xll"; DestDir: "{app}"; Flags: ignoreversion {#SignFlag}
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\ReleaseNotes.html"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#AppNameText}"; Filename: "{app}\MCReporting.xlsm"

[Run]
; A checkbox on the Finish page, ticked by default. On first start the workbook creates the settings
; file and opens it in Notepad, which is where a new user has to go next anyway.
Filename: "{code:WorkbookToOpen}"; Description: "Open MCReporting"; Flags: postinstall shellexec nowait skipifsilent

[UninstallDelete]
; The renamed workbooks and those installed beside a blocked one are useless without the add-ins.
; MCReporting.ini and MCReporting.db stay.
Type: files; Name: "{app}\MCReporting.*.xlsm"
Type: files; Name: "{app}\MCReporting *.xlsm"

[Code]
const
  ERROR_SHARING_VIOLATION = 32;
  ERROR_LOCK_VIOLATION = 33;

var
  // Set by PrepareToInstall when security software forbids changing the existing workbook; the new
  // one is then written to FallbackWorkbook instead.
  WorkbookBlocked: Boolean;
  FallbackWorkbook: String;

function IsWorkbookBlocked(): Boolean;
begin
  Result := WorkbookBlocked;
end;

function WorkbookToOpen(Param: String): String;
begin
  if WorkbookBlocked then
    Result := FallbackWorkbook
  else
    Result := ExpandConstant('{app}\MCReporting.xlsm');
end;

// Inno's own RenameFile does not leave the Windows error behind; DLLGetLastError needs an external call.
function MoveFile(ExistingFileName, NewFileName: String): BOOL;
  external 'MoveFileW@kernel32.dll stdcall';

// Renames the file and back. Returns 0 when it is absent or can be renamed, otherwise Windows' error.
function RenameError(const Path: String): Integer;
begin
  Result := 0;
  if FileExists(Path) then
  begin
    if MoveFile(Path, Path + '.inuse') then
      MoveFile(Path + '.inuse', Path)
    else
      Result := DLLGetLastError;
  end;
end;

// Excel keeps a workbook or an add-in open until Excel itself closes ("being used by another process").
function IsInUseError(ErrorCode: Integer): Boolean;
begin
  Result := (ErrorCode = ERROR_SHARING_VIOLATION) or (ErrorCode = ERROR_LOCK_VIOLATION);
end;

// Returns '' when the installed files can be changed, otherwise the file name and Windows' reason.
// Security software such as Norton's Ransomware Protection forbids changing an existing .xlsm in
// Documents, though it allows a new one ("Access is denied"; add-ins are not protected). Installing,
// that sets WorkbookBlocked rather than stopping Setup. Uninstalling, only Excel stops it: a file the
// security software protects is simply left behind.
function InstalledFilesLockReason(Installing: Boolean): String;
var
  Path: String;
  ErrorCode: Integer;
begin
  Result := '';
  if Installing then
    WorkbookBlocked := False;

  Path := ExpandConstant('{app}\MCReporting.xlsm');
  ErrorCode := RenameError(Path);
  if IsInUseError(ErrorCode) then
    Result := ExtractFileName(Path) + ': ' + Trim(SysErrorMessage(ErrorCode))
  else if (ErrorCode <> 0) and Installing then
  begin
    WorkbookBlocked := True;
    Log('The workbook cannot be changed: ' + Trim(SysErrorMessage(ErrorCode)));
  end;

  if Result = '' then
  begin
    Path := ExpandConstant('{app}\MCReporting.xll');
    ErrorCode := RenameError(Path);
    if (ErrorCode <> 0) and (Installing or IsInUseError(ErrorCode)) then
      Result := ExtractFileName(Path) + ': ' + Trim(SysErrorMessage(ErrorCode));
  end;

  if Result = '' then
  begin
    Path := ExpandConstant('{app}\MCReporting64.xll');
    ErrorCode := RenameError(Path);
    if (ErrorCode <> 0) and (Installing or IsInUseError(ErrorCode)) then
      Result := ExtractFileName(Path) + ': ' + Trim(SysErrorMessage(ErrorCode));
  end;
end;

function FileLockMessage(const Reason, Action: String): String;
begin
  Result := 'MCReporting cannot be changed, as a file is locked:' + #13#10 + Reason + #13#10#13#10
    + 'Close Excel, then ' + Action + '. If Excel is not running, security software may be blocking Setup.';
end;

// The user's workbook is kept as MCReporting.<date>.xlsm, with the time added if that name is taken.
// If it cannot be changed at all, the new one goes beside it as "MCReporting <version>.xlsm".
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Workbook, Backup, Reason: String;
begin
  Result := '';
  Reason := InstalledFilesLockReason(True);
  if Reason <> '' then
  begin
    Result := FileLockMessage(Reason, 'click Back and Next to try again');
    Exit;
  end;

  if WorkbookBlocked then
  begin
    FallbackWorkbook := ExpandConstant('{app}\MCReporting {#AppVer}.xlsm');
    if FileExists(FallbackWorkbook) then
      FallbackWorkbook := ExpandConstant('{app}\MCReporting {#AppVer} ')
        + GetDateTimeString('yyyy-mm-dd_hhnnss', '-', ':') + '.xlsm';
    Log('The new workbook is installed as ' + FallbackWorkbook);
    Exit;
  end;

  Workbook := ExpandConstant('{app}\MCReporting.xlsm');
  if FileExists(Workbook) then
  begin
    Backup := ExpandConstant('{app}\MCReporting.') + GetDateTimeString('yyyy-mm-dd', '-', ':') + '.xlsm';
    if FileExists(Backup) then
      Backup := ExpandConstant('{app}\MCReporting.') + GetDateTimeString('yyyy-mm-dd_hhnnss', '-', ':') + '.xlsm';
    if not MoveFile(Workbook, Backup) then
      Result := 'Your workbook could not be renamed to ' + ExtractFileName(Backup) + ': '
        + Trim(SysErrorMessage(DLLGetLastError));
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WorkbookBlocked then
  begin
    ExtractTemporaryFile('MCReporting.xlsm');
    if not CopyFile(ExpandConstant('{tmp}\MCReporting.xlsm'), FallbackWorkbook, True) then
      SuppressibleMsgBox('The new workbook could not be written to ' + FallbackWorkbook + '.',
        mbError, MB_OK, IDOK);
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectDir then
  begin
    WizardForm.DirEdit.ReadOnly := True;
    WizardForm.DirBrowseButton.Visible := False;
  end
  else if (CurPageID = wpFinished) and WorkbookBlocked then
  begin
    WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + #13#10#13#10
      + 'Your workbook MCReporting.xlsm could not be replaced, as security software blocked the change. '
      + 'The new version is installed as "' + ExtractFileName(FallbackWorkbook) + '".' + #13#10#13#10
      + 'In Documents\MCReporting, rename or delete the old MCReporting.xlsm, then rename the new one '
      + 'to MCReporting.xlsm. The Start menu opens MCReporting.xlsm.';
    WizardForm.FinishedLabel.AdjustHeight;
    WizardForm.RunList.Top := WizardForm.FinishedLabel.Top + WizardForm.FinishedLabel.Height + ScaleY(12);
  end;
end;

// Files in use cannot be removed, and the uninstaller would leave them behind.
function InitializeUninstall(): Boolean;
var
  Reason: String;
begin
  Result := True;
  Reason := InstalledFilesLockReason(False);
  while Reason <> '' do
  begin
    if MsgBox(FileLockMessage(Reason, 'click Retry'), mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
    Reason := InstalledFilesLockReason(False);
  end;
end;
