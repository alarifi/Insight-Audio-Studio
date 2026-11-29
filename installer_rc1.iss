[Setup]
AppId={{7D0D1D52-8B41-4A43-9A51-INSIGHTAUDIOSTUDIO}}
AppName=Insight Audio Studio
AppVersion=1.0.1-rc1
AppPublisher=Insight Tools
AppPublisherURL=https://software.insight-ye.com
AppSupportURL=https://software.insight-ye.com/support
AppUpdatesURL=https://software.insight-ye.com

DefaultDirName={autopf}\Insight Tools\Insight Audio Studio
DefaultGroupName=Insight Audio Studio
DisableProgramGroupPage=yes

OutputBaseFilename=InsightAudioStudio_Setup_v1.0.1_rc1
OutputDir=Publish

Compression=lzma2/ultra64
SolidCompression=yes

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
WizardStyle=modern

SetupLogging=yes
Uninstallable=yes
CreateUninstallRegKey=yes

; ------------------------------------------------------------
; Custom installer assets
; ------------------------------------------------------------
WizardImageFile=embedded\WizardImage0.bmp
WizardSmallImageFile=embedded\WizardSmallImage0.bmp
LicenseFile=embedded\License.rtf

; أداة أيقونة المثبت الرسمية
SetupIconFile=docs\assets\app.ico

; ------------------------------------------------------------
; Version information
; ------------------------------------------------------------
VersionInfoVersion=1.0.1.0
VersionInfoCompany=Insight Tools
VersionInfoDescription=Insight Audio Studio Setup Candidate RC1
VersionInfoProductName=Insight Audio Studio
VersionInfoProductVersion=1.0.1.0
VersionInfoCopyright=Copyright © Insight Tools

; ------------------------------------------------------------
; Installer behavior
; ------------------------------------------------------------
CloseApplications=yes
RestartApplications=no
RestartIfNeededByRun=no

AllowNoIcons=yes
UsePreviousAppDir=yes
UsePreviousGroup=yes
UsePreviousTasks=yes

; ------------------------------------------------------------
; Languages
; ------------------------------------------------------------

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

; ------------------------------------------------------------
; Optional tasks
; ------------------------------------------------------------

[Tasks]
Name: "desktopicon"; \
    Description: "{cm:CreateDesktopIcon}"; \
    GroupDescription: "{cm:AdditionalIcons}"; \
    Flags: unchecked

; ------------------------------------------------------------
; Application files
; ------------------------------------------------------------

[Files]

; Main application
Source: "src\AudioStudio.Presentation\bin\Release\net8.0-windows\*"; \
    DestDir: "{app}"; \
    Flags: ignoreversion recursesubdirs createallsubdirs

; Tools
Source: "tools\*"; \
    DestDir: "{app}\tools"; \
    Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist

; Dependencies
Source: "Dependencies\*"; \
    DestDir: "{app}\Dependencies"; \
    Flags: ignoreversion recursesubdirs createallsubdirs skipifsourcedoesntexist

; ------------------------------------------------------------
; Start Menu / Desktop shortcuts
; ------------------------------------------------------------

[Icons]

Name: "{group}\Insight Audio Studio"; \
    Filename: "{app}\AudioStudio.Presentation.exe"; \
    WorkingDir: "{app}"

Name: "{group}\{cm:UninstallProgram,Insight Audio Studio}"; \
    Filename: "{uninstallexe}"

Name: "{userdesktop}\Insight Audio Studio"; \
    Filename: "{app}\AudioStudio.Presentation.exe"; \
    WorkingDir: "{app}"; \
    Tasks: desktopicon

; ------------------------------------------------------------
; Launch application after setup
; ------------------------------------------------------------

[Run]

Filename: "{app}\AudioStudio.Presentation.exe"; \
    Description: "{cm:LaunchProgram,Insight Audio Studio}"; \
    WorkingDir: "{app}"; \
    Flags: nowait postinstall skipifsilent

; ------------------------------------------------------------
; Clean-up
; ------------------------------------------------------------

[UninstallDelete]

Type: filesandordirs; Name: "{app}\Temp"
Type: filesandordirs; Name: "{app}\Logs"
