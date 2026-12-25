; Instalador do TUF LC III Control (Inno Setup 6).
; Compilar: .\build-installer.ps1 (publica o exe e roda o ISCC) ou ISCC.exe TufLc3Control.iss
; Instala por usuario (sem UAC) em %LOCALAPPDATA%\Programs\TufLc3Control; o usuario pode escolher "para todos" no dialogo.

#define MyAppName "TUF LC III Control"
#define MyAppVersion "0.2.1"
#define MyAppExeName "TufLc3Control.exe"
#define MyAppPublisher "tuf-lc3-control"
#define SourceDir "..\publish"

[Setup]
AppId={{6C8F2E51-3B1D-4F0A-9C77-2A4E1B7D5E10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\TufLc3Control
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=output
OutputBaseFilename=TufLc3Control-Setup-{#MyAppVersion}
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
ShowLanguageDialog=no
CloseApplications=yes
RestartApplications=no
MinVersion=10.0

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
brazilianportuguese.StartWithWindows=Iniciar com o Windows (minimizado na bandeja)
brazilianportuguese.DesktopIcon=Criar atalho na área de trabalho
brazilianportuguese.LaunchNow=Abrir o {#MyAppName} agora
brazilianportuguese.RemoveSettings=Remover também as configurações (%APPDATA%\TufLc3Control)?
brazilianportuguese.Intro=Controle leve das fans ARGB e do LCD do ASUS TUF Gaming LC III 360 ARGB LCD.%n%nFica na bandeja do sistema e não instala serviço nem driver (a temperatura da CPU no LCD precisa do driver PawnIO, instalado à parte). Os serviços do Armoury Crate / LightingService precisam estar parados, pois disputam o mesmo dispositivo USB.

[Tasks]
Name: "startup"; Description: "{cm:StartWithWindows}"; GroupDescription: "Opções:"
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "Opções:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\reverter-asus.ps1"; DestDir: "{app}\extras"; Flags: ignoreversion skipifsourcedoesntexist
Source: "..\captura\*"; DestDir: "{app}\extras\captura"; Flags: ignoreversion recursesubdirs; Excludes: "*.pcap,output\*"

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--show"
Name: "{autoprograms}\{#MyAppName} (README)"; Filename: "{app}\README.md"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--show"; Tasks: desktopicon

[Registry]
; mesma chave que o app usa na aba Geral ("Iniciar com o Windows"); removida na desinstalacao
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "TufLc3Control"; ValueData: """{app}\{#MyAppExeName}"" --minimized"; Flags: uninsdeletevalue; Tasks: startup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "TufLc3Control"; Flags: deletevalue uninsdeletevalue; Tasks: not startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--show"; Description: "{cm:LaunchNow}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; fecha o app mesmo elevado e remove a tarefa agendada de inicio como administrador (pede UAC so se ela existir)
Filename: "{app}\{#MyAppExeName}"; Parameters: "--uninstall"; RunOnceId: "Cleanup"
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#MyAppExeName} /F /T"; Flags: runhidden; RunOnceId: "KillApp"

[Code]
procedure InitializeWizard;
begin
  WizardForm.WelcomeLabel2.Caption := CustomMessage('Intro');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  // fecha uma instancia aberta na bandeja antes de trocar o exe. O --quit alcanca o app elevado, que o taskkill
  // nao fecha; ewNoWait porque versoes ate a 0.2.0 nao conhecem --quit e ficariam abertas (o taskkill resolve)
  if FileExists(ExpandConstant('{app}\{#MyAppExeName}')) then
  begin
    Exec(ExpandConstant('{app}\{#MyAppExeName}'), '--quit', '', SW_HIDE, ewNoWait, ResultCode);
    Sleep(3000);
  end;
  Exec(ExpandConstant('{cmd}'), '/C taskkill /IM {#MyAppExeName} /F /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(500);
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Dir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    Dir := ExpandConstant('{userappdata}\TufLc3Control');
    // em desinstalacao silenciosa nunca apaga as configuracoes
    if DirExists(Dir) and (not UninstallSilent) then
      if MsgBox(CustomMessage('RemoveSettings'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(Dir, True, True, True);
  end;
end;
