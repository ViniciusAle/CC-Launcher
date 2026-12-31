; Script Inno Setup 6 para o instalador oficial do Cobble Crashers (sem privilégio de administrador)
#define AppName "Cobble Crashers"
#define AppVersion "1.3.0"
#define AppPublisher "Cobble Crashers"
#define AppExeName "Cobble Crashers.exe"

[Setup]
AppId={{C0BB1E77-4F2A-4D88-9C3B-91A2F8E60001}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/ViniciusAle/CC-Launcher
DefaultDirName={localappdata}\Programs\CobbleCrashers
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=Instalar Cobble Crashers
SetupIconFile=build\icone.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2/normal
SolidCompression=no
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "dist\CobbleCrashers\*"; DestDir: "{app}"; Excludes: "freesm\freesmlauncher.cfg,freesm\accounts.json,freesm\instances\cobblecrashers\instance.cfg"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "dist\CobbleCrashers\freesm\freesmlauncher.cfg"; DestDir: "{app}\freesm"; Flags: onlyifdoesntexist
Source: "dist\CobbleCrashers\freesm\instances\cobblecrashers\instance.cfg"; DestDir: "{app}\freesm\instances\cobblecrashers"; Flags: onlyifdoesntexist

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Parameters: "--preparar-java"; StatusMsg: "Verificando e instalando o Java 21 automaticamente..."; Flags: runhidden waituntilterminated
Filename: "{app}\{#AppExeName}"; Description: "Abrir {#AppName}"; Flags: nowait postinstall skipifsilent
