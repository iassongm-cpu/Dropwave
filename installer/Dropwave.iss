[Setup]
AppId=Dropwave.iassongm-cpu
AppName=Dropwave
AppVersion=1.5.1
AppPublisher=iassongm-cpu
AppPublisherURL=https://github.com/iassongm-cpu/Dropwave
DefaultDirName={localappdata}\Programs\Dropwave
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
WizardStyle=modern
DisableProgramGroupPage=yes
SetupIconFile=..\build\Dropwave.ico
OutputDir=..\build
OutputBaseFilename=Dropwave-Setup-x64
UninstallDisplayIcon={app}\Dropwave.exe
ArchiveExtraction=full
ExtraDiskSpaceRequired=480000000
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: desktopicon; Description: "Create a &desktop shortcut"

[Files]
Source: "..\Dropwave.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{tmp}\yt-dlp.exe"; DestDir: "{app}\tools"; Flags: external ignoreversion
Source: "{tmp}\runtime\deno.exe"; DestDir: "{app}\tools"; Flags: external ignoreversion
Source: "{tmp}\media\ffmpeg.exe"; DestDir: "{app}\tools"; Flags: external ignoreversion
Source: "{tmp}\media\ffprobe.exe"; DestDir: "{app}\tools"; Flags: external ignoreversion

[Icons]
Name: "{userprograms}\Dropwave"; Filename: "{app}\Dropwave.exe"; WorkingDir: "{app}"; Check: not IsTest
Name: "{userdesktop}\Dropwave"; Filename: "{app}\Dropwave.exe"; WorkingDir: "{app}"; Tasks: desktopicon; Check: not IsTest

[Run]
Filename: "{app}\Dropwave.exe"; Description: "Open Dropwave"; Flags: postinstall nowait skipifsilent

[Code]
var Downloads: TDownloadWizardPage;

function IsTest: Boolean;
begin
  Result := ExpandConstant('{param:NoLinks|0}') = '1';
end;

function InitializeSetup: Boolean;
begin
  Result := IsDotNetInstalled(net48, 0);
  if not Result then
    SuppressibleMsgBox('Install Microsoft .NET Framework 4.8 and run Dropwave Setup again.', mbError, MB_OK, IDOK);
end;

procedure InitializeWizard;
begin
  Downloads := CreateDownloadPage('Getting the media tools', 'Downloading and verifying yt-dlp, Deno and FFmpeg from GitHub.', nil);
  Downloads.ShowBaseNameInsteadOfUrl := True;
  WizardForm.ReadyLabel.Caption := 'Setup will download about 190 MB of media tools from GitHub. Keep your internet connection active until installation finishes.';
end;

function NextButtonClick(Page: Integer): Boolean;
begin
  Result := True;
  if Page <> wpReady then exit;
  Downloads.Clear;
  Downloads.Add('https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe',
    'yt-dlp.exe','4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6');
  Downloads.Add('https://github.com/denoland/deno/releases/download/v2.9.8/deno-x86_64-pc-windows-msvc.zip',
    'deno.zip','cba84b26e0df5ae7f74fc66b86a95b866872a86292ebd84fa1e959927edd93bf');
  Downloads.Add('https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip',
    'ffmpeg.zip','b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd');
  Downloads.Show;
  try
    try
      Downloads.Download;
      Downloads.SetText('Unpacking the media tools...', '');
      ExtractArchive(ExpandConstant('{tmp}\deno.zip'), ExpandConstant('{tmp}\runtime'), '', False, nil);
      ExtractArchive(ExpandConstant('{tmp}\ffmpeg.zip'), ExpandConstant('{tmp}\media'), '', False, nil);
    except
      Result := False;
      if not Downloads.AbortedByUser then
        SuppressibleMsgBox('Setup could not prepare the media tools. ' + GetExceptionMessage + #13#10 + 'Check your connection and try again.', mbError, MB_OK, IDOK);
    end;
  finally
    Downloads.Hide;
  end;
end;
