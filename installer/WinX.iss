; ============================================================
;  WinX - סקריפט התקנה (Inno Setup 6)
;  יוצר קובץ התקנה EXE עצמאי ומעוצב.
; ============================================================

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\src\WinX\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

#define AppName "WinX"
#define AppPublisher "WinX"
#define AppExe "WinX.exe"
#define AppId "{{C9B3F0A2-7E54-4F1A-9C3D-WINX00000001}"

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL=https://github.com/MeivinBemiktzat/WinX
AppSupportURL=https://github.com/MeivinBemiktzat/WinX/issues
AppUpdatesURL=https://github.com/MeivinBemiktzat/WinX/releases
DefaultDirName={autopf}\WinX
DefaultGroupName=WinX
DisableProgramGroupPage=yes
DisableDirPage=no
AllowNoIcons=yes
LicenseFile=..\LICENSE
OutputDir={#OutputDir}
OutputBaseFilename=WinX-Setup-{#AppVersion}
SetupIconFile=..\src\WinX\Assets\WinX.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequiredOverridesAllowed=dialog
PrivilegesRequired=lowest

[Languages]
Name: "hebrew"; MessagesFile: "compiler:Languages\Hebrew.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce
Name: "startupicon"; Description: "הפעל את WinX עם הפעלת Windows"; GroupDescription: "אפשרויות נוספות:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\WinX"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,WinX}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\WinX"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; הפעלה עם Windows (אופציונלי) - נמחק בהסרה
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "WinX"; ValueData: """{app}\{#AppExe}"""; Tasks: startupicon; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,WinX}"; Flags: nowait postinstall skipifsilent

; הערה: הגדרות המשתמש נשמרות תחת %LOCALAPPDATA%\WinX ואינן נמחקות בהסרה,
; כך שהעדפות המשתמש נשמרות גם לאחר עדכון או התקנה מחדש.
[UninstallDelete]
Type: dirifempty; Name: "{app}"
