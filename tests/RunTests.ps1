# Run after building Dropwave.exe. Uses Python 3, FFmpeg and ffprobe on PATH.
param([string]$AssemblyPath = 'Dropwave.exe')
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    # The app targets .NET Framework, so load it in Windows PowerShell.
    & "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -File $PSCommandPath -AssemblyPath $AssemblyPath
    if ($LASTEXITCODE) { throw 'Integration tests failed.' }
    return
}
$root = Split-Path -Parent $PSScriptRoot
if (![IO.Path]::IsPathRooted($AssemblyPath)) { $AssemblyPath = Join-Path $root $AssemblyPath }
[void][Reflection.Assembly]::LoadFrom($AssemblyPath)
# Check diagnoses without depending on external sites, outages or accounts.
$static = [Reflection.BindingFlags]'NonPublic, Static'
$describe = [Dropwave.MediaEngine].GetMethod('FriendlyError', $static)
$diagnostics = @(
    @('Unsupported URL: https://example.invalid/connection/404', $true, 'No video or song'),
    @('Incomplete YouTube ID abc', $true, 'incomplete'),
    @('[youtube] Ab404Ef429X: Video unavailable', $true, 'unavailable'),
    @('Unable to download webpage: HTTP Error 404: Not Found', $true, 'find that video'),
    @('HTTP Error 403: Forbidden', $true, 'blocked'),
    @('HTTP Error 429: Too Many Requests', $true, 'limiting requests'),
    @('HTTP Error 503: Service Unavailable', $true, 'site is having trouble'),
    @('Private video. Sign in if you have been granted access', $true, 'private'),
    @('Sign in to confirm you are not a bot', $true, 'browser check'),
    @('Login required for this video', $true, 'sign-in'),
    @('Video unavailable. Not available in your country.', $true, 'region'),
    @('This video is DRM protected', $true, 'copy-protected'),
    @('Requested format is not available', $true, 'format'),
    @('Unable to establish a new connection: [Errno 11001] getaddrinfo failed', $true, 'web address'),
    @('Network is unreachable', $true, 'offline'),
    @('The connection timed out', $true, 'too long to respond'),
    @('WinError 10054: connection reset by peer', $true, 'connection dropped'),
    @('No space left on device', $true, 'drive is full'),
    @('Permission denied', $false, 'folder'),
    @('The filename or extension is too long', $false, 'path is too long'),
    @('Empty output file', $false, 'range'),
    @('Invalid data found when processing input', $false, 'damaged')
)
foreach ($sample in $diagnostics) {
    $log, $isDownload, $expected = $sample
    $message = $describe.Invoke($null, @($log, $isDownload))
    if ($message -notmatch $expected -or $message.Length -gt 86 -or $message -match 'example.invalid') {
        throw "Wrong message for '$log': $message"
    }
}
$filter = [Dropwave.MediaEngine].GetMethod('FilterReason', $static)
if ($filter.Invoke($null, @('DWKINDTrue|NA')) -notmatch 'live' -or
    $filter.Invoke($null, @('DWKINDFalse|1')) -notmatch 'playlist' -or
    $filter.Invoke($null, @('DWLIST12')) -notmatch 'playlist' -or
    $null -ne $filter.Invoke($null, @('DWKINDFalse|NA'))) {
    throw 'Live and playlist filters must explain why no file was saved.'
}
Write-Host 'Passed media, connection and conversion error messages'
# Progress can arrive on worker threads without a PowerShell runspace.
Add-Type @'
public static class TestObserver {
    public static volatile bool Seen, Invalid, Converted;
    public static System.Action<string, double, string> Report = (stage, amount, info) => {
        Seen = true;
        if (amount != -1 && !(amount >= 0 && amount <= 1)) Invalid = true;
        if (stage.StartsWith("Converting to ") && amount > 0.7) Converted = true;
    };
}
'@
$base = [IO.Directory]::CreateDirectory((Join-Path $root 'build\verify')).FullName
$work = Join-Path $base ([guid]::NewGuid().ToString('N'))
$out = [IO.Directory]::CreateDirectory((Join-Path $work 'saved files')).FullName
$server = $null
try {
    # One keyframe at 0. A white frame and short tone at 0.75s identify the cut point.
    & ffmpeg -nostdin -v error -f lavfi -i 'testsrc2=size=800x480:rate=12:duration=2' `
        -f lavfi -i 'sine=frequency=440:duration=2' -ac 2 -c:v libx264 -preset ultrafast `
        -g 240 -sc_threshold 0 -vf "drawbox=color=white:t=fill:enable='eq(n,9)'" `
        -af "volume=0:enable='not(between(t,0.75,1.0))'" `
        -pix_fmt yuv420p -c:a aac -b:a 256k (Join-Path $work 'clip.mp4')
    if ($LASTEXITCODE) { throw 'Could not generate the test clip.' }
    @'
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import time
clip = Path('clip.mp4').read_bytes()
class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path == '/missing':
            self.send_error(404)
            return
        if self.path == '/page':
            self.send_response(200)
            self.send_header('Content-Type', 'text/html')
            self.end_headers()
            if self.command == 'GET':
                self.wfile.write(b'<html><body>No media here</body></html>')
            return
        if self.path == '/slow.mp4':
            Path('waiting').touch()
            time.sleep(30)
        self.send_response(200)
        self.send_header('Content-Type', 'video/mp4')
        self.send_header('Content-Length', str(len(clip)))
        self.end_headers()
        if self.command == 'GET':
            self.wfile.write(clip)
    do_HEAD = do_GET
server = ThreadingHTTPServer(('127.0.0.1', 0), Handler)
Path('port').write_text(str(server.server_port))
server.serve_forever()
'@ | Set-Content -LiteralPath (Join-Path $work 'serve.py') -Encoding Ascii
    $python = py -3 -c 'import sys; print(sys.executable)'
    $server = Start-Process -WindowStyle Hidden -PassThru -FilePath $python -WorkingDirectory $work -ArgumentList 'serve.py'
    $portFile = Join-Path $work 'port'
    for ($i = 0; $i -lt 100 -and !(Test-Path -LiteralPath $portFile); $i++) { Start-Sleep -Milliseconds 100 }
    $url = 'http://127.0.0.1:' + (Get-Content -LiteralPath $portFile)
    $lookup = [Dropwave.MediaEngine].GetMethod('DurationAsync', $static)
    $info = $lookup.Invoke($null, @("$url/page", [Threading.CancellationToken]::None)).GetAwaiter().GetResult()
    if ($info.Item1 -or $null -ne $info.Item2 -or $info.Item3 -notmatch 'No video or song') {
        throw "A non-media page should prompt for a direct link. Got '$($info.Item3)'"
    }
    $info = $lookup.Invoke($null, @("$url/missing", [Threading.CancellationToken]::None)).GetAwaiter().GetResult()
    if ($info.Item1 -or $null -ne $info.Item2 -or $info.Item3 -notmatch 'find that video') {
        throw "A missing video should prompt to check the link. Got '$($info.Item3)'"
    }
    $info = $lookup.Invoke($null, @("$url/clip.mp4", [Threading.CancellationToken]::None)).GetAwaiter().GetResult()
    if (!$info.Item1 -or [math]::Abs($info.Item2 - 2.0) -gt 0.05 -or $null -ne $info.Item3) { throw 'Incorrect direct video duration.' }
    Write-Host 'Passed media link verification and duration lookup'
    $cases = @(
        # Format, quality, container, audio codec, video codec, optional start and end
        @('MP3', '320 kbps', 'mp3', 'mp3', ''),
        @('WAV', 'Best', 'wav', 'pcm_.+', ''),
        @('FLAC', 'Best', 'flac', 'flac', ''),
        @('M4A', '192 kbps', 'm4a', 'aac', ''),
        @('Opus', '128 kbps', 'ogg', 'opus', ''),
        @('MP4', '720p', 'mp4', 'aac', 'h264'),
        @('MP4', '360p', 'mp4', 'aac', 'h264'),
        @('MKV', 'Best', 'matroska', 'aac', 'h264'),
        @('WebM', 'Best', 'webm', 'opus|vorbis', 'vp9|vp8|av1'),
        @('MP3', '320 kbps', 'mp3', 'mp3', ''),
        @('MP3', '320 kbps', 'mp3', 'mp3', '', 0.75, 1.75),
        @('MP4', '720p', 'mp4', 'aac', 'h264', 0.75, 1.75),
        @('WAV', 'Best', 'wav', 'pcm_.+', '', 0.75, $null)
    )
    $original = $null
    foreach ($case in $cases) {
        $format, $quality, $container, $audio, $video, $start, $end = $case
        [TestObserver]::Seen = $false
        [TestObserver]::Converted = $false
        $duration = 2.0
        if ($null -ne $start) {
            if ($null -ne $end) { $duration = $end }
            $duration -= $start
            $task = [Dropwave.MediaEngine]::DownloadAsync("$url/clip.mp4", $out, $format, $quality,
                [TestObserver]::Report, [Threading.CancellationToken]::None, $start, $end)
        } else {
            $task = [Dropwave.MediaEngine]::DownloadAsync("$url/clip.mp4", $out, $format, $quality,
                [TestObserver]::Report, [Threading.CancellationToken]::None)
        }
        $file = $task.GetAwaiter().GetResult()
        $probe = & ffprobe -v error -show_entries stream=codec_type,codec_name,bit_rate,height:format=duration,format_name `
            -of json $file | ConvertFrom-Json
        $a = @($probe.streams | Where-Object codec_type -eq audio)
        $v = @($probe.streams | Where-Object codec_type -eq video)
        if ($LASTEXITCODE -or ![TestObserver]::Seen -or [TestObserver]::Invalid -or [IO.Path]::GetDirectoryName($file) -ne $out -or
            [IO.Path]::GetExtension($file) -ne ".$format" -or $probe.format.format_name.Split(',') -notcontains $container -or
            [Math]::Abs([double]$probe.format.duration - $duration) -gt 0.08 -or $a.Count -ne 1 -or $a[0].codec_name -notmatch $audio -or
            $v.Count -ne [int][bool]$video -or ($video -and $v[0].codec_name -notmatch $video)) {
            throw "Unexpected $format output at $file. $($probe | ConvertTo-Json -Depth 4)"
        }
        if ($video) {
            $expectedHeight = if ($quality -eq '360p') { 360 } else { 480 }
            if ($v[0].height -ne $expectedHeight) { throw "Wrong resolution for $format $quality." }
        }
        if ($format -eq 'MP3') {
            if ([int]$a[0].bit_rate -ne 320000) { throw 'Incorrect MP3 bitrate.' }
            if (!$original) { $original = Get-FileHash -LiteralPath $file }
            elseif ($original.Path -eq $file -or (Get-FileHash -LiteralPath $original.Path).Hash -ne $original.Hash) {
                throw 'Duplicate download replaced the original.'
            }
        }
        if ($null -ne $start) {
            if (![TestObserver]::Converted) { throw "Conversion progress did not reflect the $format clip length." }
            $marker = Join-Path $work "$format.marker"
            if ($video) {
                # The first frame should be the white flash, not the preceding keyframe.
                & ffmpeg -nostdin -v error -i $file -an -frames:v 1 -vf 'scale=1:1,format=gray' -f rawvideo $marker
                if ($LASTEXITCODE -or [IO.File]::ReadAllBytes($marker)[0] -lt 240) { throw 'Incorrect first video frame.' }
            } else {
                # Unsigned 8-bit silence is 128. The clip must begin with the tone.
                & ffmpeg -nostdin -v error -i $file -t 0.15 -ac 1 -ar 8000 -f u8 $marker
                $peak = ([IO.File]::ReadAllBytes($marker) | Measure-Object -Maximum).Maximum
                if ($LASTEXITCODE -or $peak -lt 135) { throw "Incorrect $format clip start." }
            }
        }
        Write-Host "Passed $format $quality -> $([IO.Path]::GetFileName($file))"
    }
    foreach ($range in @(@(-1.0, 1.0), @(1.5, 1.0), @(1.0, 1.0), @(3.0, $null), @(0.25, 5.0))) {
        $start, $end = $range
        $failure = $null
        [TestObserver]::Seen = $false
        try {
            $task = [Dropwave.MediaEngine]::DownloadAsync("$url/clip.mp4", $out, 'MP3', '320 kbps',
                [TestObserver]::Report, [Threading.CancellationToken]::None, $start, $end)
            [void]$task.GetAwaiter().GetResult()
        } catch { $failure = $_.Exception.GetBaseException() }
        if ($start -gt 2 -or $end -gt 2) {
            $field = if ($start -gt 2) { 'Start' } else { 'End' }
            if ($failure -isnot [InvalidOperationException] -or $failure.Message -notmatch "$field time.*00:02") {
                throw "Expected an error identifying the $field field and actual duration. Got '$($failure.Message)'"
            }
        } elseif ($failure -isnot [ArgumentException] -or [TestObserver]::Seen) {
            throw "Invalid range ($start, $end) was not rejected before download."
        }
    }
    if (@(Get-ChildItem -Force -LiteralPath $out).Count -ne $cases.Count) { throw 'Unexpected output after invalid clips.' }
    Write-Host 'Passed invalid ranges and out-of-bounds start and end'
    $cts = New-Object Threading.CancellationTokenSource
    $task = [Dropwave.MediaEngine]::DownloadAsync("$url/slow.mp4", $out, 'MP3', '320 kbps', [TestObserver]::Report, $cts.Token)
    $waiting = Join-Path $work 'waiting'
    for ($i = 0; $i -lt 150 -and !(Test-Path -LiteralPath $waiting); $i++) { Start-Sleep -Milliseconds 100 }
    $cts.Cancel()
    try { [void]$task.GetAwaiter().GetResult() } catch [OperationCanceledException] {}
    $cts.Dispose()
    if (!(Test-Path -LiteralPath $waiting) -or !$task.IsCanceled -or
        @(Get-ChildItem -Force -LiteralPath $out).Count -ne $cases.Count) { throw 'Cancellation or cleanup failed.' }
    Write-Host 'Passed cancellation and cleanup'
} finally {
    if ($server -and !$server.HasExited) { $server.Kill(); $server.WaitForExit() }
    if ((Split-Path -Parent (Resolve-Path -LiteralPath $work).Path) -eq $base) {
        Remove-Item -LiteralPath $work -Recurse -Force
    }
}
