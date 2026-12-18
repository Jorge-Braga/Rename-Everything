#ifndef AppVersion
  #define AppVersion "4.0.0"
#endif

#define AppName "Rename Everything"
#define AppPublisher "Jorge Braga"
#define AppURL "https://github.com/Jorge-Braga/Rename-Everything"
#define AppExeName "RenameEverything.exe"

[Setup]
AppId={{8D6B2A1E-9C4F-4E7A-B3E1-7F2C9A4D6E10}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
AppUpdatesURL={#AppURL}/releases
DefaultDirName={autopf}\RenameEverything
DefaultGroupName={#AppName}
AllowNoIcons=yes
LicenseFile=..\LICENSE.md
OutputDir=..\release
OutputBaseFilename=RenameEverything-v{#AppVersion}-Setup
SetupIconFile=..\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[CustomMessages]
ptbr.ContextMenuTask=Adicionar "Abrir no Rename Everything" ao menu de contexto do Explorador
english.ContextMenuTask=Add "Open in Rename Everything" to Windows Explorer context menu
spanish.ContextMenuTask=Agregar "Abrir en Rename Everything" al menú contextual del Explorador
italian.ContextMenuTask=Aggiungi "Apri in Rename Everything" al menu contestuale di Esplora file
french.ContextMenuTask=Ajouter "Ouvrir dans Rename Everything" au menu contextuel de l'Explorateur

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "contextmenu"; Description: "{cm:ContextMenuTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\release\RenameEverything-Portable-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
; Menu de contexto para arquivos (HKCU ou HKLM conforme privilégio escolhido)
Root: HKA; Subkey: "Software\Classes\*\shell\RenameEverything"; ValueType: string; ValueData: "Abrir no {#AppName}"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\RenameEverything"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExeName}"",0"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\*\shell\RenameEverything\command"; ValueType: string; ValueData: """{app}\{#AppExeName}"" ""%1"""; Tasks: contextmenu

; Menu de contexto para pastas
Root: HKA; Subkey: "Software\Classes\Directory\shell\RenameEverything"; ValueType: string; ValueData: "Abrir no {#AppName}"; Flags: uninsdeletekey; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\RenameEverything"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\{#AppExeName}"",0"; Tasks: contextmenu
Root: HKA; Subkey: "Software\Classes\Directory\shell\RenameEverything\command"; ValueType: string; ValueData: """{app}\{#AppExeName}"" ""%1"""; Tasks: contextmenu

[Run]
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
