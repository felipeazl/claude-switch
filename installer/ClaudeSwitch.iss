; Instalador do Claude Switch (Inno Setup 6.7 ou mais novo). Instala só para o usuário, sem administrador.
; Antes de compilar, publique o app em ..\publicado, como em .github\workflows\windows.yml.
; Para instalar sem telas: /VERYSILENT /LANG=pt|en /INICIAR=1|0
; Para desinstalar sem telas: unins000.exe /VERYSILENT, com /APAGARCONTAS=1 para apagar também as contas e o cswap.

#define Exe "..\publicado\ClaudeSwitch.exe"
#define AppVersion RemoveFileExt(GetVersionNumbersString(Exe))
#define Url "https://github.com/felipeazl/claude-switch"
; Para trocar a versão do uv, troque também o hash (o .sha256 publicado junto do .zip) e o tamanho.
#define UvVersion "0.14.0"
#define UvHash "4599e5fcab7f4eb1c1524c2ead0a95f825971b5d32015cdc22477193b4b7e27f"
#define UvSize "33709456"

[Setup]
AppId=ClaudeSwitch
AppName=Claude Switch
AppVersion={#AppVersion}
AppPublisher=felipeazl
AppPublisherURL={#Url}
AppSupportURL={#Url}/issues
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\ClaudeSwitch
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
ShowLanguageDialog=yes
; Quem fecha o app é o PrepareToInstall: ele vive na bandeja e não responde ao pedido do Windows.
CloseApplications=no
ArchiveExtraction=full
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dynamic
SetupIconFile=..\icone.ico
WizardSmallImageFile=icone.png
WizardSmallImageFileDynamicDark=icone.png
UninstallDisplayIcon={app}\ClaudeSwitch.exe
UninstallDisplayName=Claude Switch
OutputDir=..\publicado
OutputBaseFilename=ClaudeSwitch-Setup

[Languages]
; O inglês vem primeiro porque é o padrão para qualquer idioma que não seja português.
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Messages]
en.SelectLanguageLabel=Select the language for Claude Switch.
pt.SelectLanguageLabel=Escolha o idioma do Claude Switch.

[CustomMessages]
en.OptionsTitle=Options
pt.OptionsTitle=Opções
en.OptionsText=You can change this later in the app panel.
pt.OptionsText=Dá para mudar depois, no painel do app.
en.StartWithWindows=Start with Windows
pt.StartWithWindows=Iniciar com o Windows
en.OpenApp=Open Claude Switch
pt.OpenApp=Abrir o Claude Switch
en.CswapTitle=Preparing cswap
pt.CswapTitle=Preparando o cswap
en.CswapText=It stores the accounts, switches the login and reads the usage. This can take a few minutes.
pt.CswapText=Ele guarda as contas, troca o login e lê o uso. Pode levar alguns minutos.
en.CswapFailed=Could not install cswap, which the app needs. Check your internet connection and try again.
pt.CswapFailed=Não foi possível instalar o cswap, que o app precisa para funcionar. Confira a internet e tente de novo.
en.CswapPending=cswap is still missing. Run this installer again to finish.
pt.CswapPending=Ainda falta o cswap. Rode este instalador de novo para concluir.
en.TrayHint=The app stays in the tray, near the clock. If you don't see it, look under the ^ arrow.
pt.TrayHint=O app fica na bandeja, perto do relógio. Se não aparecer, procure na setinha ^.
en.ClaudeMissing=Claude Code was not found. Install it and sign in: https://code.claude.com
pt.ClaudeMissing=O Claude Code não foi encontrado. Instale-o e faça login: https://code.claude.com
en.PurgeQuestion=Also delete the accounts saved on this computer and cswap?%n%nYour current Claude Code login is not affected. If you plan to use the app again, choose No.
pt.PurgeQuestion=Apagar também as contas salvas neste computador e o cswap?%n%nO login atual do Claude Code não muda. Se pretende usar o app de novo, escolha Não.
en.PurgeFailed=The saved accounts were not deleted. Close the Claude windows and run in PowerShell: cswap purge
pt.PurgeFailed=As contas salvas não foram apagadas. Feche as janelas do Claude e rode no PowerShell: cswap purge

[InstallDelete]
; Sobra das instalações feitas pelo script antigo.
Type: files; Name: "{app}\ClaudeSwitch.pdb"

[Files]
Source: "{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
; O uv instala o cswap. Fica na mesma pasta do instalador oficial dele e não sai junto com o app.
Source: "https://github.com/astral-sh/uv/releases/download/{#UvVersion}/uv-x86_64-pc-windows-msvc.zip"; \
  DestName: "uv.zip"; DestDir: "{%USERPROFILE}\.local\bin"; Hash: "{#UvHash}"; ExternalSize: {#UvSize}; \
  Flags: external download extractarchive ignoreversion uninsneveruninstall; Check: UvMissing

[Icons]
Name: "{userprograms}\Claude Switch"; Filename: "{app}\ClaudeSwitch.exe"

[Run]
Filename: "{app}\ClaudeSwitch.exe"; Parameters: "--abrir"; Description: "{cm:OpenApp}"; \
  Flags: postinstall nowait skipifsilent; Check: CswapReady

[Code]
const
  AppKey = 'Software\ClaudeSwitch';
  OldKey = 'Software\TrocaConta';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeSwitch_is1';

var
  OptionsPage: TInputOptionWizardPage;
  ProgressPage: TOutputMarqueeProgressWizardPage;
  SuggestedLanguage: String;
  CswapInstalled: Boolean;

{ --- uv e cswap --- }

function LocalBin: String;
begin
  Result := GetEnv('USERPROFILE') + '\.local\bin';
end;

{ O PATH desta janela pode ser anterior à instalação do programa: as pastas conhecidas entram na busca. }
function FindProgram(const Name: String): String;
begin
  Result := FileSearch(Name, LocalBin + ';' + ExpandConstant('{localappdata}\Microsoft\WinGet\Links') + ';' + GetEnv('PATH'));
end;

function UvMissing: Boolean;
begin
  Result := FindProgram('uv.exe') = '';
end;

function CswapReady: Boolean;
begin
  Result := CswapInstalled;
end;

procedure ShowOutput(const S: String; const Error, FirstLine: Boolean);
begin
  Log(S);
  ProgressPage.SetText(CustomMessage('CswapText'), S);
  ProgressPage.Animate;
end;

function RunUv(const Params: String): Boolean;
var
  Code: Integer;
begin
  Result := ExecAndLogOutput(FindProgram('uv.exe'), Params, '', SW_SHOWNORMAL, ewWaitUntilTerminated, Code, @ShowOutput)
    and (Code = 0);
end;

procedure InstallCswap;
begin
  ProgressPage.SetText(CustomMessage('CswapText'), '');
  ProgressPage.Show;
  try
    repeat
      CswapInstalled := RunUv('tool install --upgrade claude-swap') and RunUv('tool update-shell');
    until CswapInstalled
      or (SuppressibleMsgBox(CustomMessage('CswapFailed'), mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY);
  finally
    ProgressPage.Hide;
  end;
end;

{ --- Opções do app --- }

function WindowsLanguage: String;
begin
  { $16 é o português, de qualquer país. }
  if (GetUILanguage and $3FF) = $16 then Result := 'pt' else Result := 'en';
end;

{ Só vira escolha fixa o idioma que a pessoa mudou na tela; aceitar o sugerido mantém o que já valia. }
procedure SaveLanguage;
var
  Saved, Current: String;
begin
  if not RegQueryStringValue(HKCU, AppKey, 'Language', Saved) then Saved := '';
  Current := Saved;
  if (Current <> 'pt') and (Current <> 'en') then Current := WindowsLanguage;
  if (ActiveLanguage <> Current) and (ActiveLanguage <> SuggestedLanguage) then
    RegWriteStringValue(HKCU, AppKey, 'Language', ActiveLanguage)
  else if Saved = '' then
    RegWriteStringValue(HKCU, AppKey, 'Language', 'auto');
end;

procedure SaveStartup;
begin
  if OptionsPage.Values[0] then
    RegWriteStringValue(HKCU, RunKey, 'ClaudeSwitch', '"' + ExpandConstant('{app}\ClaudeSwitch.exe') + '"')
  else
    RegDeleteValue(HKCU, RunKey, 'ClaudeSwitch');
end;

{ O app se chamava Troca Conta; leva apelidos e opções para o nome novo e remove a versão antiga. }
procedure MigrateOldApp;
var
  Code: Integer;
begin
  if RegKeyExists(HKCU, OldKey) then
  begin
    if not RegKeyExists(HKCU, AppKey) then
      Exec(ExpandConstant('{sys}\reg.exe'), 'copy "HKCU\' + OldKey + '" "HKCU\' + AppKey + '" /s /f', '',
        SW_HIDE, ewWaitUntilTerminated, Code);
    { Só apaga os dados antigos com os novos no lugar. }
    if RegKeyExists(HKCU, AppKey) then RegDeleteKeyIncludingSubkeys(HKCU, OldKey);
  end;
  RegDeleteValue(HKCU, RunKey, 'TrocaConta');
  DeleteFile(ExpandConstant('{userprograms}\Troca Conta.lnk'));
  DelTree(ExpandConstant('{localappdata}\Programs\TrocaConta'), True, True, True);
end;

{ O Windows não deixa substituir o .exe aberto. }
procedure CloseApp;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im ClaudeSwitch.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im TrocaConta.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

{ --- Instalação --- }

function InitializeSetup: Boolean;
begin
  { O idioma que a tela já trouxe marcado: o da instalação anterior ou o do Windows. }
  if not RegQueryStringValue(HKCU, UninstallKey, 'Inno Setup: Language', SuggestedLanguage) then
    SuggestedLanguage := WindowsLanguage;
  Result := True;
end;

procedure InitializeWizard;
var
  Startup: Boolean;
begin
  OptionsPage := CreateInputOptionPage(wpWelcome, CustomMessage('OptionsTitle'), 'Claude Switch {#AppVersion}',
    CustomMessage('OptionsText'), False, False);
  OptionsPage.Add(CustomMessage('StartWithWindows'));
  { Ligado na primeira vez; ao atualizar, como já estava. }
  if RegKeyExists(HKCU, AppKey) then Startup := RegValueExists(HKCU, RunKey, 'ClaudeSwitch')
  else if RegKeyExists(HKCU, OldKey) then Startup := RegValueExists(HKCU, RunKey, 'TrocaConta')
  else Startup := True;
  case ExpandConstant('{param:INICIAR}') of
    '1': Startup := True;
    '0': Startup := False;
  end;
  OptionsPage.Values[0] := Startup;
  ProgressPage := CreateOutputMarqueeProgressPage(CustomMessage('CswapTitle'), 'Claude Switch {#AppVersion}');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseApp;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then Exit;
  { A migração vem antes: ela só copia os dados antigos se a chave nova ainda não existir. }
  MigrateOldApp;
  SaveLanguage;
  SaveStartup;
  InstallCswap;
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Text: String;
begin
  { É a última tela antes de instalar. }
  if CurPageID = OptionsPage.ID then WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
  if CurPageID <> wpFinished then Exit;
  if CswapInstalled then Text := CustomMessage('TrayHint') else Text := CustomMessage('CswapPending');
  if FindProgram('claude.exe') + FindProgram('claude.cmd') = '' then
    Text := Text + #13#10#13#10 + CustomMessage('ClaudeMissing');
  WizardForm.FinishedLabel.Caption := Text;
end;

{ Para quem instala sem telas saber que faltou o cswap. }
function GetCustomSetupExitCode: Integer;
begin
  if CswapInstalled then Result := 0 else Result := 10;
end;

{ --- Desinstalação --- }

procedure PurgeAccounts;
var
  Code: Integer;
  Cswap: String;
begin
  Cswap := FindProgram('cswap.exe');
  if Cswap = '' then Exit;
  { O cswap só apaga depois de um "y"; se houver uma janela do Claude aberta, ele se recusa. }
  if Exec(ExpandConstant('{cmd}'), '/d /c "echo y| "' + Cswap + '" purge"', '', SW_HIDE, ewWaitUntilTerminated, Code)
    and (Code = 0) then
    Exec(FindProgram('uv.exe'), 'tool uninstall claude-swap', '', SW_HIDE, ewWaitUntilTerminated, Code)
  else
    SuppressibleMsgBox(CustomMessage('PurgeFailed'), mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseApp;
    if (ExpandConstant('{param:APAGARCONTAS}') = '1')
      or (SuppressibleMsgBox(CustomMessage('PurgeQuestion'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
      PurgeAccounts;
    RegDeleteValue(HKCU, RunKey, 'ClaudeSwitch');
    RegDeleteKeyIncludingSubkeys(HKCU, AppKey);
  end;
end;
