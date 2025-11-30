; ============================================================
; KyoboChatClient (ZTO 메신저) Inno Setup 배포 스크립트 - 절대경로 안정화 버전
; ------------------------------------------------------------
; ✅ System32 경로 오류 방지 (모든 경로 {app} 기준)
; ✅ WebView2 런타임 자동 감지 및 무소음 설치
; ✅ 설치 시 UI 완전 비활성 (/silent /no_ui)
; ✅ 실패해도 앱 설치 계속 진행
; ============================================================

[Setup]
AppName=ZTO 메신저
AppVersion=1.5.0
AppPublisher=ZTO Systems.
DefaultDirName={pf}\ZTO\Messenger\Client
DefaultGroupName=ZTO 메신저
OutputDir=Output
OutputBaseFilename=ZTO_Messenger_Client_Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\ztoc.ico
SetupIconFile=D:\KyoboChatClientDist\ztoc.ico
PrivilegesRequired=admin
DisableProgramGroupPage=yes
ArchitecturesInstallIn64BitMode=x64
RestartIfNeededByRun=yes
UsePreviousAppDir=no

; ============================================================
; 파일 복사 - 모든 경로를 절대 지정
; ============================================================
[Files]
; ✅ 메인 실행 파일
;Source: "D:\KyoboChatClientDist\KyoboChatClient.exe"; DestDir: "{app}"; Flags: ignoreversion

; ✅ 핵심 DLL 및 의존성 파일들
;Source: "D:\KyoboChatClientDist\*.dll"; DestDir: "{app}"; Flags: ignoreversion

; ✅ 리소스 폴더 (Assets 전체)
;Source: "D:\KyoboChatClientDist\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion recursesubdirs

; ✅ WebView2 설치 파일 (선택)
;Source: "D:\KyoboChatClientDist\MicrosoftEdgeWebView2Setup.exe"; DestDir: "{tmp}"; Flags: ignoreversion

; ✅ 아이콘 파일 (앱 자체용)
;Source: "D:\KyoboChatClientDist\ztoc.ico"; DestDir: "{app}"; Flags: ignoreversion

Source: "D:\KyoboChatClientDist\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

; ============================================================
; 바로가기 생성
; ============================================================
[Icons]
; 프로그램 그룹 바로가기
Name: "{group}\ZTO 메신저"; \
      Filename: "{app}\KyoboChatClient.exe"; \
      WorkingDir: "{app}"; \
      IconFilename: "{app}\ztoc.ico"

; 바탕화면 바로가기
Name: "{commondesktop}\ZTO 메신저"; \
      Filename: "{app}\KyoboChatClient.exe"; \
      WorkingDir: "{app}"; \
      IconFilename: "{app}\ztoc.ico"

; ============================================================
; 선택 작업 옵션 (자동 실행)
; ============================================================
[Tasks]
Name: "autostart"; Description: "Windows 시작 시 자동 실행"; GroupDescription: "추가 옵션:"; Flags: unchecked

; ============================================================
; 레지스트리 등록 (자동 시작 옵션)
; ============================================================
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; ValueName: "ZTO Messenger"; \
    ValueData: """{app}\KyoboChatClient.exe"""; Flags: uninsdeletevalue; Tasks: autostart

; ============================================================
; 설치 시 실행 단계
; ============================================================
[Run]
; ✅ WebView2 런타임 자동 설치 (무소음 / 실패 무시)
;Filename: "{tmp}\MicrosoftEdgeWebView2Setup.exe"; \
;    Parameters: "/install /silent /norestart /no_ui"; \
;    Check: NeedsWebView2; \
;    Flags: waituntilterminated runhidden shellexec 

; ✅ 설치 완료 후 메신저 자동 실행
Filename: "{app}\KyoboChatClient.exe"; \
    Description: "ZTO 메신저 실행"; \
    Flags: nowait postinstall skipifsilent

; ============================================================
; 언인스톨 시 제거
; ============================================================
[UninstallDelete]
Type: filesandordirs; Name: "{app}"

; ============================================================
; 코드 섹션: WebView2 설치 여부 감지
; ============================================================
[Code]
function NeedsWebView2(): Boolean;
begin
  if RegKeyExists(HKEY_LOCAL_MACHINE,
     'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F1E7E30B-64EE-47D5-AF17-26D6F1C0AA2E}') then
  begin
    Log('✅ WebView2 Runtime already installed → skip installer.');
    Result := False;
  end
  else
  begin
    Log('⚙️ WebView2 Runtime not found → will install silently.');
    Result := True;
  end;
end;
