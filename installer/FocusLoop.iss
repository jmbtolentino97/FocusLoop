; The Windows installer (Inno Setup 6). Run build.ps1 in this folder to make it.

#define AppName "Focus Loop"
#define AppExe "FocusLoop.exe"
#define PublishDir "obj\publish\FocusLoop\release_win-x64"
; The version of the published app, which comes from <Version> in FocusLoop.csproj. "1.2.3.0" becomes "1.2.3".
#define AppVersion RemoveFileExt(GetVersionNumbersString(AddBackslash(SourcePath) + PublishDir + "\" + AppExe))

[Setup]
; Never change AppId. It's how an update finds the installed version and replaces it.
AppId={{5E0C3E61-3917-4ECC-9B6F-AA4617F6CE96}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}

; Always installs to Program Files, for everyone who uses the computer. That needs an administrator.
PrivilegesRequired=admin
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
AlwaysShowDirOnReadyPage=yes
DisableProgramGroupPage=yes

; The published app is 64-bit, and its target framework needs Windows 10 version 2004.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041

OutputDir=..\dist
OutputBaseFilename=FocusLoop-Setup-{#AppVersion}
SolidCompression=yes
SetupIconFile=..\src\FocusLoop\Assets\Logo\focusloop.ico
WizardSmallImageFile=..\src\FocusLoop\Assets\Logo\logo-512.png
WizardStyle=modern dynamic

[Tasks]
Name: desktopicon; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
; The fonts are built into the app. Their licence requires its text to come along.
Source: "..\src\FocusLoop\Assets\FontLicenses\*"; DestDir: "{app}\FontLicenses"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent; BeforeInstall: WaitForVirusScan
; "Update now" in the app runs this installer silently and expects the app back afterwards. "Update on close" doesn't.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser skipifnotsilent; Check: ShouldReopen; BeforeInstall: WaitForVirusScan

[Code]
// Setup closes a running app by itself before updating it, but Uninstall doesn't. Windows can't delete the files of a
// running program, so without this check it would be left half removed.
function IsAppRunning: Boolean;
var
  ExePath: String;
begin
  Result := False;
  ExePath := ExpandConstant('{app}\{#AppExe}');
  if not FileExists(ExePath) then
    Exit;
  try
    // Windows refuses write access to a program's file while it runs.
    TFileStream.Create(ExePath, fmOpenReadWrite).Free;
  except
    Result := True;
  end;
end;

// The app asks for this with /REOPEN=1 (see UpdateInstaller.cs).
function ShouldReopen: Boolean;
begin
  Result := ExpandConstant('{param:REOPEN|0}') = '1';
end;

function CanRead(const Path: String): Boolean;
begin
  Result := True;
  try
    TFileStream.Create(Path, fmOpenRead or fmShareDenyWrite).Free;
  except
    Result := False;
  end;
end;

function CanReadAll(const Pattern: String): Boolean;
var
  Found: TFindRec;
begin
  Result := True;
  if FindFirst(ExpandConstant('{app}\') + Pattern, Found) then
  try
    repeat
      if not CanRead(ExpandConstant('{app}\') + Found.Name) then
        Result := False;
    until not FindNext(Found);
  finally
    FindClose(Found);
  end;
end;

// Windows Defender locks each new file for a moment to scan it. An app started during that time can't load some of its own
// files, and crashes. So go over them until all can be opened in one go, which also gets the remaining scans done.
procedure WaitForVirusScan;
var
  Attempt: Integer;
begin
  for Attempt := 1 to 100 do
  begin
    if CanReadAll('*.dll') and CanReadAll('FocusLoop*') then
      Exit;
    Sleep(200);
  end;
end;

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and IsAppRunning do
    Result := SuppressibleMsgBox('{#AppName} is still running. Close it, then click Retry.',
      mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
end;
