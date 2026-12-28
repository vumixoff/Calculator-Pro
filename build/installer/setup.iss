; Installs the signed MSIX bundle: trusts the signing certificate, then registers the package for the current user.
#define AppName "Calculator Pro"
#define AppVersion "1.7"

[Setup]
AppId={{7C1F4B0E-52B7-4E0B-9A3E-2D9B7C6E1A44}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=vumixoff
DefaultDirName={autopf}\CalculatorPro
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
LicenseFile=..\..\LICENSE
OutputDir=..\..\dist
OutputBaseFilename=CalculatorPro-1.7-x64-Setup
SetupIconFile=app.ico
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\app.ico

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[InstallDelete]
; Packages left by an earlier version must not sit next to the new ones.
Type: files; Name: "{app}\*.msixbundle"
Type: filesandordirs; Name: "{app}\Dependencies"

[Files]
Source: "..\..\dist\payload\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

Source: "app.ico"; DestDir: "{app}"; Flags: ignoreversion

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\uninstall.ps1"""; Flags: runhidden; RunOnceId: "RemoveCalculatorPro"

[Code]
function RunScript(Name: String; AsUser: Boolean): Boolean;
var
  Code: Integer;
  Params: String;
begin
  Params := '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{app}\') + Name + '"';
  if AsUser then
    Result := ExecAsOriginalUser('powershell.exe', Params, '', SW_HIDE, ewWaitUntilTerminated, Code)
  else
    Result := Exec('powershell.exe', Params, '', SW_HIDE, ewWaitUntilTerminated, Code);
  Result := Result and (Code = 0);
end;

function ReadLog(Name: String): String;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  // LoadStringsFromFile understands the UTF-8 BOM, so localized Windows messages stay readable.
  if LoadStringsFromFile(ExpandConstant('{%PUBLIC}\CalculatorPro-') + Name + '.log', Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      if Length(Result) < 1500 then
        Result := Result + #13#10 + Lines[I];
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if not RunScript('trust.ps1', False) then
      SuppressibleMsgBox('Calculator Pro не установлен: не удалось добавить сертификат.' + ReadLog('trust'),
        mbCriticalError, MB_OK, IDOK)
    else if not RunScript('install.ps1', True) then
      SuppressibleMsgBox('Calculator Pro не установлен: Windows отклонила пакет.' + ReadLog('install'),
        mbCriticalError, MB_OK, IDOK);
  end;
end;
