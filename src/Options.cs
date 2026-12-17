using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Controls;

namespace Dropwave
{
    public sealed partial class MainView
    {
        CancellationTokenSource engineUpdate;
        bool checking => engineUpdate != null;

        void SetupOptions()
        {
            Button("Settings").Click += (_, __) => Page("Options");
            var remember = Get<CheckBox>("Remember");
            var reveal = Get<CheckBox>("AutoReveal");
            remember.IsChecked = prefs.KeepHistory;
            reveal.IsChecked = prefs.RevealAfterSaving;
            remember.Click += (_, __) => { prefs.KeepHistory = remember.IsChecked == true; prefs.Save(prefsPath); };
            reveal.Click += (_, __) => { prefs.RevealAfterSaving = reveal.IsChecked == true; prefs.Save(prefsPath); };
            Button("Update").Click += async (_, __) => await UpdateEngine();
            ReadVersion();
        }

        void ReadVersion()
        {
            string version = File.Exists(Tools.YtDlp) ? FileVersionInfo.GetVersionInfo(Tools.YtDlp).FileVersion : null;
            Label("EngineVersion").Text = "yt-dlp  " + (version ?? "unavailable");
            if (!string.Equals(Tools.YtDlp, Path.Combine(Tools.DirectoryPath, "yt-dlp.exe"), StringComparison.OrdinalIgnoreCase))
            {
                Button("Update").IsEnabled = false;
                Label("UpdateNotice").Text = "Updates are available only for the copy of yt-dlp in Dropwave’s tools folder.";
            }
        }

        async Task UpdateEngine()
        {
            if (checking) { engineUpdate.Cancel(); return; }
            using var cancel = new CancellationTokenSource();
            engineUpdate = cancel;
            Button("Update").Content = "Cancel";
            Button("History").IsEnabled = false;
            Button("Skins").IsEnabled = false;
            Button("Colours").IsEnabled = false;
            var info = Label("UpdateNotice");
            info.Foreground = Brush("Muted");
            try
            {
                bool changed = await Updater.InstallAsync(Tools.YtDlp, message => info.Text = message, cancel.Token);
                ReadVersion();
                info.Foreground = Brush("Mint");
                info.Text = changed ? "Updated yt-dlp. You can download again now." : "You already have the latest stable version.";
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            { info.Text = "Update cancelled."; }
            catch (Exception)
            {
                info.Foreground = Brush("Danger");
                info.Text = "Couldn’t finish the update. Your current copy is still installed. Try again later.";
            }
            finally
            {
                Button("History").IsEnabled = true;
                Button("Skins").IsEnabled = true;
                Button("Colours").IsEnabled = true;
                Button("Update").Content = "Update yt-dlp";
                engineUpdate = null;
                if (closeAfterStopping) Window.Close();
            }
        }
    }

    // Only update the app's bundled yt-dlp, on demand. Pin the binary to
    // the stable release metadata and verify it before replacing the old file.
    internal static class Updater
    {
        sealed class Release
        {
            public string tag_name { get; set; }
            public Asset[] assets { get; set; }
        }
        sealed class Asset
        {
            public string name { get; set; }
            public string digest { get; set; }
        }

        static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return "sha256:" + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        internal static async Task<bool> InstallAsync(string target, Action<string> report, CancellationToken token)
        {
            report("Checking GitHub for the latest stable release…");
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(75), MaxResponseContentBufferSize = 80 * 1024 * 1024 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Dropwave/1.0");
            using var resp = await client.GetAsync("https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest", token);
            resp.EnsureSuccessStatusCode();
            var release = new JavaScriptSerializer().Deserialize<Release>(await resp.Content.ReadAsStringAsync());
            string tag = release.tag_name;
            string expected = release.assets.Single(a => a.name == "yt-dlp.exe").digest;
            if (expected == null || !Regex.IsMatch(expected, @"^sha256:[a-f0-9]{64}\z")
                || !Regex.IsMatch(tag, @"^\d{4}\.\d{2}\.\d{2}(\.\d+)?\z")) throw new InvalidDataException();

            var current = FileVersionInfo.GetVersionInfo(target);
            if (Version.TryParse(current.FileVersion, out var installed) && installed > Version.Parse(tag))
                return false;
            if (expected == await Task.Run(() => Hash(File.ReadAllBytes(target)), token)) return false;

            report("Downloading yt-dlp " + tag + "…");
            using var download = await client.GetAsync(
                "https://github.com/yt-dlp/yt-dlp/releases/download/" + tag + "/yt-dlp.exe", token);
            download.EnsureSuccessStatusCode();
            var data = await download.Content.ReadAsByteArrayAsync();
            report("Verifying the download…");
            string temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await Task.Run(() =>
            {
                try
                {
                    if (Hash(data) != expected) throw new InvalidDataException();
                    File.WriteAllBytes(temp, data);
                    token.ThrowIfCancellationRequested();
                    File.Replace(temp, target, null);
                }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }, token);
            return true;
        }
    }
}
