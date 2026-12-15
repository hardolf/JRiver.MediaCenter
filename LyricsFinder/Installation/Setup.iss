; Inno Setup script for LyricsFinder for JRiver Media Center.
; SEE THE DOCUMENTATION FOR DETAILS ON CREATING INNO SETUP SCRIPT FILES:
; http://www.jrsoftware.org/isdl.php
;
; One script, two products, each with its own AppId and its own entry in the Windows list of apps:
;   ISCC /DProduct=Plugin     Setup.iss  ->  Output\LyricsFinderPluginSetup.exe
;   ISCC /DProduct=Standalone Setup.iss  ->  Output\LyricsFinderStandaloneSetup.exe
; BuildSetups.cmd runs both.

#ifndef Product
  #error Define Product: ISCC /DProduct=Plugin or /DProduct=Standalone
#endif
#if Product == "Plugin"
  #define IsPlugin
  #define ProductName "Plug-in"
  #define ProductAppId "{{8181550D-99AB-42C8-BD79-DDCE7FACECEB}"
  #define ProductBuildDir "Build\Plugin"
#elif Product == "Standalone"
  #define ProductName "Standalone"
  #define ProductAppId "{{73CD4837-075F-48DE-AB98-2686430A2B7E}"
  #define ProductBuildDir "Build\Standalone"
#else
  #error Unknown Product - use /DProduct=Plugin or /DProduct=Standalone
#endif
#define BaseAppName "LyricsFinder for JRiver Media Center"
#define FullAppName BaseAppName + " - " + ProductName
; Up to 1.4.0 one combined installer (plug-in and stand-alone as components) was used. It had no
; AppId, so Inno used its AppName as AppId. Both setups remove such an installation first.
#define OldAppId BaseAppName

; Version and copyright come from the built LyricsFinderCore.dll, i.e. from SharedAssemblyInfo.cs.
#define DllPath ProductBuildDir + "\LyricsFinderCore.dll"
#if !FileExists(AddBackslash(SourcePath) + DllPath)
  #error LyricsFinderCore.dll not found in the Build folder - build the solution first
#endif
#define VerMajor
#define VerMinor
#define VerRev
#define VerBuild
#expr GetVersionComponents(AddBackslash(SourcePath) + DllPath, VerMajor, VerMinor, VerRev, VerBuild)
#define AppVer Str(VerMajor) + "." + Str(VerMinor) + "." + Str(VerRev)
#define AppCopyrightText GetStringFileInfo(AddBackslash(SourcePath) + DllPath, "LegalCopyright")

; Code signing is a manual release step (Certum SimplySign must be running), so it is off by default.
; Release build: see "LyricsFinder\Documentation\ReadMe - Release.txt", section 3.
; Only our own binaries are signed; third-party DLLs keep their publishers' signatures (or none).
#ifdef Sign
  #define SignFlag "signonce"
#else
  #define SignFlag ""
#endif

