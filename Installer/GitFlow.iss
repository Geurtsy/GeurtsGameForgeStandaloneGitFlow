; IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
; Compile only through Build-Installer.ps1; no service, updater, provider login or application auto-launch.
#ifndef AppVersion
  #error AppVersion must be supplied by the versioned build.
#endif
#ifndef PayloadRoot
  #error PayloadRoot must be supplied by the validated publish directory.
#endif
#ifndef GeneratedRoot
  #error GeneratedRoot must be supplied by Build-Installer.ps1.
#endif

[Setup]
AppId={{95CD8609-79BD-4C4C-980C-D4AA06258D17}
AppName=Geurts Game Forge GitFlow
AppVersion={#AppVersion}
AppPublisher=Geurts Game Forge
DefaultDirName={localappdata}\Programs\GeurtsGameForge\GitFlow
DefaultGroupName=Geurts Game Forge GitFlow
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.22000
DisableProgramGroupPage=yes
DisableDirPage=no
UsePreviousAppDir=yes
CloseApplications=no
RestartApplications=no
SetupMutex=GeurtsGameForge.GitFlow.Setup
UninstallDisplayIcon={app}\GeurtsGameForge.GitFlow.exe
UninstallDisplayName=Geurts Game Forge GitFlow
OutputBaseFilename=GeurtsGameForge-GitFlow-{#AppVersion}-Setup-win-x64
OutputDir=..\artifacts
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupLogging=yes
ChangesAssociations=no
ChangesEnvironment=no

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
#include GeneratedRoot + "\Payload.iss"

[Icons]
Name: "{autoprograms}\Geurts Game Forge GitFlow"; Filename: "{app}\GeurtsGameForge.GitFlow.exe"
Name: "{autodesktop}\Geurts Game Forge GitFlow"; Filename: "{app}\GeurtsGameForge.GitFlow.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\GeurtsGameForge\GitFlowCompanion"; ValueType: string; ValueName: "InstallDir"; ValueData: "{app}"; Flags: uninsdeletevalue uninsdeletekeyifempty
Root: HKCU; Subkey: "Software\GeurtsGameForge\GitFlowCompanion"; ValueType: string; ValueName: "Version"; ValueData: "{#AppVersion}"; Flags: uninsdeletevalue

[Code]
const
  ProductIdentity = 'geurts_gitflow_installation_v1';
  ApplicationIdentity = '95CD8609-79BD-4C4C-980C-D4AA06258D17';
  GenericRead = $80000000;
  GenericWrite = $40000000;
  OpenAlways = 4;
  NormalAttributes = $80;
  ReparseAttribute = $400;

var
  InstallationLease: THandle;
  LeaseHeld: Boolean;

function NativeCreateFile(FileName: String; Access, Share: LongWord; Security: NativeInt; Disposition, Attributes: LongWord; TemplateFile: THandle): THandle;
  external 'CreateFileW@kernel32.dll stdcall';
function NativeCloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';
function NativeAttributes(FileName: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function NativeDriveType(Root: String): LongWord;
  external 'GetDriveTypeW@kernel32.dll stdcall';

function CoordinationRoot: String;
begin
  Result := ExpandConstant('{localappdata}\GeurtsGameForge\GitFlowOperations');
end;

function TryExclusiveFile(Path: String; var Handle: THandle): Boolean;
begin
  Handle := NativeCreateFile(Path, GenericRead or GenericWrite, 0, 0, OpenAlways, NormalAttributes, 0);
  Result := Handle <> THandle(-1);
end;

function AcquireInstallationLease: Boolean;
var
  Handle: THandle;
  Index: Integer;
  Names: TArrayOfString;
  Path: String;
begin
  Result := False;
  if not ForceDirectories(CoordinationRoot) then Exit;
  if not TryExclusiveFile(AddBackslash(CoordinationRoot) + 'installation.lock', InstallationLease) then Exit;
  LeaseHeld := True;
  if FileExists(AddBackslash(CoordinationRoot) + 'queue_barrier.json') or FileExists(AddBackslash(CoordinationRoot) + 'manual_process.json') then Exit;
  Names := ['runner.lock', 'mutation.lock'];
  for Index := 0 to GetArrayLength(Names) - 1 do begin
    Path := AddBackslash(CoordinationRoot) + Names[Index];
    if FileExists(Path) then begin
      if not TryExclusiveFile(Path, Handle) then Exit;
      NativeCloseHandle(Handle);
    end;
  end;
  Result := True;
end;

function SafeInstallationDirectory(Path: String): String;
var
  Current, Parent: String;
  Attributes: LongWord;
begin
  Result := '';
  Path := RemoveBackslashUnlessRoot(ExpandFileName(Path));
  if (Length(Path) > 150) or (Length(Path) < 5) or (Copy(Path, 1, 2) = '\\') then begin Result := 'Choose a short dedicated local application folder.'; Exit; end;
  if NativeDriveType(AddBackslash(ExtractFileDrive(Path))) <> 3 then begin Result := 'Choose a fixed local drive; mapped, removable and off-host installation is unsupported.'; Exit; end;
  Current := Path;
  while Length(Current) > 3 do begin
    Attributes := NativeAttributes(Current);
    if (Attributes <> $FFFFFFFF) and ((Attributes and ReparseAttribute) <> 0) then begin Result := 'Installation cannot traverse links/junctions.'; Exit; end;
    if DirExists(AddBackslash(Current) + '.git') or FileExists(AddBackslash(Current) + '.git') or FileExists(AddBackslash(Current) + 'queue.sqlite3') then begin Result := 'Do not install inside a repository, worktree or queue data directory.'; Exit; end;
    if SameText(Current, ExpandConstant('{localappdata}\GeurtsGameForge\GitFlow')) or SameText(Current, CoordinationRoot) then begin Result := 'Binary installation must remain separate from application data/recovery.'; Exit; end;
    Parent := ExtractFileDir(Current); if Parent = Current then Break; Current := Parent;
  end;
end;

function VersionComponent(Value: String; Index: Integer): Integer;
var
  Part, Separator: Integer;
begin
  for Part := 0 to Index - 1 do begin
    Separator := Pos('.', Value);
    if Separator = 0 then begin Result := 0; Exit; end;
    Delete(Value, 1, Separator);
  end;
  Separator := Pos('.', Value);
  if Separator > 0 then Value := Copy(Value, 1, Separator - 1);
  Result := StrToIntDef(Value, -1);
end;

function VersionIsNewer(Existing, Incoming: String): Boolean;
var
  Index, BeforeValue, AfterValue: Integer;
begin
  Result := False;
  for Index := 0 to 3 do begin
    BeforeValue := VersionComponent(Existing, Index); AfterValue := VersionComponent(Incoming, Index);
    if (BeforeValue < 0) or (AfterValue < 0) then begin Result := True; Exit; end;
    if BeforeValue > AfterValue then begin Result := True; Exit; end;
    if BeforeValue < AfterValue then Exit;
  end;
end;

function ValidOwnedManifest(Path: String; var Lines: TArrayOfString): Boolean;
begin
  Result := LoadStringsFromFile(Path, Lines);
  if Result then Result := GetArrayLength(Lines) >= 3;
  if Result then Result := (Lines[0] = ProductIdentity) and (Lines[1] = ApplicationIdentity);
end;

function IsOwnedFile(Lines: TArrayOfString; Name: String): Boolean;
var Index: Integer;
begin
  Result := False;
  for Index := 3 to GetArrayLength(Lines) - 1 do if SameText(Lines[Index], 'file|' + Name) then begin Result := True; Exit; end;
end;

function DirectoryHasContent(Path: String): Boolean;
var Entry: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(Path) + '*', Entry) then begin
    try
      repeat
        if (Entry.Name <> '.') and (Entry.Name <> '..') then begin Result := True; Exit; end;
      until not FindNext(Entry);
    finally FindClose(Entry); end;
  end;
end;

function InitializeSetup: Boolean;
begin
  Result := AcquireInstallationLease;
  if not Result then SuppressibleMsgBox('Application busy or recovery required. Close GitFlow and reconcile retained desktop operations if required. Closing GitFlow does not stop the independent repository publisher. Setup never kills Git, Codex or Unity.', mbError, MB_OK, IDOK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Existing, Incoming: TArrayOfString;
  Root, Name, Version: String;
  Index, ExitCode: Integer;
begin
  Root := ExpandConstant('{app}'); Result := SafeInstallationDirectory(Root); if Result <> '' then Exit;
  ExtractTemporaryFile('installation.manifest');
  if not ValidOwnedManifest(ExpandConstant('{tmp}\installation.manifest'), Incoming) then begin Result := 'Installer payload ownership manifest invalid.'; Exit; end;
  if DirectoryHasContent(Root) then begin
    if not ValidOwnedManifest(AddBackslash(Root) + 'installation.manifest', Existing) then begin Result := 'Existing nonempty directory is not an owned GitFlow installation. Choose a new dedicated directory; files were preserved.'; Exit; end;
    if VersionIsNewer(Existing[2], '{#AppVersion}') then begin Result := 'Unsafe downgrade refused. Preserve binaries/data and use a compatible newer installer.'; Exit; end;
    if GetVersionNumbersString(AddBackslash(Root) + 'GeurtsGameForge.GitFlow.exe', Version) and VersionIsNewer(Version, '{#AppVersion}') then begin Result := 'Installed executable is newer; downgrade refused.'; Exit; end;
    for Index := 3 to GetArrayLength(Incoming) - 1 do begin
      Name := Copy(Incoming[Index], 6, MaxInt);
      if (Copy(Incoming[Index], 1, 5) <> 'file|') or (Pos('..', Name) > 0) or (Pos(':', Name) > 0) or (Copy(Name, 1, 1) = '\') then begin Result := 'Invalid payload path.'; Exit; end;
      if FileExists(AddBackslash(Root) + Name) and not IsOwnedFile(Existing, Name) then begin Result := 'Adjacent unowned file collides with payload: ' + Name; Exit; end;
    end;
    if not FileExists(AddBackslash(Root) + 'installation.pending') then begin
      if not Exec(AddBackslash(Root) + 'GeurtsGameForge.GitFlow.exe', '--installation-check', Root, SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then begin Result := 'Existing application did not confirm quiescence. Reconcile/repair explicitly; no files replaced.'; Exit; end;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then begin
    if not ForceDirectories(ExpandConstant('{app}')) or not SaveStringToFile(ExpandConstant('{app}\installation.pending'), ApplicationIdentity + #13#10 + '{#AppVersion}', False) then RaiseException('Cannot persist installation intent; no payload replacement authorized.');
  end;
  if CurStep = ssDone then DeleteFile(ExpandConstant('{app}\installation.pending'));
end;

function InitializeUninstall: Boolean;
var Lines: TArrayOfString;
begin
  Result := AcquireInstallationLease;
  if Result then Result := SafeInstallationDirectory(ExpandConstant('{app}')) = '';
  if Result then Result := ValidOwnedManifest(ExpandConstant('{app}\installation.manifest'), Lines);
  if not Result then SuppressibleMsgBox('Uninstall blocked: application busy, retained recovery or unknown installation ownership. Close/reconcile GitFlow first. Projects, queues, caches and credentials are preserved.', mbError, MB_OK, IDOK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    if not SaveStringToFile(ExpandConstant('{app}\installation.pending'), ApplicationIdentity + #13#10 + 'uninstall', False) then RaiseException('Cannot persist uninstall intent.');
  if CurUninstallStep = usDone then DeleteFile(ExpandConstant('{app}\installation.pending'));
end;

procedure DeinitializeSetup;
begin
  if LeaseHeld then NativeCloseHandle(InstallationLease);
end;

procedure DeinitializeUninstall;
begin
  if LeaseHeld then NativeCloseHandle(InstallationLease);
end;
