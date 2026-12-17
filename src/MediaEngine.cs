using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Dropwave
{
    public static class MediaEngine
    {
        const string OneItem = "Paste a link to one video or song from the playlist.";
        const string Live = "This stream is live. Try again when the recording is available.";
        const string NoMedia = "No video or song found here. Copy the link from the player’s Share button.";
        const string BadLink = "This link looks incomplete. Copy the full link to a video or song.";
        const string NoSpace = "The drive is full. Free up space or choose another drive.";
        const string NoAccess = "Dropwave can’t save here. Choose a folder you can write to.";
        const string LongPath = "The save path is too long. Choose a folder closer to the drive root.";
        const string BadFolder = "The save folder is unavailable. Choose another folder.";

        public static Task<string> DownloadAsync(string url, string folder, string format, string quality,
            Action<string, double, string> report, CancellationToken token) =>
            DownloadAsync(url, folder, format, quality, report, token, 0, null);

        public static async Task<string> DownloadAsync(string url, string folder, string format, string quality,
            Action<string, double, string> report, CancellationToken token, double startSeconds, double? endSeconds)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("Paste a link to a video or song before downloading.");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") || uri.UserInfo.Length != 0 ||
                url.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
                throw new ArgumentException(BadLink);

            // FFmpeg interprets decimal timestamps in microseconds. Check before any network work.
            startSeconds = Math.Round(startSeconds, 6);
            if (endSeconds.HasValue) endSeconds = Math.Round(endSeconds.Value, 6);
            if (!(startSeconds >= 0 && startSeconds < TimeSpan.MaxValue.TotalSeconds))
                throw new ArgumentException("Enter a valid start time of zero or later.");
            if (endSeconds.HasValue && !(endSeconds.Value > startSeconds && endSeconds.Value < TimeSpan.MaxValue.TotalSeconds))
                throw new ArgumentException("Choose an end time after the start, or leave it blank.");
            bool clipping = startSeconds > 0 || endSeconds.HasValue;

            bool video = format == "MP4" || format == "MKV" || format == "WebM";
            if (!video && !new[] { "MP3", "M4A", "Opus", "FLAC", "WAV" }.Contains(format))
                throw new ArgumentException("Choose an audio or video format.");
            int limit = 0;
            if (quality != "Best" && format != "WAV" && format != "FLAC")
            {
                string[] options = video
                    ? new[] { "2160p", "1440p", "1080p", "720p", "480p", "360p" }
                    : new[] { "128 kbps", "192 kbps", "256 kbps", "320 kbps" };
                if (!options.Contains(quality)) throw new ArgumentException("Choose a quality from the list.");
                limit = int.Parse(Regex.Match(quality, @"^\d+").Value, CultureInfo.InvariantCulture);
            }

            // Stage beside the destination for an atomic, no-overwrite rename, even on other drives.
            try { folder = Path.GetFullPath(folder); }
            catch (PathTooLongException ex) { throw new IOException(LongPath, ex); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException)
            { throw new IOException(BadFolder, ex); }
            if (folder.Length > 178)
                throw new IOException(LongPath);
            string work = Path.Combine(folder, ".dropwave-" + Guid.NewGuid().ToString("N"));
            token.ThrowIfCancellationRequested();
            try
            {
                report("Reading link", -1, "");
                await Task.Run(() => Directory.CreateDirectory(work), token).ConfigureAwait(false);
                try { File.SetAttributes(work, File.GetAttributes(work) | FileAttributes.Hidden); }
                catch (IOException) { } // Some file systems do not support hidden directories.

                var item = new Download();
                var args = DownloadArguments(url, format, video, limit);
                await RunCheckedAsync(Tools.YtDlp, args, work, line => item.Read(line, report), token)
                    .ConfigureAwait(false);
                if (item.FilePath == null)
                    throw new InvalidOperationException(item.FilterReason ?? NoMedia);

                string source = Path.GetFullPath(item.FilePath);
                if (!string.Equals(Path.GetDirectoryName(source), work, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(source).StartsWith("source.", StringComparison.OrdinalIgnoreCase) || !File.Exists(source))
                    throw new IOException("The download didn’t finish. Please try again.");

                report("Preparing file", -1, "");
                var media = await ProbeAsync(source, work, token).ConfigureAwait(false);
                double duration = Number(media.format?.duration);
                string suffix = "";
                if (clipping)
                {
                    if (!(duration > 0 && duration < TimeSpan.MaxValue.TotalSeconds))
                        throw new InvalidOperationException("Couldn’t check this file’s length. Try downloading it in full.");
                    string last = Stamp(Math.Round(duration, 3)).Replace('-', ':');
                    if (startSeconds >= duration)
                        throw new InvalidOperationException($"Start time must be before {last}, the end of this file.");
                    // Sites can round up to whole seconds. Accept that final displayed
                    // second, but never silently truncate a longer requested range.
                    if (endSeconds > duration && endSeconds != Math.Ceiling(duration))
                        throw new InvalidOperationException($"End time is past {last}. Choose an earlier time or leave it blank.");
                    bool toEnd = !endSeconds.HasValue || endSeconds.Value > duration;
                    duration = (toEnd ? duration : endSeconds.Value) - startSeconds;
                    suffix = " [" + Stamp(startSeconds) + " to " + (toEnd ? "end" : Stamp(endSeconds.Value)) + "]";
                }
                var output = Path.Combine(work, "result." + format.ToLowerInvariant());
                await ConvertAsync(media, item, source, output, work, video, format, limit, report, token,
                    clipping, startSeconds, duration)
                    .ConfigureAwait(false);
                if (!File.Exists(output) || new FileInfo(output).Length == 0)
                    throw new IOException("The converted file was empty. Try another format.");

                report("Saving file", -1, "");
                token.ThrowIfCancellationRequested();
                return Publish(output, folder, item.Title, suffix);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException(NoAccess, ex);
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 39 or 112)
            {
                throw new IOException(NoSpace, ex);
            }
            catch (PathTooLongException ex) { throw new IOException(LongPath, ex); }
            catch (IOException ex) when (ex is DirectoryNotFoundException || ex is DriveNotFoundException ||
                (ex.HResult & 0xffff) is 21 or 53 or 67 or 123 or 267)
            { throw new IOException(BadFolder, ex); }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
            { throw new IOException("Another app is using this file. Close it and try again.", ex); }
            finally
            {
                // A cancelled process tree can take a moment to release its last open file.
                for (int i = 0; i < 5 && Directory.Exists(work); i++)
                {
                    try { Directory.Delete(work, true); break; }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { await Task.Delay(100 * (i + 1)).ConfigureAwait(false); }
                }
            }
        }

        static string Stamp(double seconds)
        {
            long minutes = (long)seconds / 60;
            string hours = minutes >= 60 ? (minutes / 60).ToString("00", CultureInfo.InvariantCulture) + "-" : "";
            return hours + (minutes % 60).ToString("00", CultureInfo.InvariantCulture) + "-"
                + (seconds % 60).ToString("00.######", CultureInfo.InvariantCulture);
        }

        static List<string> SourceArguments()
        {
            var args = new List<string> {
                "--ignore-config", "--no-plugin-dirs", "--no-js-runtimes",
                "--no-playlist", "--playlist-items", "1", "--match-filters", "!is_live & !playlist_index",
                "--print", "pre_process:DWKIND%(is_live)s|%(playlist_index)s",
                "--print", "playlist:DWLIST%(playlist_count)s",
                "--encoding", "utf-8", "--color", "never"
            };
            if (!string.IsNullOrEmpty(Tools.Deno)) args.AddRange(new[] { "--js-runtimes", "deno:" + Tools.Deno });
            return args;
        }

        // Filtered items can exit successfully without a duration or a file.
        // Read only structured markers, never display any text from a site.
        static string FilterReason(string line)
        {
            if (line.StartsWith("DWLIST", StringComparison.Ordinal)) return OneItem;
            if (!line.StartsWith("DWKIND", StringComparison.Ordinal)) return null;
            var flags = line.Substring(6).Split('|');
            if (flags.Length != 2) return null;
            if (int.TryParse(flags[1], out _)) return OneItem;
            return bool.TryParse(flags[0], out bool live) && live ? Live : null;
        }

        // Read only metadata for the empty time fields. Missing duration is
        // normal for some sites and should never prevent a download.
        internal static async Task<(bool Found, double? Seconds, string Error)> DurationAsync(string url, CancellationToken token)
        {
            var args = SourceArguments();
            args.AddRange(new[] {
                "--simulate", "--no-check-formats", "--no-warnings",
                "--socket-timeout", "8", "--retries", "0", "--extractor-retries", "0",
                "--print", "DWTIME%(duration)s", "--", url
            });
            double seconds = -1;
            bool found = false;
            string reason = null;
            var errors = new StringBuilder();
            int code = await Runner.RunAsync(Tools.YtDlp, args, Tools.DirectoryPath, line =>
            {
                if (line.StartsWith("DWTIME", StringComparison.Ordinal))
                {
                    found = true;
                    seconds = Number(line.Substring(6));
                }
                else reason = FilterReason(line) ?? reason;
            }, line => RecordError(errors, line), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (code != 0 || !found)
                return (false, null, reason ?? (code != 0 ? FriendlyError(errors.ToString(), true) : NoMedia));

            // Generic direct file links can lack page metadata. Probe the
            // remote container header, with only HTTP(S) protocols enabled.
            if (seconds <= 0 && Regex.IsMatch(new Uri(url).AbsolutePath,
                @"\.(mp4|webm|mkv|mov|m4v|mp3|wav|m4a|ogg|opus|flac|aac)$", RegexOptions.IgnoreCase))
            {
                code = await Runner.RunAsync(Tools.Ffprobe, new[] {
                    "-v", "error", "-protocol_whitelist", "http,https,tcp,tls,httpproxy",
                    "-rw_timeout", "5000000", "-probesize", "1048576", "-analyzeduration", "1000000",
                    "-show_entries", "format=duration", "-of", "default=nw=1:nk=1", "-i", url
                }, Tools.DirectoryPath, line => seconds = Number(line), null, token).ConfigureAwait(false);
            }
            return (true, code == 0 && seconds > 0 && seconds < TimeSpan.MaxValue.TotalSeconds ? seconds : null, null);
        }

        static List<string> DownloadArguments(string url, string format, bool video, int limit)
        {
            var args = SourceArguments();
            args.AddRange(new[] {
                "--no-simulate", "--abort-on-error", "--abort-on-unavailable-fragments",
                "--ffmpeg-location", Path.GetDirectoryName(Tools.Ffmpeg),
                "--socket-timeout", "25", "--retries", "3", "--fragment-retries", "3",
                "--progress", "--newline", "--progress-delta", "0.2",
                "--progress-template", "download:DWPROG%(progress.status)s|%(progress._percent)s|%(progress.downloaded_bytes)s|%(progress.speed)s|%(progress.eta)s|%(info.vcodec)s|%(info.acodec)s",
                "--print", "before_dl:DWMETA%(.{title,track,artist,album,uploader,creator,release_year})j",
                "--print", "after_move:DWPATH%(filepath)j",
                "--output", "source.%(ext)s", "--format", video ? "bv*+ba/b/bv" : "ba/b",
                "--merge-output-format", "mkv"
            });
            if (video)
            {
                // Prefer the closest stream under the selected limit. Enforce the cap after
                // probing too, because direct URLs often have no resolution information.
                string sort = "lang,res" + (limit == 0 ? "" : ":" + limit) + ",fps";
                if (format == "MP4") sort += ",hdr:sdr,vcodec:h264,acodec:mp4a";
                if (format == "WebM") sort += ",vcodec:vp9,acodec:opus";
                args.AddRange(new[] { "--format-sort", sort });
            }
            args.AddRange(new[] { "--", url });
            return args;
        }

        sealed class Download
        {
            public string FilePath, Title, Track, Artist, Album, Year, FilterReason;
            public void Read(string line, Action<string, double, string> report)
            {
                // Parse only the explicit templates, never yt-dlp's human-readable log.
                if (line.StartsWith("DWPATH", StringComparison.Ordinal))
                    FilePath = new JavaScriptSerializer().Deserialize<string>(line.Substring(6));
                else if (line.StartsWith("DWMETA", StringComparison.Ordinal))
                {
                    var tags = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(line.Substring(6));
                    string Get(string key) => tags.TryGetValue(key, out var value) ? value?.ToString() : null;
                    Title = Get("title") ?? "Download";
                    Track = Get("track");
                    Artist = Get("artist") ?? Get("creator") ?? Get("uploader");
                    Album = Get("album");
                    Year = Get("release_year");
                    report("Downloading", -1, "");
                }
                else if (line.StartsWith("DWPROG", StringComparison.Ordinal))
                {
                    var fields = line.Substring(6).Split('|');
                    if (fields.Length != 7) return;
                    string stage = fields[5] == "none" ? "Downloading audio" :
                        fields[6] == "none" ? "Downloading video" : "Downloading";
                    double percent = Number(fields[1]), bytes = Number(fields[2]), speed = Number(fields[3]), eta = Number(fields[4]);
                    var parts = new List<string>();
                    if (bytes > 0) parts.Add(Size(bytes));
                    if (speed > 0 && fields[0] != "finished") parts.Add(Size(speed) + "/s");
                    if (eta > 0 && eta < 86400)
                        parts.Add(TimeSpan.FromSeconds(eta).ToString(eta >= 3600 ? @"h\:mm\:ss" : @"m\:ss") + " left");
                    report(stage, percent < 0 ? -1 : Math.Min(1, percent / 100), string.Join("  ·  ", parts));
                }
                else FilterReason = MediaEngine.FilterReason(line) ?? FilterReason;
            }
        }

        static double Number(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : -1;

        static string Size(double value) => value >= 1e9 ? $"{value / 1e9:0.##} GB" :
            value >= 1e6 ? $"{value / 1e6:0.#} MB" : $"{value / 1e3:0.#} KB";

        sealed class Probe
        {
            public StreamInfo[] streams { get; set; }
            public ContainerInfo format { get; set; }
        }
        sealed class StreamInfo
        {
            public int index { get; set; }
            public string codec_type { get; set; }
            public string codec_name { get; set; }
            public string pix_fmt { get; set; }
            public int width { get; set; }
            public int height { get; set; }
            public int channels { get; set; }
            public int sample_rate { get; set; }
            public Dictionary<string, int> disposition { get; set; }
        }
        sealed class ContainerInfo
        {
            public string duration { get; set; }
            public Dictionary<string, string> tags { get; set; }
        }

        static async Task<Probe> ProbeAsync(string source, string work, CancellationToken token)
        {
            var json = new StringBuilder();
            var args = new[] {
                "-v", "error", "-protocol_whitelist", "file,pipe", "-show_entries",
                "stream=index,codec_type,codec_name,width,height,channels,sample_rate,pix_fmt:stream_disposition=attached_pic:format=duration:format_tags=title,artist,album,date",
                "-of", "json", "-i", source
            };
            await RunCheckedAsync(Tools.Ffprobe, args, work, s => json.AppendLine(s), token).ConfigureAwait(false);
            return new JavaScriptSerializer().Deserialize<Probe>(json.ToString());
        }

        static async Task ConvertAsync(Probe media, Download item, string source, string output, string work,
            bool video, string format, int limit, Action<string, double, string> report, CancellationToken token,
            bool clipping, double startSeconds, double duration)
        {
            var v = media.streams.FirstOrDefault(s => s.codec_type == "video" &&
                !(s.disposition != null && s.disposition.TryGetValue("attached_pic", out int attached) && attached != 0));
            var a = media.streams.FirstOrDefault(s => s.codec_type == "audio");
            if (video && v == null) throw new InvalidOperationException("This link has audio only. Choose an audio format.");
            if (!video && a == null) throw new InvalidOperationException("This video doesn’t have an audio track.");

            var args = new List<string> {
                "-nostdin", "-n", "-hide_banner", "-loglevel", "error", "-xerror",
                "-abort_on", clipping ? "empty_output+empty_output_stream" : "empty_output",
                "-nostats", "-progress", "pipe:1", "-protocol_whitelist", "file,pipe"
            };
            // Seek before opening the input. Re-encoding both streams lets FFmpeg discard
            // frames between the preceding keyframe and the precise requested start.
            if (startSeconds > 0)
                args.AddRange(new[] { "-ss", startSeconds.ToString("0.######", CultureInfo.InvariantCulture), "-accurate_seek" });
            args.AddRange(new[] { "-i", source, "-map_metadata", "-1" });
            if (clipping)
                args.AddRange(new[] { "-t", duration.ToString("0.######", CultureInfo.InvariantCulture), "-map_chapters", "-1" });
            if (video) args.AddRange(new[] { "-map", "0:" + v.index });
            if (a != null) args.AddRange(new[] { "-map", "0:" + a.index });
            bool encoding = false;
            if (video)
            {
                bool resize = limit > 0 && Math.Min(v.width, v.height) > limit;
                bool compatible = format == "MKV" || (format == "MP4" ? v.codec_name == "h264" && v.pix_fmt == "yuv420p"
                    : v.codec_name == "vp9" || v.codec_name == "av1" || v.codec_name == "vp8");
                if (!clipping && compatible && !resize) args.AddRange(new[] { "-c:v", "copy" });
                else
                {
                    encoding = true;
                    var filter = resize ? "scale=" + (v.width >= v.height ? "-2:" + limit : limit + ":-2") :
                        "pad=ceil(iw/2)*2:ceil(ih/2)*2";
                    args.AddRange(new[] { "-vf", filter, "-pix_fmt", "yuv420p" });
                    if (format == "WebM")
                        args.AddRange(new[] { "-c:v", "libvpx-vp9", "-crf", "28", "-b:v", "0", "-cpu-used", "4", "-row-mt", "1" });
                    else args.AddRange(new[] { "-c:v", "libx264", "-preset", "veryfast", "-crf", "18" });
                }
            }
            if (a != null)
            {
                string codec = format switch {
                    "MP3" => "libmp3lame", "MP4" or "M4A" => "aac", "WebM" or "Opus" => "libopus",
                    "FLAC" => "flac", "WAV" => "pcm_s16le", "MKV" when clipping => "aac", _ => "copy"
                };
                if (!clipping && (video || limit == 0) && (codec == a.codec_name ||
                    (codec == "libopus" && a.codec_name == "opus") || (codec == "libmp3lame" && a.codec_name == "mp3")))
                    codec = "copy";
                args.AddRange(new[] { "-c:a", codec });
                if (codec != "copy") encoding = true;
                if (codec == "aac" || codec == "libmp3lame" || codec == "libopus")
                {
                    int bitrate = video ? 192 : limit == 0 ? 320 : limit;
                    args.AddRange(new[] { "-b:a", bitrate + "k" });
                    if (a.channels > 2 || (a.channels == 1 && bitrate > 256 && codec != "libmp3lame"))
                        args.AddRange(new[] { "-ac", "2" });
                    if (a.sample_rate < 32000 || a.sample_rate > 48000) args.AddRange(new[] { "-ar", "48000" });
                }
            }
            if (format == "M4A" || format == "MP4") args.AddRange(new[] { "-movflags", "+faststart" });
            if (format == "WAV") args.AddRange(new[] { "-rf64", "auto" });
            string Existing(string k) => media.format?.tags?.FirstOrDefault(p =>
                p.Key.Equals(k, StringComparison.OrdinalIgnoreCase)).Value;
            void Tag(string name, string value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    args.AddRange(new[] { "-metadata", name + "=" + Clean(value, 512) });
            }
            Tag("title", item.Track ?? Existing("title") ?? item.Title);
            Tag("artist", item.Artist ?? Existing("artist"));
            Tag("album", item.Album ?? Existing("album"));
            Tag("date", item.Year ?? Existing("date"));
            args.Add(output);

            string stage = (encoding ? "Converting to " : "Saving ") + format;
            report(stage, duration > 0 ? 0 : -1, "");
            await RunCheckedAsync(Tools.Ffmpeg, args, work, line =>
            {
                if (duration > 0 && line.StartsWith("out_time_us=", StringComparison.Ordinal))
                {
                    double time = Number(line.Substring(12)) / 1e6;
                    if (time >= 0) report(stage, Math.Min(1, time / duration), "");
                }
            }, token).ConfigureAwait(false);
        }

        static string Clean(string value, int length)
        {
            string cleaned = Regex.Replace(value, @"[\p{Cc}\u202A-\u202E\u2066-\u2069]+", " ").Trim();
            if (cleaned.Length <= length) return cleaned;
            return cleaned.Substring(0, char.IsHighSurrogate(cleaned[length - 1]) ? length - 1 : length);
        }

        static string Publish(string file, string folder, string title, string suffix)
        {
            var name = Clean(title ?? "Download", Math.Min(150, 236 - folder.Length) - suffix.Length);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
            name = name.Trim(' ', '.');
            if (name.Length == 0) name = "Download";
            name += suffix;
            if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase))
                name = "_" + name;
            for (int i = 1; i <= 9999; i++)
            {
                var dest = Path.Combine(folder, name + (i == 1 ? "" : $" ({i})") + Path.GetExtension(file));
                if (File.Exists(dest) || Directory.Exists(dest)) continue;
                try { File.Move(file, dest); return dest; }
                catch (IOException) when (File.Exists(dest)) { } // Another job finished first.
            }
            throw new IOException("Too many files have this name. Choose a different folder.");
        }

        static async Task RunCheckedAsync(string exe, IEnumerable<string> args, string work, Action<string> read,
            CancellationToken token)
        {
            var errors = new StringBuilder();
            Exception parseError = null;
            int code = await Runner.RunAsync(exe, args, work, line =>
            {
                if (line == null || parseError != null) return;
                try { read(line); }
                catch (Exception ex) { parseError = ex; }
            }, line => RecordError(errors, line), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (code != 0) throw new InvalidOperationException(FriendlyError(errors.ToString(), exe == Tools.YtDlp));
            if (parseError != null) throw new InvalidOperationException("Couldn’t read the media details. Try a different link.", parseError);
        }

        static void RecordError(StringBuilder errors, string line)
        {
            if (line == null) return;
            // Discard earlier warnings when the tool reports its final diagnosis.
            if (errors.Length > 16384 || line.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
                errors.Clear();
            errors.AppendLine(line.Length <= 8192 ? line : line.Substring(0, 8192));
        }

        static string FriendlyError(string error, bool downloading)
        {
            // URLs and video IDs may themselves contain words like "connection"
            // or numbers like "404". Never echo raw diagnostics or treat IDs as status codes.
            error = Regex.Replace(error.ToLowerInvariant(), @"https?://\S+", "");
            bool Has(params string[] parts) => parts.Any(part => error.Contains(part));
            string http = Regex.Match(error, @"\bhttp(?:\s*error| status(?: code)?|/\d(?:\.\d)?)?[: ]+([45]\d\d)\b").Groups[1].Value;
            if (Has("no space left", "disk full", "not enough space", "disk quota exceeded", "winerror 112")) return NoSpace;
            if (Has("name too long", "filename or extension is too long", "winerror 206")) return LongPath;
            if (Has("system cannot find the path", "winerror 3]")) return BadFolder;
            if (http == "" && Has("permission denied", "access is denied", "read-only file system")) return NoAccess;
            if (!downloading)
            {
                if (Has("empty output", "nothing was written", "no packets"))
                    return "There’s no media in that range. Try an earlier start or a longer clip.";
                if (Has("invalid data", "moov atom not found", "corrupt"))
                    return "This media file is incomplete or damaged. Download it again or try another link.";
                return "Couldn’t convert this file. Try another format.";
            }

            if (Has("incomplete youtube id", "invalid url", "not a valid url", "truncated url", "invalid video id")) return BadLink;
            if (Has("unsupported url", "no video could be found", "no media found")) return NoMedia;
            if (Has("private video", "video is private", "this video is unavailable because it is private"))
                return "This video is private. Choose a public video instead.";
            if (Has("not available in your country", "not available in your region", "geo restricted", "geo-restricted"))
                return "This site restricts playback in your region. Try another video or song.";
            if (Has("drm protected", "drm-protected", "digital rights management"))
                return "This media is copy-protected. Choose an unprotected video or song.";
            if (Has("live event will begin", "premieres in", "premiere will begin", "scheduled to start"))
                return "This video hasn’t started yet. Try again after it finishes.";
            if (Has("currently live", "is a live stream", "livestreams are not supported")) return Live;
            if (Has("playlist is empty", "playlist does not exist", "no entries in playlist"))
                return "No videos found in this playlist. Paste a link to one video or song.";
            if (http == "429" || Has("too many requests", "rate limit"))
                return "This site is limiting requests. Wait a few minutes before trying again.";
            if (Has("confirm you", "not a bot", "captcha", "cloudflare challenge"))
                return "This site needs a browser check. Try another public link or try again later.";
            if (http == "401" || Has("sign in", "login required", "log in", "members-only", "members only", "requires authentication"))
                return "This link requires sign-in. Choose a video or song that plays without signing in.";
            if (http == "403" || Has("403 forbidden", "access forbidden"))
                return "The site blocked this download. Try a different public link or try again later.";
            if (http is "404" or "410" || Has("404 not found", "video not found", "has been removed", "has been deleted"))
                return "Couldn’t find that video or song. Check the link or copy it again.";
            if (http == "400") return BadLink;
            if (http is "408" or "504" || Has("timed out", "timeout", "winerror 10060"))
                return "The site took too long to respond. Check your connection or try again later.";
            if (http.StartsWith("5", StringComparison.Ordinal))
                return "The site is having trouble. Wait a few minutes and try again.";
            if (Has("getaddrinfo", "resolve host", "resolve hostname", "failed to resolve", "name resolution",
                "no such host", "name or service not known", "winerror 11001"))
                return "Can’t find this site. Check the web address and your internet connection.";
            if (Has("network is unreachable", "network is down", "no route to host", "winerror 10051", "winerror 10050"))
                return "You appear to be offline. Reconnect to the internet and try again.";
            if (Has("certificate verify failed", "certificate_verify_failed", "ssl certificate"))
                return "Couldn’t verify this site’s security certificate. Check the address and PC clock.";
            if (Has("connection refused", "actively refused", "winerror 10061"))
                return "The site refused the connection. Check the address or try again later.";
            if (Has("connection reset", "forcibly closed", "connection aborted", "remote end closed", "winerror 10054"))
                return "The connection dropped. Check your internet connection and try again.";
            if (Has("unable to connect", "failed to connect", "establish a new connection", "connectionerror"))
                return "Couldn’t reach this site. Check your connection or try again later.";
            if (Has("requested format", "no video formats", "no formats found"))
                return "No matching stream is available. Try another format or link.";
            if (Has("unavailable", "not available", "no longer available"))
                return "This video or song is unavailable. Check that it plays publicly or try another.";
            if (Has("unable to extract", "extractor error", "signature solving failed"))
                return "Couldn’t read this site. Update yt-dlp in Settings, then try again.";
            return "Couldn’t read this link. Check that it plays in a browser and try again.";
        }
    }
}