[Setup]
AlwaysShowDirOnReadyPage=yes
;ArchitecturesInstallIn64BitMode=x64
AppCopyright={#AppCopyrightText}
AppId={#ProductAppId}
AppName={#FullAppName}
AppPublisher=Hardolf
AppPublisherURL=www.hardolf.dk
AppSupportURL=www.hardolf.dk
AppUpdatesURL=www.hardolf.dk
AppVersion={#AppVer}
Compression=lzma2/max
DefaultGroupName={#FullAppName}
DirExistsWarning=no
DisableProgramGroupPage=yes
MinVersion=0,6.1sp1
OutputDir=Output
SetupIconFile=..\LyricsFinderExe\Resource\Guitar.ico
ShowLanguageDialog=no
SolidCompression=yes
VersionInfoCopyright={#AppCopyrightText}
VersionInfoVersion={#VerMajor}.{#VerMinor}.{#VerRev}.{#VerBuild}
#ifdef IsPlugin
OutputBaseFilename=LyricsFinderPluginSetup
; The folder is the plug-in folder of the Media Center version chosen on the version page
DefaultDirName={commonpf32}\{#FullAppName}
DisableDirPage=yes
UsePreviousAppDir=no
; The plug-in has no exe of its own, so its icon in Installed apps comes from a copy of the program icon
UninstallDisplayIcon={app}\Guitar.ico
#else
OutputBaseFilename=LyricsFinderStandaloneSetup
; The user chooses the folder; an upgrade keeps the folder of the existing installation
DefaultDirName={autopf}\{#FullAppName}
DisableDirPage=auto
UsePreviousAppDir=yes
UninstallDisplayIcon={app}\LyricsFinderExe.exe
#endif
#ifdef Sign
SignTool=certum
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[InstallDelete]
; Lyric services removed in 1.4.1. LyricsFinder loads every service DLL it finds in its folder, so an upgrade must delete them.
Type: files; Name: "{app}\AZLyricsService.*"
Type: files; Name: "{app}\ChartLyricsService.*"
Type: files; Name: "{app}\LololyricsService.*"

[Files]
; NOTE: Don't use "Flags: ignoreversion" on any shared system files
; Our own binaries come first, one entry each so they can be signed; the wildcard entries exclude them.
#define OwnBinaries "LyricsFinder*.dll,LyricsFinderExe.exe,McWsProxy.dll,Utility.dll,MessageInspection.dll,*Service.dll"
Source: "{#ProductBuildDir}\LyricsFinder*.dll";        DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
#ifndef IsPlugin
Source: "{#ProductBuildDir}\LyricsFinderExe.exe";      DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
#endif
Source: "{#ProductBuildDir}\McWsProxy.dll";            DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
Source: "{#ProductBuildDir}\Utility.dll";              DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
Source: "{#ProductBuildDir}\*";                        DestDir: "{app}";                 Flags: ignoreversion recursesubdirs createallsubdirs;   Excludes: "{#OwnBinaries}"
Source: "Build\LyricServices\*Service.dll";            DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
Source: "Build\LyricServices\MessageInspection.dll";   DestDir: "{app}";                 Flags: ignoreversion {#SignFlag}
Source: "Build\LyricServices\*";                       DestDir: "{app}";                 Flags: ignoreversion recursesubdirs createallsubdirs;   Excludes: "{#OwnBinaries}"
#ifdef IsPlugin
; MC loads MessageInspection from its own program folder, which is {app}\..\.. for the plug-in
Source: "Build\LyricServices\MessageInspection.dll";   DestDir: "{app}\..\..";           Flags: ignoreversion {#SignFlag}
Source: "..\LyricsFinderExe\Resource\Guitar.ico";      DestDir: "{app}";                 Flags: ignoreversion
#endif
Source: "..\Documentation\Build\*";                    DestDir: "{app}\Documentation";   Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Documentation";                         Filename: "https://github.com/hardolf/JRiver.MediaCenter/wiki/LyricsFinder"
#ifndef IsPlugin
Name: "{group}\LyricsFinder Standalone";               Filename: "{app}\LyricsFinderExe.exe"
#endif
Name: "{group}\{cm:UninstallProgram,LyricsFinder {#ProductName}}";   Filename: "{uninstallexe}"

#ifdef IsPlugin
[Registry]
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder";                                                                                            Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: dword;  ValueName: "IVersion";   ValueData: "00000001";                         Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Company";    ValueData: "Hardolf";                          Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Version";    ValueData: "{#AppVer}";                        Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "URL";        ValueData: "www.hardolf.dk";                   Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Copyright";  ValueData: "{#AppCopyrightText}";              Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: dword;  ValueName: "PluginMode"; ValueData: "00000001";                         Flags: uninsdeletekey;   Check: IsMc32
Root: HKLM32; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "ProdID";     ValueData: "MediaCenter.LyricsFinder.Plugin";  Flags: uninsdeletekey;   Check: IsMc32

Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder";                                                                                            Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: dword;  ValueName: "IVersion";   ValueData: "00000001";                         Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Company";    ValueData: "Hardolf";                          Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Version";    ValueData: "{#AppVer}";                        Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "URL";        ValueData: "www.hardolf.dk";                   Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "Copyright";  ValueData: "{#AppCopyrightText}";              Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: dword;  ValueName: "PluginMode"; ValueData: "00000001";                         Flags: uninsdeletekey;   Check: IsMc64
Root: HKLM64; Subkey: "SOFTWARE\J. River\Media Center {code:GetMcVersion}\Plugins\Interface\LyricsFinder"; ValueType: string; ValueName: "ProdID";     ValueData: "MediaCenter.LyricsFinder.Plugin";  Flags: uninsdeletekey;   Check: IsMc64

; Only the plug-in is a COM object; the stand-alone program uses LyricsFinderCore directly.
[Run]
Filename: "{win}\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe";   Parameters: "/codebase   LyricsFinderCore.dll";     WorkingDir: "{app}\"; StatusMsg: "Registering Plugin Core";   Flags:runascurrentuser;   Check: IsMc32
Filename: "{win}\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe";   Parameters: "/codebase   LyricsFinderPlugin.dll";   WorkingDir: "{app}\"; StatusMsg: "Registering Plugin";        Flags:runascurrentuser;   Check: IsMc32

Filename: "{win}\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"; Parameters: "/codebase   LyricsFinderCore.dll";     WorkingDir: "{app}\"; StatusMsg: "Registering Plugin Core";   Flags:runascurrentuser;   Check: IsMc64
Filename: "{win}\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"; Parameters: "/codebase   LyricsFinderPlugin.dll";   WorkingDir: "{app}\"; StatusMsg: "Registering Plugin";        Flags:runascurrentuser;   Check: IsMc64

[UninstallRun]
Filename: "{win}\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe";   Parameters: "/unregister LyricsFinderCore.dll";     WorkingDir: "{app}\"; Flags: runascurrentuser; StatusMsg: "UnRegistering Plugin Core";  Check: IsMc32; RunOnceId: "UnRegCore32"
Filename: "{win}\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe";   Parameters: "/unregister LyricsFinderPlugin.dll";   WorkingDir: "{app}\"; Flags: runascurrentuser; StatusMsg: "UnRegistering Plugin";       Check: IsMc32; RunOnceId: "UnRegPlugin32"

Filename: "{win}\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"; Parameters: "/unregister LyricsFinderCore.dll";     WorkingDir: "{app}\"; Flags: runascurrentuser; StatusMsg: "UnRegistering Plugin Core";  Check: IsMc64; RunOnceId: "UnRegCore64"
Filename: "{win}\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"; Parameters: "/unregister LyricsFinderPlugin.dll";   WorkingDir: "{app}\"; Flags: runascurrentuser; StatusMsg: "UnRegistering Plugin";       Check: IsMc64; RunOnceId: "UnRegPlugin64"
#endif

[code]
const
  OldUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#OldAppId}_is1';
#ifdef IsPlugin
  RootKeyName = 'HKEY_LOCAL_MACHINE';
  MainSubKey = 'SOFTWARE\J. River\Media Core\Installations';
  PathValueName = 'Path';
  SearchKeyVersionPos = 13;
  SearchKey = 'Media Center';
  SubFolder = 'Plugins\LyricsFinder';
var
  McInstDirs: TArrayOfString;
  McInstVersions: TArrayOfString;  // Display text, e.g. "35 (32-bit)"
  McInstNumbers: TArrayOfString;   // Version number only, e.g. "35"
  McInstIs64: array of Boolean;
  McVersion: String;
  McIs64: Boolean;
  McVersionPage: TInputOptionWizardPage;

procedure FindInstalledMcVersions(Is64: Boolean);
var
  AIdx: Integer;
  KIdx: Integer;
  StartPos: Integer;
  Path: String;
  SubKeyName: String;
  SubKeyNames: TArrayOfString;
  Version: String;
  SubKeysOK: Boolean;
  RegValueOK: Boolean;
  ArchitectureName: String;
begin
  if (Is64) then begin
    ArchitectureName := '64-bit';
    SubKeysOK := RegGetSubkeyNames(HKLM64, MainSubKey, SubKeyNames);
  end
  else begin
    ArchitectureName := '32-bit';
    SubKeysOK := RegGetSubkeyNames(HKLM32, MainSubKey, SubKeyNames);
  end;

  if SubKeysOK then begin
    for KIdx := 0 to GetArrayLength(SubKeyNames) - 1 do begin
      SubKeyName := SubKeyNames[KIdx];
      StartPos := Pos(LowerCase(SearchKey), LowerCase(SubKeyName));
      if StartPos > 0 then begin
        Version := Copy(SubKeyName, StartPos + SearchKeyVersionPos, Length(SubKeyName) - StartPos - SearchKeyVersionPos + 1);
        AIdx := GetArrayLength(McInstDirs);
        SetArrayLength(McInstDirs, AIdx + 1);
        SetArrayLength(McInstVersions, AIdx + 1);
        SetArrayLength(McInstNumbers, AIdx + 1);
        SetArrayLength(McInstIs64, AIdx + 1);

        if (Is64) then RegValueOK := RegQueryStringValue(HKLM64, MainSubKey + '\' + SubKeyName, PathValueName, Path)
        else RegValueOK := RegQueryStringValue(HKLM32, MainSubKey + '\' + SubKeyName, PathValueName, Path);

        if RegValueOK then begin
          if Copy(Path, Length(Path), 1) = '\' then Delete(Path, Length(Path), 1);
          McInstDirs[AIdx] := Path;
          McInstVersions[AIdx] := Version + ' (' + ArchitectureName + ')';
          McInstNumbers[AIdx] := Version;
          McInstIs64[AIdx] := Is64;
        end
        else begin
          MsgBox(Format('Installed Media Center path value not found in %s registry: "%s\%s\%s"', [ArchitectureName, RootKeyName, MainSubKey + '\' + SubKeyName, PathValueName]), mbError, MB_OK);
          Abort();
        end;
      end;
    end;
  end;
end;

procedure FindAllInstalledMcVersions();
begin
  FindInstalledMcVersions(False);
  FindInstalledMcVersions(True);
end;

function GetMcVersion(Param: String): String;
begin
  Result := McVersion;
end;

function IsMc32(): Boolean;
begin
  Result := not McIs64;
end;

function IsMc64(): Boolean;
begin
  Result := McIs64;
end;

function IsMcRunning(): Boolean;
{ Any running Media Center version counts: the version is not known yet when uninstalling. }
var
  Locator: Variant;
  Service: Variant;
  Processes: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Processes := Service.ExecQuery('SELECT ProcessId FROM Win32_Process WHERE Name LIKE ''Media Center %.exe''');
    Result := Processes.Count > 0;
  except
    // If WMI fails, do not block; at worst some files are left behind as before
  end;
end;

function WaitForMcToClose(): Boolean;
{ Media Center keeps the plug-in DLLs loaded, so they can be neither replaced nor removed while it runs.
  Returns False if the user gave up. }
begin
  Result := True;
  while IsMcRunning() do begin
    if SuppressibleMsgBox('JRiver Media Center is running.' + #13#10#13#10 +
       'Please close it, then click Retry.', mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then begin
      Result := False;
      Exit;
    end;
  end;
end;

function InitializeUninstall(): Boolean;
begin
  Result := WaitForMcToClose();
end;
#endif

function RemoveOldCombinedInstallation(): Boolean;
{ Removes an installation made by the old combined installer, after asking the user.
  Returns False if it is still there, i.e. Setup must not continue.
  Setup runs in 32-bit mode, so HKLM is the 32-bit view where Inno wrote the entry. }
var
  UninstallString: String;
  ResultCode: Integer;
begin
  Result := True;
  if not RegQueryStringValue(HKLM, OldUninstallKey, 'UninstallString', UninstallString) then
    Exit;

  if MsgBox('An earlier version of LyricsFinder (plug-in and/or stand-alone) is installed and must be removed first.' + #13#10#13#10 +
     'Your settings and lyric services are kept.' + #13#10#13#10 +
     'Remove it now?', mbConfirmation, MB_YESNO) <> IDYES then begin
    Result := False;
    Exit;
  end;

  if not Exec(RemoveQuotes(UninstallString), '/SILENT /NORESTART /SUPPRESSMSGBOXES', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    ResultCode := -1;

  if RegKeyExists(HKLM, OldUninstallKey) then begin
    MsgBox(Format('The earlier version of LyricsFinder could not be removed (code %d).' + #13#10#13#10 +
      'Please uninstall "{#BaseAppName}" from Settings > Apps > Installed apps, then run this setup again.', [ResultCode]), mbError, MB_OK);
    Result := False;
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
{ Announces the removal on the Ready page; the question itself is asked when Install is clicked. }
begin
  Result := '';
  if RegKeyExists(HKLM, OldUninstallKey) then
    Result := 'The earlier version of LyricsFinder will be removed first (your settings are kept)' + NewLine + NewLine;
  if MemoDirInfo <> '' then
    Result := Result + MemoDirInfo + NewLine + NewLine;
  if MemoGroupInfo <> '' then
    Result := Result + MemoGroupInfo + NewLine + NewLine;
  if MemoTasksInfo <> '' then
    Result := Result + MemoTasksInfo + NewLine + NewLine;
end;

function InitializeSetup(): Boolean;
begin
  Result := False;
#ifdef IsPlugin
  McVersion := '';
  McIs64 := IsWin64;
  FindAllInstalledMcVersions();

  if GetArrayLength(McInstDirs) < 1 then begin
    MsgBox('You must install JRiver Media Center before you can install the LyricsFinder plug-in.', mbError, MB_OK);
    Exit;
  end;
#endif
  // The stand-alone program needs no local Media Center: it may connect to one on another machine
  Result := True;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
{ Runs after the user clicked Install, so a cancelled setup never removes the old installation. }
begin
#ifdef IsPlugin
  if not WaitForMcToClose() then begin
    Result := 'Setup cannot continue while JRiver Media Center is running.';
    Exit;
  end;
#endif
  if RemoveOldCombinedInstallation() then
    Result := ''
  else
    Result := 'Setup cannot continue while the earlier version of LyricsFinder is installed.';
end;

#ifdef IsPlugin
procedure InitializeWizard();
var
  Idx: Integer;
begin
  McVersionPage := CreateInputOptionPage(wpWelcome,
    'Media Center version', '',
    'Please select your installed JRiver Media Center version that you want the LyricsFinder plug-in installed to, then click Next.',
    True, False);

  // Fill the version page; the last one found is preselected
  for Idx := 0 to GetArrayLength(McInstVersions) - 1 do
    McVersionPage.Add(Format('%s %s', [SearchKey, McInstVersions[Idx]]));
  McVersionPage.SelectedValueIndex := GetArrayLength(McInstVersions) - 1;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Idx: Integer;
begin
  Result := True;
  if CurPageID = McVersionPage.ID then begin
    Idx := McVersionPage.SelectedValueIndex;
    McVersion := McInstNumbers[Idx];
    McIs64 := McInstIs64[Idx];
    WizardForm.DirEdit.Text := Format('%s\%s', [McInstDirs[Idx], SubFolder]);
  end;
end;
#endif
