; JiGe 1.0.9 public release candidate. Installer performs no network requests.
#ifndef PayloadDir
  #define PayloadDir "payload"
#endif
#ifdef Fixture
  #define AppName "几格（隔离验收）"
#else
  #define AppName "几格"
#endif
#define AppVersion "1.0.9"
#define WidgetExe "几格桌面组件.exe"
#define PanelExe "几格电量探测.exe"
#ifdef Fixture
  #define BuildName "JiGe-1.0.9-Setup-x64-FIXTURE"
#else
  #define BuildName "JiGe-1.0.9-Setup-x64"
#endif

[Setup]
#ifdef Fixture
AppId={{6A8E1DB8-1248-4E67-A11B-105514BF6C6A}
SetupMutex=Local\JiGe.Setup.Fixture091
CreateUninstallRegKey=no
UsePreviousAppDir=no
UsePreviousTasks=no
#else
; Stable application identity for all subsequent upgrades. Never change by version.
AppId={{A96B2F55-75A3-4F43-9DD8-47318F50EF16}
AppMutex=Local\JiGe.DesktopWidget
SetupMutex=Local\JiGe.Setup
CreateUninstallRegKey=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes
#endif
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=几格
VersionInfoVersion=1.0.9.0
VersionInfoCompany=几格
VersionInfoDescription=几格安装程序
VersionInfoProductName=几格
DefaultDirName={code:DefaultInstallDir}
DefaultGroupName=几格
DisableDirPage=no
DisableProgramGroupPage=yes
AllowRootDirectory=no
AllowNoIcons=no
DisableWelcomePage=no
DisableReadyPage=no
DisableFinishedPage=no
DisableStartupPrompt=yes
PrivilegesRequired=lowest
SetupArchitecture=x64
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0
Uninstallable=yes
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#WidgetExe}
UninstallLogMode=append
CloseApplications=no
RestartApplications=no
RestartIfNeededByRun=no
AlwaysRestart=no
OutputDir=output
OutputBaseFilename={#BuildName}
SetupIconFile={#PayloadDir}\assets\几格.ico
WizardSmallImageFile={#PayloadDir}\assets\logo-small.png
WizardSmallImageFileDynamicDark={#PayloadDir}\assets\logo-small.png
WizardImageFile={#PayloadDir}\assets\wizard-light.png
WizardImageFileDynamicDark={#PayloadDir}\assets\wizard-dark.png
WizardStyle=modern dynamic windows11
Compression=lzma2/max
SolidCompression=yes
ShowLanguageDialog=no
; This installer performs no network requests. Update discovery/validation is in the app.

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "快捷方式："
Name: "startup"; Description: "登录 Windows 时启动几格"; GroupDescription: "启动选项："; Flags: unchecked

[Files]
Source: "{#PayloadDir}\{#WidgetExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\{#PanelExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\设备兼容目录.csv"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\NOTICE.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\backend\*"; DestDir: "{app}\backend"; Flags: ignoreversion recursesubdirs createallsubdirs

Source: "{#PayloadDir}\assets\*"; DestDir: "{app}\assets"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PayloadDir}\theme-center-assets\*"; DestDir: "{app}\theme-center-assets"; Flags: ignoreversion recursesubdirs createallsubdirs


[InstallDelete]
; Remove only obsolete candidate-owned mock catalog assets. Never touch profile or installed user theme data.
Type: files; Name: "{app}\sample-feed\page1.txt"
Type: files; Name: "{app}\sample-feed\page2.txt"
Type: files; Name: "{app}\sample-feed\cloud.apricot.cover"
Type: files; Name: "{app}\sample-feed\cloud.apricot.jigetheme"
Type: files; Name: "{app}\sample-feed\fjord.pine.cover"
Type: files; Name: "{app}\sample-feed\fjord.pine.jigetheme"
Type: files; Name: "{app}\sample-feed\night.lilac.cover"
Type: files; Name: "{app}\sample-feed\night.lilac.jigetheme"
Type: files; Name: "{app}\sample-feed\sea.dawn.cover"
Type: files; Name: "{app}\sample-feed\sea.dawn.jigetheme"
Type: files; Name: "{app}\sample-feed\earth.dune.cover"
Type: files; Name: "{app}\sample-feed\earth.dune.jigetheme"
Type: files; Name: "{app}\sample-feed\garden.rose.cover"
Type: files; Name: "{app}\sample-feed\garden.rose.jigetheme"
Type: dirifempty; Name: "{app}\sample-feed"

[Icons]
#ifdef Fixture
; The fixture writes shortcuts only inside its explicitly chosen staging directory.
Name: "{app}\验收快捷方式\开始菜单\几格"; Filename: "{app}\{#WidgetExe}"; WorkingDir: "{app}"
Name: "{app}\验收快捷方式\开始菜单\卸载几格"; Filename: "{uninstallexe}"
Name: "{app}\验收快捷方式\桌面\几格"; Filename: "{app}\{#WidgetExe}"; WorkingDir: "{app}"; Tasks: desktopicon
#else
Name: "{autoprograms}\几格\几格"; Filename: "{app}\{#WidgetExe}"; WorkingDir: "{app}"
Name: "{autoprograms}\几格\卸载几格"; Filename: "{uninstallexe}"
Name: "{autodesktop}\几格"; Filename: "{app}\{#WidgetExe}"; WorkingDir: "{app}"; Tasks: desktopicon
#endif

#ifndef Fixture
[Run]
Filename: "{app}\{#WidgetExe}"; WorkingDir: "{app}"; Description: "安装后启动几格"; Flags: postinstall nowait skipifsilent unchecked
#endif

[Code]
const
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupName = 'JiGeDesktopWidget';
  StartupApprovalKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{A96B2F55-75A3-4F43-9DD8-47318F50EF16}_is1';
var
  StartupPrimed: Boolean;

function GetDriveTypeW(Root: String): Cardinal;
  external 'GetDriveTypeW@kernel32.dll stdcall';

function DefaultInstallDir(Param: String): String;
begin
#ifdef Fixture
  Result := ExpandConstant('{src}\..\qa-runs\manual-fixture');
#else
  { DRIVE_FIXED = 3; use D: first only for a fixed accessible drive. }
  if DirExists('D:\') and (GetDriveTypeW('D:\') = 3) then
    Result := 'D:\几格'
  else
    Result := ExpandConstant('{localappdata}\Programs\几格');
#endif
end;

function NormalPath(P: String): String;
begin
  Result := AddBackslash(ExpandFileName(P));
end;

function IsSamePath(A, B: String): Boolean;
begin
  Result := CompareText(NormalPath(A), NormalPath(B)) = 0;
end;

function ContainsPath(Parent, Child: String): Boolean;
var
  A, B: String;
begin
  A := NormalPath(Parent);
  B := NormalPath(Child);
  Result := CompareText(Copy(B, 1, Length(A)), A) = 0;
end;

function ExistingInstallDir(): String;
begin
  Result := '';
#ifndef Fixture
  if not RegQueryStringValue(HKCU, UninstallKey, 'InstallLocation', Result) then
    Result := '';
#endif
end;

function CheckDestination(Path: String): String;
var
  DataFolder, Existing: String;
begin
  Result := '';
#ifdef Fixture
  if (not ContainsPath(ExpandConstant('{src}\..\qa-runs'), Path)) or IsSamePath(ExpandConstant('{src}\..\qa-runs'), Path) then
  begin
    Result := '隔离验收版只能安装至指定的 qa-runs 子目录。';
    Exit;
  end;
#endif
  DataFolder := ExpandConstant('{localappdata}\JiGe');
  { The application's data remains separate and is never overwritten. }
  if ContainsPath(DataFolder, Path) or ContainsPath(Path, DataFolder) then
  begin
    Result := '请选择单独的程序安装目录。不能使用或包含几格的设置、历史数据目录。';
    Exit;
  end;
  if ContainsPath(ExpandConstant('{win}'), Path) then
  begin
    Result := '请勿将几格安装到 Windows 系统目录。';
    Exit;
  end;
  Existing := ExistingInstallDir;
  if (Existing <> '') and DirExists(Existing) and (not IsSamePath(Existing, Path)) then
    Result := '检测到几格已经安装。升级请沿用原安装位置；如需迁移，请先正常卸载，再安装到新位置（设置与历史保留）。';
end;

function RunningJiGe(var Known: Boolean): Boolean;
#ifndef Fixture
var
  Locator, Service, Processes: Variant;
#endif
begin
  Result := False;
  Known := True;
#ifndef Fixture
  if CheckForMutexes('Local\JiGe.DesktopWidget') then
  begin Result := True; Exit; end;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Processes := Service.ExecQuery('SELECT Name FROM Win32_Process WHERE Name = ''几格桌面组件.exe'' OR Name = ''几格电量探测.exe''');
    Result := Processes.Count > 0;
  except
    Known := False;
    Log('Could not verify the two JiGe process names; cannot safely replace running files.');
  end;
#endif
end;

function RunningCheck(): String;
var Known: Boolean;
begin
  Result := '';
  if RunningJiGe(Known) then
    Result := '检测到几格正在运行。请从托盘退出几格并关闭控制面板，再继续。安装程序不会强制退出任何程序。'
  else if not Known then
    Result := '暂时无法核实几格是否已退出。为避免覆盖正在使用的文件，本次操作已暂停，请退出程序并稍后重试。';
end;

function InitializeSetup(): Boolean;
var Err: String;
begin
  Err := RunningCheck();
  Result := Err = '';
  if not Result then SuppressibleMsgBox(Err, mbError, MB_OK, IDOK);
end;

function InitializeUninstall(): Boolean;
var Err: String;
begin
  Err := RunningCheck();
  Result := Err = '';
  if not Result then SuppressibleMsgBox(Err, mbError, MB_OK, IDOK);
end;

function StartupCommand(Path: String): String;
begin
  Result := '"' + AddBackslash(Path) + '{#WidgetExe}' + '"';
end;

function ReadStartup(Path: String; var Current: String): Boolean;
#ifdef Fixture
var Data: AnsiString;
#endif
begin
#ifdef Fixture
  Result := LoadStringFromFile(AddBackslash(Path) + 'startup.fixture', Data);
  if Result then Current := UTF8Decode(Data);
#else
  Result := RegQueryStringValue(HKCU, StartupKey, StartupName, Current);
#endif
end;

function IsThisStartup(Path: String): Boolean;
var Current: String;
begin
  Result := ReadStartup(Path, Current) and
    ((CompareText(Trim(Current), StartupCommand(Path)) = 0) or
     (CompareText(Trim(Current), AddBackslash(Path) + '{#WidgetExe}') = 0));
end;

function StartupAllowed(Path: String): Boolean;
#ifndef Fixture
var State: AnsiString;
#endif
begin
#ifdef Fixture
  Result := not FileExists(AddBackslash(Path) + 'startup-disabled.fixture');
#else
  Result := True;
  if RegQueryBinaryValue(HKCU, StartupApprovalKey, StartupName, State) then
    if Length(State) > 0 then Result := (Ord(State[1]) = 2) or (Ord(State[1]) = 6);
#endif
end;

function WriteStartup(Path: String): Boolean;
begin
#ifdef Fixture
  Result := SaveStringToFile(AddBackslash(Path) + 'startup.fixture',
    UTF8Encode(StartupCommand(Path)), False);
#else
  Result := RegWriteStringValue(HKCU, StartupKey, StartupName, StartupCommand(Path));
#endif
end;

function ClearStartup(Path: String): Boolean;
begin
#ifdef Fixture
  Result := DeleteFile(AddBackslash(Path) + 'startup.fixture');
#else
  Result := RegDeleteValue(HKCU, StartupKey, StartupName);
#endif
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and (not StartupPrimed) and (not WizardSilent) then
  begin
    StartupPrimed := True;
    if IsThisStartup(WizardDirValue) then WizardSelectTasks('startup')
    else WizardSelectTasks('!startup');
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var Err: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    Err := CheckDestination(WizardDirValue);
    Result := Err = '';
    if not Result then MsgBox(Err, mbError, MB_OK);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := CheckDestination(WizardDirValue);
  if Result = '' then Result := RunningCheck();
end;

function HasExplicitStartupTask(): Boolean;
var I: Integer; S: String;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    S := Uppercase(ParamStr(I));
    if Pos('/TASKS=', S) = 1 then
    begin Result := True; Exit; end;
    if (Pos('/MERGETASKS=', S) = 1) and (Pos('STARTUP', S) > 0) then
    begin Result := True; Exit; end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var AppDir, Current: String;
begin
  if CurStep <> ssPostInstall then Exit;
  AppDir := ExpandConstant('{app}');
  if WizardSilent and (not HasExplicitStartupTask()) then
  begin
    Log('Silent install has no explicit startup task; startup choice preserved.');
    Exit;
  end;
  if WizardIsTaskSelected('startup') then
  begin
    if ReadStartup(AppDir, Current) and (not IsThisStartup(AppDir)) then
    begin
      Log('Startup target belongs to another installation; left unchanged.');
      SuppressibleMsgBox('已保留其他路径的几格启动项。如需切换，请在几格的通用设置中重新设置。', mbInformation, MB_OK, IDOK);
      Exit;
    end;
    if not WriteStartup(AppDir) or not IsThisStartup(AppDir) then
      SuppressibleMsgBox('程序已安装，但未能设置开机启动。可稍后在几格内重新设置。', mbInformation, MB_OK, IDOK)
    else if not StartupAllowed(AppDir) then
    begin
      Log('Windows startup approval is disabled; left unchanged.');
      SuppressibleMsgBox('Windows 仍禁用了几格的开机启动。请打开 Windows 设置中的「应用 → 启动」，手动启用几格。', mbInformation, MB_OK, IDOK);
    end;
  end else if IsThisStartup(AppDir) then
    if not ClearStartup(AppDir) then
      SuppressibleMsgBox('未能关闭开机启动。请在几格的通用设置中重试。', mbInformation, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if IsThisStartup(ExpandConstant('{app}')) then
      ClearStartup(ExpandConstant('{app}'));
  { No UninstallDelete wildcard or user-data path. Inno removes logged app files only. }
end;

