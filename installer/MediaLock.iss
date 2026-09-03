#ifndef AppVersion
  #error AppVersion must be supplied by the release script.
#endif
#ifndef BinaryVersion
  #error BinaryVersion must be supplied by the release script.
#endif
#ifndef PayloadPath
  #error PayloadPath must be supplied by the release script.
#endif
#ifndef BrowserPayloadPath
  #error BrowserPayloadPath must be supplied by the release script.
#endif
#ifndef OutputDirectory
  #error OutputDirectory must be supplied by the release script.
#endif
#ifndef OutputBaseName
  #error OutputBaseName must be supplied by the release script.
#endif

#define MediaLockAppId "f52fcb56-6161-4695-89e7-00ee59069827"

[Setup]
AppId={{{#MediaLockAppId}}
AppName=Media Lock
AppVersion={#AppVersion}
AppVerName=Media Lock {#AppVersion}
AppPublisher=Command1264
AppPublisherURL=https://github.com/Command1264/MediaLock
AppSupportURL=https://github.com/Command1264/MediaLock/issues
AppUpdatesURL=https://github.com/Command1264/MediaLock/releases
AppCopyright=Copyright (C) 2026 Command1264
DefaultDirName={localappdata}\Programs\MediaLock
DefaultGroupName=Media Lock
DisableProgramGroupPage=yes
LanguageDetectionMethod=none
UsePreviousLanguage=no
PrivilegesRequired=lowest
MinVersion=10.0.22000
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDirectory}
OutputBaseFilename={#OutputBaseName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dynamic
CloseApplications=yes
CloseApplicationsFilter=MediaLock.exe,MediaLock.BrowserHost.exe
RestartApplications=no
Uninstallable=yes
UninstallDisplayName=Media Lock
UninstallDisplayIcon={app}\MediaLock.exe
VersionInfoVersion={#BinaryVersion}
VersionInfoProductVersion={#BinaryVersion}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoCompany=Command1264
VersionInfoDescription=Media Lock installer
VersionInfoProductName=Media Lock

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "traditionalchinese"; MessagesFile: "languages\ChineseTraditional.isl"

[CustomMessages]
english.BrowserIntegrationStartFailed=Media Lock could not start Browser Integration registration. Retry the installer. (ML-BR-015)
traditionalchinese.BrowserIntegrationStartFailed=Media Lock 無法啟動瀏覽器整合註冊。請重試安裝程式。（ML-BR-015）
english.BrowserIntegrationConflict=An existing Native Messaging registration is owned by another copy. Remove that registration or copy, then retry. (ML-BR-013)
traditionalchinese.BrowserIntegrationConflict=現有的 Native Messaging 註冊屬於另一個副本。請先移除該註冊或副本，再重試。（ML-BR-013）
english.BrowserIntegrationDamaged=The installed Browser Integration payload is incomplete or damaged. Download a new installer and retry. (ML-BR-014)
traditionalchinese.BrowserIntegrationDamaged=已安裝的瀏覽器整合內容不完整或已損毀。請下載新的安裝程式後重試。（ML-BR-014）
english.BrowserIntegrationFailed=Media Lock could not register Browser Integration. Retry the installer. (ML-BR-015)
traditionalchinese.BrowserIntegrationFailed=Media Lock 無法註冊瀏覽器整合。請重試安裝程式。（ML-BR-015）
english.BrowserIntegrationCheckingCaption=Checking Browser Integration
traditionalchinese.BrowserIntegrationCheckingCaption=正在檢查瀏覽器整合
english.BrowserIntegrationCheckingDescription=Setup is checking whether Browser Integration can be installed safely.
traditionalchinese.BrowserIntegrationCheckingDescription=安裝程式正在確認是否能安全安裝瀏覽器整合。
english.BrowserIntegrationPreparingCheck=Preparing the Browser Integration check...
traditionalchinese.BrowserIntegrationPreparingCheck=正在準備瀏覽器整合檢查...
english.BrowserIntegrationCheckingRegistration=Checking the Native Messaging registration...
traditionalchinese.BrowserIntegrationCheckingRegistration=正在檢查 Native Messaging 註冊...
english.BrowserIntegrationUninstallFailed=Media Lock could not safely remove its Browser Integration registration. No additional program files were removed. Close Media Lock and retry uninstall. (ML-BR-015)
traditionalchinese.BrowserIntegrationUninstallFailed=Media Lock 無法安全移除其瀏覽器整合註冊。尚未繼續移除其他程式檔案。請關閉 Media Lock 後重試解除安裝。（ML-BR-015）
english.BrowserIntegrationUninstallForeignPreserved=The Native Messaging registration now belongs to another copy and was preserved. Media Lock will continue uninstalling. (ML-BR-013)
traditionalchinese.BrowserIntegrationUninstallForeignPreserved=Native Messaging 註冊目前屬於另一個副本，因此已予以保留。Media Lock 將繼續解除安裝。（ML-BR-013）
english.BrowserIntegrationUninstallDamagedPreserved=Media Lock could not prove ownership of the damaged Native Messaging registration, so it was preserved. Media Lock will continue uninstalling. (ML-BR-014)
traditionalchinese.BrowserIntegrationUninstallDamagedPreserved=Media Lock 無法確認受損 Native Messaging 註冊的所有權，因此已予以保留。Media Lock 將繼續解除安裝。（ML-BR-014）

[Files]
Source: "{#PayloadPath}"; DestDir: "{app}"; DestName: "MediaLock.exe"; \
    Flags: ignoreversion noencryption
Source: "{#BrowserPayloadPath}\*"; DestDir: "{app}\BrowserIntegration"; \
    Excludes: "browser-package.json"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#BrowserPayloadPath}\browser-package.json"; DestDir: "{app}\BrowserIntegration"; \
    Flags: ignoreversion; AfterInstall: InstallBrowserIntegration

[InstallDelete]
Type: files; Name: "{userprograms}\Media Lock.lnk"

[Icons]
Name: "{group}\Media Lock"; Filename: "{app}\MediaLock.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\MediaLock.exe"; Description: "{cm:LaunchProgram,Media Lock}"; \
    Flags: nowait postinstall skipifsilent

[Code]
var
  BrowserIntegrationProgressPage: TOutputProgressWizardPage;
  BrowserIntegrationUninstallCleanupCompleted: Boolean;

procedure InitializeWizard;
begin
  BrowserIntegrationProgressPage := CreateOutputProgressPage(
    ExpandConstant('{cm:BrowserIntegrationCheckingCaption}'),
    ExpandConstant('{cm:BrowserIntegrationCheckingDescription}'));
end;

procedure InstallBrowserIntegration;
var
  ExitCode: Integer;
begin
  if not Exec(
    ExpandConstant('{app}\MediaLock.exe'),
    '--install-browser-integration',
    ExpandConstant('{app}'),
    SW_HIDE,
    ewWaitUntilTerminated,
    ExitCode) then
  begin
    RaiseException(ExpandConstant('{cm:BrowserIntegrationStartFailed}'));
  end;

  case ExitCode of
    0:
      Log('Browser Integration registration completed.');
    13:
      RaiseException(ExpandConstant('{cm:BrowserIntegrationConflict}'));
    14:
      RaiseException(ExpandConstant('{cm:BrowserIntegrationDamaged}'));
  else
    RaiseException(ExpandConstant('{cm:BrowserIntegrationFailed}'));
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ExitCode: Integer;
begin
  if (CurUninstallStep <> usUninstall) or
     BrowserIntegrationUninstallCleanupCompleted then
  begin
    exit;
  end;

  if not Exec(
    ExpandConstant('{app}\MediaLock.exe'),
    '--uninstall-cleanup',
    ExpandConstant('{app}'),
    SW_HIDE,
    ewWaitUntilTerminated,
    ExitCode) then
  begin
    MsgBox(
      ExpandConstant('{cm:BrowserIntegrationUninstallFailed}'),
      mbError,
      MB_OK);
    Abort;
  end;

  case ExitCode of
    0:
      Log('Browser Integration uninstall cleanup completed.');
    13:
      begin
        Log('Foreign Browser Integration registration was preserved.');
        MsgBox(
          ExpandConstant('{cm:BrowserIntegrationUninstallForeignPreserved}'),
          mbInformation,
          MB_OK);
      end;
    14:
      begin
        Log('Damaged Browser Integration registration was preserved.');
        MsgBox(
          ExpandConstant('{cm:BrowserIntegrationUninstallDamagedPreserved}'),
          mbInformation,
          MB_OK);
      end;
  else
    begin
      MsgBox(
        ExpandConstant('{cm:BrowserIntegrationUninstallFailed}'),
        mbError,
        MB_OK);
      Abort;
    end;
  end;

  BrowserIntegrationUninstallCleanupCompleted := True;
end;

function TryParseReleaseVersion(
  const VersionText: String;
  var BasePackedVersion: Int64;
  var IsStable: Boolean;
  var PrereleaseNumber: Int64): Boolean;
var
  BaseVersion: String;
  PrereleaseText: String;
  PrereleasePosition: Integer;
begin
  PrereleasePosition := Pos('-rc.', VersionText);
  if PrereleasePosition = 0 then
  begin
    BaseVersion := VersionText;
    IsStable := True;
    PrereleaseNumber := 0;
  end
  else
  begin
    BaseVersion := Copy(VersionText, 1, PrereleasePosition - 1);
    IsStable := False;
    PrereleaseText := Copy(
      VersionText,
      PrereleasePosition + Length('-rc.'),
      MaxInt);
    PrereleaseNumber := StrToInt64Def(PrereleaseText, -1);
  end;

  Result :=
    (IsStable or (PrereleaseNumber >= 0)) and
    StrToVersion(BaseVersion + '.0', BasePackedVersion);
end;

function CompareReleaseVersions(
  const LeftBasePackedVersion: Int64;
  const LeftIsStable: Boolean;
  const LeftPrereleaseNumber: Int64;
  const RightBasePackedVersion: Int64;
  const RightIsStable: Boolean;
  const RightPrereleaseNumber: Int64): Integer;
begin
  Result := ComparePackedVersion(
    LeftBasePackedVersion,
    RightBasePackedVersion);
  if Result <> 0 then
  begin
    exit;
  end;

  if LeftIsStable and not RightIsStable then
  begin
    Result := 1;
    exit;
  end;

  if not LeftIsStable and RightIsStable then
  begin
    Result := -1;
    exit;
  end;

  if LeftPrereleaseNumber < RightPrereleaseNumber then
    Result := -1
  else if LeftPrereleaseNumber > RightPrereleaseNumber then
    Result := 1
  else
    Result := 0;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  CandidateBasePackedVersion: Int64;
  CandidateIsStable: Boolean;
  CandidatePrereleaseNumber: Int64;
  InstalledBasePackedVersion: Int64;
  InstalledIsStable: Boolean;
  InstalledPrereleaseNumber: Int64;
  InstalledVersion: String;
  UninstallKey: String;
  BrowserIntegrationExitCode: Integer;
begin
  Result := '';
  UninstallKey :=
    'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' +
    '{#MediaLockAppId}' + '}_is1';

  if not RegQueryStringValue(
    HKEY_CURRENT_USER,
    UninstallKey,
    'DisplayVersion',
    InstalledVersion) then
  begin
    exit;
  end;

  if not TryParseReleaseVersion(
    InstalledVersion,
    InstalledBasePackedVersion,
    InstalledIsStable,
    InstalledPrereleaseNumber) then
  begin
    Result :=
      'Media Lock cannot verify the installed version (' + InstalledVersion +
      '). Repair or uninstall the existing installation before continuing.';
    exit;
  end;

  if not TryParseReleaseVersion(
    '{#AppVersion}',
    CandidateBasePackedVersion,
    CandidateIsStable,
    CandidatePrereleaseNumber) then
  begin
    Result :=
      'Media Lock cannot verify this installer version. Download a new installer ' +
      'from the official release page.';
    exit;
  end;

  if CompareReleaseVersions(
    InstalledBasePackedVersion,
    InstalledIsStable,
    InstalledPrereleaseNumber,
    CandidateBasePackedVersion,
    CandidateIsStable,
    CandidatePrereleaseNumber) > 0 then
  begin
    Result :=
      'Media Lock ' + InstalledVersion + ' is already installed. This installer ' +
      'contains the older version {#AppVersion}. Install version ' +
      InstalledVersion + ' or a newer release instead; Media Lock will not ' +
      'overwrite a newer installation because doing so could damage its settings.';
    exit;
  end;

  BrowserIntegrationProgressPage.SetText(
    ExpandConstant('{cm:BrowserIntegrationPreparingCheck}'),
    '');
  BrowserIntegrationProgressPage.SetProgress(0, 2);
  BrowserIntegrationProgressPage.Show;
  try
    try
      ExtractTemporaryFile('MediaLock.exe');
      BrowserIntegrationProgressPage.SetText(
        ExpandConstant('{cm:BrowserIntegrationCheckingRegistration}'),
        '');
      BrowserIntegrationProgressPage.SetProgress(1, 2);
      if not Exec(
        ExpandConstant('{tmp}\MediaLock.exe'),
        '--check-browser-integration ' + AddQuotes(ExpandConstant('{app}')),
        ExpandConstant('{tmp}'),
        SW_HIDE,
        ewWaitUntilTerminated,
        BrowserIntegrationExitCode) then
      begin
        Result := ExpandConstant('{cm:BrowserIntegrationStartFailed}');
      end
      else
      begin
        case BrowserIntegrationExitCode of
          0:
            Log('Browser Integration preflight completed.');
          13:
            Result := ExpandConstant('{cm:BrowserIntegrationConflict}');
          14:
            Result := ExpandConstant('{cm:BrowserIntegrationDamaged}');
        else
          Result := ExpandConstant('{cm:BrowserIntegrationFailed}');
        end;
      end;
      BrowserIntegrationProgressPage.SetProgress(2, 2);
    except
      Result := ExpandConstant('{cm:BrowserIntegrationStartFailed}');
    end;
  finally
    BrowserIntegrationProgressPage.Hide;
  end;
end;
