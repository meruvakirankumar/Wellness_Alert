#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

[Setup]
AppId={{9B7D4C38-4E2A-4D7F-9A61-7C3E8B5F2041}
AppName=Wellness Flag
AppVersion={#MyAppVersion}
AppVerName=Wellness Flag {#MyAppVersion}
AppPublisher=Kirankumar Meruva
AppPublisherURL=https://github.com/meruvakirankumar/Wellness_Alert
AppSupportURL=https://github.com/meruvakirankumar/Wellness_Alert/issues
AppUpdatesURL=https://github.com/meruvakirankumar/Wellness_Alert/releases
DefaultDirName={autopf}\WellnessFlag
DefaultGroupName=Wellness Flag
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=output
OutputBaseFilename=WellnessFlag-Setup
SetupIconFile=..\Assets\WellnessFlag.ico
UninstallDisplayIcon={app}\WellnessFlag.exe
UninstallDisplayName=Wellness Flag
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "staging\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Wellness Flag"; Filename: "{app}\WellnessFlag.exe"
Name: "{autodesktop}\Wellness Flag"; Filename: "{app}\WellnessFlag.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\WellnessFlag.exe"; Description: "{cm:LaunchProgram,Wellness Flag}"; Flags: nowait postinstall skipifsilent

[Code]
procedure StopRunningApp();
var
  ResultCode: Integer;
begin
  if CheckForMutexes('Local\WellnessFlag.Desktop') then
  begin
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM WellnessFlag.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(500);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    StopRunningApp();
end;

function InitializeUninstall(): Boolean;
begin
  StopRunningApp();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'WellnessFlag');
end;
