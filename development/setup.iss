#define Title "白銀の城 コントローラー変換"
#define Version "1.2.0"
[Setup]
#ifdef SignedRelease
SignTool=SilverPalaceSign
SignedUninstaller=yes
SignToolRetryCount=0
#endif
AppId=Mari.SilverPalacePad
AppName={cm:PadTitle}
UsePreviousLanguage=no
LanguageDetectionMethod=uilanguage
ShowLanguageDialog=yes
AppVersion={#Version}
AppPublisher=Mari
VersionInfoCompany=Mari
VersionInfoProductName={#Title}
VersionInfoDescription={#Title}
VersionInfoVersion={#Version}.0
VersionInfoProductVersion={#Version}.0
VersionInfoProductTextVersion={#Version}
DefaultDirName={localappdata}\Programs\Mari\SilverPalacePad
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
DisableDirPage=auto
WizardStyle=modern
SetupIconFile=pad.ico
Uninstallable=yes
CreateUninstallRegKey=yes
UninstallDisplayIcon={app}\SilverPalacePad.exe
UninstallDisplayName={#Title}
OutputDir=dist
OutputBaseFilename=SilverPalacePad-Setup-{#Version}-x64
Compression=lzma2
SolidCompression=yes
CloseApplications=no
RestartApplications=no
AppMutex=Local\Mari.SilverPalacePad
SetupMutex=Local\Mari.SilverPalacePad.Setup
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
[CustomMessages]
japanese.PadTitle={#Title}
english.PadTitle=Silver Palace Controller Converter
japanese.StartAfterSetup=アプリを起動し、必要な場合は ViGEmBus をインストールする
english.StartAfterSetup=Open the app and install ViGEmBus if needed
[Messages]
japanese.FinishedLabel=初期設定では Windows へのサインイン時に常駐します。後から変更できます。%n%nチェックを付けたまま起動すると、未導入の ViGEmBus を WinGet で自動ダウンロードしてインストールします。管理者の承認が必要です。%n%nViGEmBus は開発が終了した外部ドライバーです。
japanese.FinishedLabelNoIcons=初期設定では Windows へのサインイン時に常駐します。後から変更できます。%n%nチェックを付けたまま起動すると、未導入の ViGEmBus を WinGet で自動ダウンロードしてインストールします。管理者の承認が必要です。%n%nViGEmBus は開発が終了した外部ドライバーです。
english.FinishedLabel=By default, the app starts in the system tray when you sign in. You can change this later.%n%nIf the box below is checked and ViGEmBus is missing, WinGet will download and install it. Windows will ask for administrator approval.%n%nViGEmBus is a third-party driver that is no longer maintained.
english.FinishedLabelNoIcons=By default, the app starts in the system tray when you sign in. You can change this later.%n%nIf the box below is checked and ViGEmBus is missing, WinGet will download and install it. Windows will ask for administrator approval.%n%nViGEmBus is a third-party driver that is no longer maintained.
[Files]
Source: "bin\SilverPalacePad.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\SilverPalacePad.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\pad.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\SDL3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\ViGEmClient.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\SDL-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\ViGEm-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "使い方.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "How to use.txt"; DestDir: "{app}"; Flags: ignoreversion
[Registry]
Root: HKCU; Subkey: "Software\Mari\SilverPalacePad\Resident"; ValueType: dword; ValueName: "Enabled"; ValueData: "1"; Flags: createvalueifdoesntexist uninsdeletekey
Root: HKCU; Subkey: "Software\Mari\SilverPalacePad\Resident"; ValueType: dword; ValueName: "Paused"; ValueData: "0"; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Mari\SilverPalacePad\Resident"; ValueType: string; ValueName: "ExitLogon"; ValueData: ""; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Mari\SilverPalacePad\Resident"; ValueType: string; ValueName: "Attempts"; ValueData: ""; Flags: createvalueifdoesntexist
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "MariSilverPalacePad"; ValueData: """{app}\SilverPalacePad.exe"" --tray"; Flags: uninsdeletevalue; Check: WantsStartup
[Icons]
Name: "{userprograms}\{code:GetShortcutTitle}"; Filename: "{app}\SilverPalacePad.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\{code:GetShortcutTitle}"; Filename: "{app}\SilverPalacePad.exe"; WorkingDir: "{app}"
[Run]
Filename: "{app}\SilverPalacePad.exe"; Parameters: "--setup-driver"; Description: "{cm:StartAfterSetup}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
const
  StateKey = 'Software\Mari\SilverPalacePad\Resident';
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Mari.SilverPalacePad_is1';
var
  ShortcutTitle: String;

function ChosenLanguage: String;
begin
  if ActiveLanguage = 'japanese' then
    Result := 'ja'
  else
    Result := 'en';
end;

function GetShortcutTitle(Param: String): String;
begin
  Result := ShortcutTitle;
end;

procedure PrepareLanguage;
var
  Previous: String;
begin
  { Keep the existing shortcut names on upgrade, including the original Japanese pair. }
  ShortcutTitle := CustomMessage('PadTitle');
  if RegKeyExists(HKCU, UninstallKey) then begin
    if RegQueryStringValue(HKCU, StateKey, 'ShortcutLanguage', Previous) and (Previous = 'en') then
      ShortcutTitle := 'Silver Palace Controller Converter'
    else
      ShortcutTitle := '{#Title}';
  end;
end;

procedure SaveLanguage;
begin
  { Only an interactive language choice should override Windows or a saved app preference. }
  if not WizardSilent then
    RegWriteStringValue(HKCU, StateKey, 'Language', ChosenLanguage);
  if ShortcutTitle = '{#Title}' then
    RegWriteStringValue(HKCU, StateKey, 'ShortcutLanguage', 'ja')
  else
    RegWriteStringValue(HKCU, StateKey, 'ShortcutLanguage', 'en');
end;

function WantsStartup: Boolean;
var
  Enabled: Cardinal;
begin
  if RegValueExists(HKCU, StateKey, 'Enabled') then
    Result := RegQueryDWordValue(HKCU, StateKey, 'Enabled', Enabled) and (Enabled = 1)
  else
    Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then begin
    PrepareLanguage;
    RegWriteDWordValue(HKCU, StateKey, 'Maintenance', 1);
  end;
  if CurStep = ssPostInstall then begin
    SaveLanguage;
    if not WantsStartup then
      RegDeleteValue(HKCU, StartupKey, 'MariSilverPalacePad');
    RegWriteDWordValue(HKCU, StateKey, 'Maintenance', 0);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then begin
    RegWriteDWordValue(HKCU, StateKey, 'Maintenance', 1);
    RegDeleteValue(HKCU, StartupKey, 'MariSilverPalacePad');
  end;
end;
