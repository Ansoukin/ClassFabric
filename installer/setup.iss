#define AppName "ClassFabric"
#ifndef AppVersion
#define AppVersion GetCmdParam("AppVersion", "2.0.0")
#endif
#define AppPublisher "ClassFabric"
#define AppURL "https://classisland.tech/"
#define AppExeName "ClassFabric.exe"

#ifndef SourceDir
#define SourceDir "D:/a/ClassFabric/ClassFabric/out_artifacts/out_appBase_windows_x64_full_folder"
#endif

[Files]
Source: "{#SourceDir}/*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Setup]
AppId={{09B0F8C9-4C5C-4762-9288-7D5C3F72B09D}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
DefaultDirName={autopf}\{#AppName}
UninstallDisplayIcon={app}\{#AppExeName}
DisableProgramGroupPage=yes
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no
LicenseFile={#GetEnv("GITHUB_WORKSPACE") + "\\LICENSE.txt"}
SetupIconFile={#GetEnv("GITHUB_WORKSPACE") + "\\ClassIsland\\Assets\\AppLogo.ico"}
SolidCompression=yes
; WizardStyle=modern dynamic windows11
#if Arch == "x64"
  ArchitecturesInstallIn64BitMode=x64
  ArchitecturesAllowed=x64
#elif Arch == "arm64"
  ArchitecturesInstallIn64BitMode=arm64
  ArchitecturesAllowed=arm64
#else
  ; x86 不需要特殊设置，默认即可
  ArchitecturesAllowed=x86 x64 arm64
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "languages\\ChineseSimplified.isl"
Name: "chinesetraditional"; MessagesFile: "languages\\ChineseTraditional.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExeName}"; Parameters: "-m"; Flags: nowait runasoriginaluser; Check: ShouldLaunchAfterSilentUpdate

[Code]
function HasCommandLineSwitch(const SwitchName: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(ParamStr(I), SwitchName) = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function ShouldLaunchAfterSilentUpdate(): Boolean;
begin
  Result := WizardSilent and HasCommandLineSwitch('/LAUNCHAFTERUPDATE');
end;

// 替代静态 AppMutex：交互安装保留“关闭运行中实例”提示；
// 静默自动更新（/VERYSILENT）不再撞锁秒退，而是轮询等待旧进程退场释放互斥锁（最多 15 秒）。
function InitializeSetup(): Boolean;
var
  WaitAttempts: Integer;
begin
  Result := True;

  if WizardSilent then
  begin
    WaitAttempts := 0;
    while CheckForMutexes('Global\ClassIsland.Lock') and (WaitAttempts < 60) do
    begin
      Sleep(250);
      WaitAttempts := WaitAttempts + 1;
    end;

    if CheckForMutexes('Global\ClassIsland.Lock') then
    begin
      Log('Timed out waiting for Global\ClassIsland.Lock to be released.');
      Result := False;
    end;
    Exit;
  end;

  while CheckForMutexes('Global\ClassIsland.Lock') do
  begin
    if MsgBox(FmtMessage(SetupMessage(msgSetupAppRunningError), ['{#AppName}']), mbError, MB_OKCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;
// 新版本部署目录确认落盘后再清扫历史 app-* 目录：避免中途取消安装破坏旧版，
// 同时利用安装程序的管理员权限清理 Program Files 下的旧部署并防止覆盖降级失效。
procedure CleanupOldDeployments();
var
  AppDir: String;
  CurrentDirName: String;
  FindRec: TFindRec;
  TargetDir: String;
begin
  AppDir := AddBackslash(ExpandConstant('{app}'));
  if FileExists(AppDir + 'Debug_MultiInstancesMode') then
    Exit;

  CurrentDirName := 'app-{#AppVersion}-0';
  if not DirExists(AppDir + CurrentDirName) then
    Exit;

  if FindFirst(AppDir + 'app-*', FindRec) then
  begin
    try
      repeat
        if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
           (FindRec.Name <> '.') and (FindRec.Name <> '..') and
           (CompareText(FindRec.Name, CurrentDirName) <> 0) then
        begin
          TargetDir := AppDir + FindRec.Name;
          if not DelTree(TargetDir, True, True, True) then
          begin
            if DirExists(TargetDir) then
              SaveStringToFile(AddBackslash(TargetDir) + '.destroy', '', False);
          end;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    CleanupOldDeployments();
end;
