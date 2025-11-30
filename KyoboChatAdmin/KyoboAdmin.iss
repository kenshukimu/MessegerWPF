; ============================================================
; ZTO 메신저 서버 설치 스크립트 (KyoboChatAdmin + SignalR Server)
; 절대경로 안정화 버전
; ============================================================

[Setup]
AppName=ZTO 메신저 서버
AppVersion=1.4
AppPublisher=ZTO Systems.
DefaultDirName={pf}\ZTO\Messenger\Server
DefaultGroupName=ZTO 메신저 서버
OutputDir=Output
OutputBaseFilename=ZTO_Messenger_Server_Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\ztos.ico
SetupIconFile=D:\KyoboAdminDist\ztos.ico
PrivilegesRequired=admin
DisableProgramGroupPage=yes
ArchitecturesInstallIn64BitMode=x64
RestartIfNeededByRun=yes
UsePreviousAppDir=no

[Files]
; ✅ 루트 실행파일 및 DLL
;Source: "D:\KyoboAdminDist\*.exe"; DestDir: "{app}"; Flags: ignoreversion
;Source: "D:\KyoboAdminDist\*.dll"; DestDir: "{app}"; Flags: ignoreversion
;Source: "D:\KyoboAdminDist\*.config"; DestDir: "{app}"; Flags: ignoreversion
;Source: "D:\KyoboAdminDist\ztos.ico"; DestDir: "{app}"; Flags: ignoreversion

; ✅ KyoboAdminDist 폴더 전체 복사 (모든 파일 + 폴더 구조 포함)
Source: "D:\KyoboAdminDist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
; ✅ 정적 리소스 (있을 경우)
;Source: "D:\KyoboAdminDist\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs
;Source: "D:\KyoboAdminDist\wwwroot\*"; DestDir: "{app}\wwwroot"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{group}\ZTO 메신저 서버"; Filename: "{app}\KyoboChatAdmin.exe"; \
      WorkingDir: "{app}"; IconFilename: "{app}\ztos.ico"
Name: "{commondesktop}\ZTO 메신저 서버"; Filename: "{app}\KyoboChatAdmin.exe"; \
      WorkingDir: "{app}"; IconFilename: "{app}\ztos.ico"

[Run]
Filename: "{app}\KyoboChatAdmin.exe"; \
    Description: "ZTO 메신저 서버 실행"; \
    Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
