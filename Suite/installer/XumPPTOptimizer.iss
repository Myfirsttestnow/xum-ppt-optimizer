#ifndef AppVersion
  #define AppVersion "3.0.1"
#endif
#ifndef PayloadDir
  #error PayloadDir is required
#endif
#ifndef RepoRoot
  #error RepoRoot is required
#endif
#ifndef ReleaseDir
  #error ReleaseDir is required
#endif

[Setup]
AppId={{C4DDFAD5-772E-4607-B3B5-4F5E99EF07DF}
AppName=Xum PPT Optimizer
AppVersion={#AppVersion}
AppVerName=Xum PPT Optimizer {#AppVersion}
AppPublisher=XumWorks
AppPublisherURL=https://github.com/Myfirsttestnow/xum-ppt-optimizer
AppSupportURL=https://wa.me/5511987614884
AppUpdatesURL=https://github.com/Myfirsttestnow/xum-ppt-optimizer/releases/latest
DefaultDirName={localappdata}\Programs\XumWorks\Xum PPT Optimizer
DefaultGroupName=XumWorks
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
UninstallDisplayIcon={app}\XumPPTOptimizer.exe
OutputDir={#ReleaseDir}
OutputBaseFilename=Xum_PPT_Optimizer-{#AppVersion}-Setup
SetupIconFile={#RepoRoot}\Suite\assets\app.ico
VersionInfoCompany=XumWorks
VersionInfoProductName=Xum PPT Optimizer
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}
VersionInfoDescription=Instalador do Xum PPT Optimizer
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
SourceDir={#PayloadDir}

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"

[Files]
Source: "*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\XumWorks\Xum PPT Optimizer"; Filename: "{app}\XumPPTOptimizer.exe"; WorkingDir: "{app}"; AppUserModelID: "XumWorks.PPTOptimizer"
Name: "{autodesktop}\Xum PPT Optimizer"; Filename: "{app}\XumPPTOptimizer.exe"; WorkingDir: "{app}"; Tasks: desktopicon; AppUserModelID: "XumWorks.PPTOptimizer"

[Run]
Filename: "{app}\XumPPTOptimizer.exe"; WorkingDir: "{app}"; Description: "Abrir Xum PPT Optimizer"; Flags: nowait postinstall skipifsilent

[Code]
function InitializeSetup(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then
    MsgBox('Este aplicativo precisa do .NET Framework 4.8. Instale-o pela Microsoft e execute este instalador novamente.', mbInformation, MB_OK);
end;
