; Sampo installer, built with Inno Setup 6 (https://jrsoftware.org/isinfo.php).
;
;   iscc /DAppVersion=1.0.0 /DSourceDir=..\publish\win-x64 /DOutputDir=..\artifacts installer\Sampo.iss
;
; Installs for the current user only, in %LOCALAPPDATA%\Programs\Sampo: no administrator rights, no UAC prompt.
; The uninstaller closes Sampo, removes its start-with-Windows entry, and asks whether to keep the settings.

#ifndef AppVersion
  #define AppVersion "1.0.1"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

#define AppName "Sampo"
#define AppExe "Sampo.exe"
#define AppUrl "https://github.com/lefaune/sampo"

[Setup]
; Never change AppId: Windows recognises updates and the uninstaller by it.
AppId={{6F4B7C1E-3A52-4D8B-9E0F-5A7C2D19B3E4}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=lefaune
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=Sampo-{#AppVersion}-setup-x64
SetupIconFile=..\src\Sampo.Desktop\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
WizardStyle=modern
WizardImageFile=wizard-100.bmp,wizard-150.bmp,wizard-200.bmp
WizardSmallImageFile=wizard-small-100.bmp,wizard-small-150.bmp,wizard-small-200.bmp
Compression=lzma2/max
SolidCompression=yes
; Sampo is closed by [Code] below; the Restart Manager is the fallback for anything still open.
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
en.StartWithWindows=Start Sampo with Windows
fr.StartWithWindows=Démarrer Sampo avec Windows
de.StartWithWindows=Sampo mit Windows starten
en.Launch=Open Sampo now
fr.Launch=Ouvrir Sampo maintenant
de.Launch=Sampo jetzt öffnen
en.KeepSettings=Keep your Sampo settings, favorites and history?%n%nChoose No to delete them too. Your images are never touched.
fr.KeepSettings=Garder vos réglages, favoris et historique de Sampo ?%n%nChoisissez Non pour les supprimer aussi. Vos images ne sont jamais touchées.
de.KeepSettings=Einstellungen, Favoriten und Verlauf von Sampo behalten?%n%nWählen Sie Nein, um sie ebenfalls zu löschen. Ihre Bilder werden nie angetastet.

[Tasks]
Name: "startup"; Description: "{cm:StartWithWindows}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; The same entry the app's "Start with Windows" switch writes, so the two stay in step.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; ValueData: """{app}\{#AppExe}"" --tray"; Tasks: startup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; ValueType: none; ValueName: "{#AppName}"; Flags: deletevalue dontcreatekey; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';

// Asks a running Sampo to quit (Sampo.exe --quit waits until it has).
procedure CloseSampo(const Exe: String);
var
  Code: Integer;
begin
  if FileExists(Exe) then
  begin
    Exec(Exe, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseSampo(ExpandConstant('{app}\{#AppExe}'));
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  CloseSampo(ExpandConstant('{app}\{#AppExe}'));
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // Written by the installer or by the app's switch: removed either way.
    RegDeleteValue(HKCU, RunKey, '{#AppName}');
    RegDeleteValue(HKCU, ApprovedKey, '{#AppName}');
  end;

  if CurUninstallStep = usPostUninstall then
  begin
    Data := ExpandConstant('{localappdata}\{#AppName}');
    // A silent uninstall keeps the settings, like answering Yes.
    if DirExists(Data) and not UninstallSilent() then
      if SuppressibleMsgBox(CustomMessage('KeepSettings'), mbConfirmation, MB_YESNO, IDYES) = IDNO then
        DelTree(Data, True, True, True);
  end;
end;
