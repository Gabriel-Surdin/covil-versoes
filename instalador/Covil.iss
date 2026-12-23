; Instalador do Covil (Inno Setup 6). Montado pelo GitHub Actions; não precisa rodar à mão.
; Instala por usuário em %LOCALAPPDATA%\Programs\Covil, sem pedir administrador
; (assim as atualizações automáticas também não pedem). Aparece em Configurações > Aplicativos e no Painel de Controle.
; Seus dados ficam em %LOCALAPPDATA%\Covil; ao desinstalar, ele pergunta se apaga ou guarda.
;
; Previa=1 era o modo de convivência com o Covil antigo (atalho "Covil (novo)", sem abrir com o Windows).
; O antigo foi apagado em 16/12/2026, então Previa=0.

#ifndef Versao
  #define Versao "0.0.0"
#endif
#ifndef VersaoBase
  #define VersaoBase "0.0.0"
#endif
#ifndef Origem
  #define Origem "..\publicar"
#endif
#define Previa 0
#if Previa
  #define NomeAtalho "Covil (novo)"
#else
  #define NomeAtalho "Covil"
#endif

[Setup]
AppId={{3C6A1E3A-F48C-47C4-A046-2859F91F9636}
AppName=Covil
AppVersion={#Versao}
AppVerName=Covil {#Versao}
AppPublisher=Gabriel Surdin
AppPublisherURL=https://github.com/Gabriel-Surdin/covil-versoes
AppUpdatesURL=https://github.com/Gabriel-Surdin/covil-versoes/releases
VersionInfoVersion={#VersaoBase}
VersionInfoProductName=Covil
DefaultDirName={localappdata}\Programs\Covil
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\saida
OutputBaseFilename=Covil-Instalador
SetupIconFile=..\interface\icone.ico
UninstallDisplayIcon={app}\covil-2.ico
UninstallDisplayName=Covil
#ifdef Rapido
Compression=lzma2/fast
#else
Compression=lzma2/max
#endif
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
; Avisa o Windows para reler os ícones no fim
ChangesAssociations=yes
RestartApplications=no

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "areadetrabalho"; Description: "Criar atalho na área de trabalho"; Flags: unchecked
#if Previa
Name: "iniciar"; Description: "Abrir o Covil junto com o Windows (fica no ícone perto do relógio)"; Flags: unchecked
#else
Name: "iniciar"; Description: "Abrir o Covil junto com o Windows (fica no ícone perto do relógio)"
#endif

[Files]
Source: "{#Origem}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; O Windows guarda o ícone pelo NOME do arquivo. Mudou o desenho? Mude o número aqui e nos atalhos.
Source: "covil-2.ico"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Atualização: tira arquivos da versão anterior que não existem mais
Type: filesandordirs; Name: "{app}\interface"
; Atalhos da fase de testes (antes de virar o Covil principal)
Type: files; Name: "{userprograms}\Covil (novo).lnk"
Type: files; Name: "{userdesktop}\Covil (novo).lnk"

[Icons]
Name: "{userprograms}\{#NomeAtalho}"; Filename: "{app}\Covil.exe"; IconFilename: "{app}\covil-2.ico"; AppUserModelID: "GabrielSurdin.Covil"
Name: "{userdesktop}\{#NomeAtalho}"; Filename: "{app}\Covil.exe"; IconFilename: "{app}\covil-2.ico"; AppUserModelID: "GabrielSurdin.Covil"; Tasks: areadetrabalho

[Registry]
; o Covil cria esta chave ao abrir (ponte com a Ilhota); sai junto com ele
Root: HKCU; Subkey: "Software\Surdin\Jogos"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AppUserModelId\GabrielSurdin.Covil"; Flags: dontcreatekey uninsdeletekey
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Covil.Novo"; ValueData: """{app}\Covil.exe"" --logon"; Flags: uninsdeletevalue; Tasks: iniciar; Check: not WizardSilent
; Atualização: não mexe na escolha; só garante que sai ao desinstalar
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Covil.Novo"; Flags: uninsdeletevalue

; Nome e ícone nos avisos do Windows (a Ilhota lê este cadastro)
Root: HKCU; Subkey: "Software\Classes\AppUserModelId\GabrielSurdin.Covil"; ValueType: string; ValueName: "DisplayName"; ValueData: "Covil"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\AppUserModelId\GabrielSurdin.Covil"; ValueType: string; ValueName: "IconUri"; ValueData: "{app}\interface\icone.png"

[Run]
; Instalação normal: caixinha "Abrir o Covil" no fim
Filename: "{app}\Covil.exe"; Description: "Abrir o Covil"; Flags: nowait postinstall skipifsilent
; Atualização silenciosa: abre de novo do jeito que estava (com /ABRIR=--logon volta só para o ícone)
Filename: "{app}\Covil.exe"; Parameters: "{param:ABRIR|}"; Flags: nowait; Check: WizardSilent

[UninstallRun]
; Antes de apagar qualquer coisa: fecha o Covil aberto
Filename: "{app}\Covil.exe"; Parameters: "--fechar"; Flags: waituntilterminated runhidden; RunOnceId: "FecharCovil"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
; Coisas descartáveis saem sempre
Type: filesandordirs; Name: "{localappdata}\Covil\navegador"
Type: filesandordirs; Name: "{localappdata}\Covil\atualizacao"
Type: filesandordirs; Name: "{localappdata}\Covil\anterior"
Type: files; Name: "{localappdata}\Covil\saude.txt"
Type: filesandordirs; Name: "{localappdata}\Covil\imagens"
Type: files; Name: "{localappdata}\Covil\catalogo.json"
Type: files; Name: "{localappdata}\Covil\detalhes.json"
Type: files; Name: "{localappdata}\Covil\loja.json"

[Code]
// Antes de instalar por cima: fecha o Covil aberto (só o desta instalação; nunca outro programa chamado Covil).
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Codigo: Integer;
  Exe: String;
begin
  Result := '';
  Exe := ExpandConstant('{app}\Covil.exe');
  if FileExists(Exe) then
    Exec(Exe, '--fechar', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
end;

// No fim da desinstalação: pergunta se apaga também os dados (padrão: guardar)
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Pasta: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    Pasta := ExpandConstant('{localappdata}\Covil');
    if DirExists(Pasta) and (not UninstallSilent) then
      if MsgBox('Apagar também os seus dados do Covil?' + #13#10#13#10 +
                'São as suas configurações, logins das lojas e saves guardados pelo Covil.' + #13#10 +
                'Escolha "Não" se pretende instalar de novo e continuar de onde parou.',
                mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(Pasta, True, True, True);
  end;
end;
