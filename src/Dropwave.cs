using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using Path = System.IO.Path;

[assembly: AssemblyTitle("Dropwave")]
[assembly: AssemblyProduct("Dropwave")]
[assembly: AssemblyDescription("Audio and video downloader")]
[assembly: AssemblyVersion("1.6.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace Dropwave
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                var app = new Application();
                var view = new MainView(Preferences.DefaultPath);
                if (args.Contains("--soft-club") || args.Contains("--gundam")) view.OpenSoftClub();
                app.Run(view.Window);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Dropwave couldn’t open.\n\n" + ex.GetBaseException().Message, "Dropwave", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public sealed partial class MainView
    {
        public Window Window { get; }
        readonly Preferences prefs;
        readonly string prefsPath;
        readonly TextBox link;
        readonly ComboBox format, quality;
        CancellationTokenSource job;
        bool closeAfterStopping, updating;
        string savedFile;
        readonly string[] audio = { "MP3", "M4A", "WAV", "FLAC", "Opus" };
        readonly string[] video = { "MP4", "MKV", "WebM" };
        static readonly string[] resolutions = { "Best", "2160p", "1440p", "1080p", "720p", "480p", "360p" };
        static readonly string[] bitrates = { "320 kbps", "256 kbps", "192 kbps", "128 kbps" };

        static object Load(string name)
        {
            using var stream = typeof(MainView).Assembly.GetManifestResourceStream(name);
            return XamlReader.Load(stream);
        }
        T Get<T>(string name) where T : class => (T)Window.FindName(name);
        FrameworkElement Element(string name) => Get<FrameworkElement>(name);
        TextBlock Label(string name) => Get<TextBlock>(name);
        Button Button(string name) => Get<Button>(name);
        RadioButton Radio(string name) => Get<RadioButton>(name);
        Brush Brush(string name) => (Brush)Window.FindResource(name);
        void Show(string name, bool on) => Element(name).Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        bool InHistory => Element("Recents").Visibility == Visibility.Visible;

        public MainView(string preferencesPath)
        {
            prefsPath = preferencesPath;
            prefs = Preferences.Read(prefsPath);
            Application.Current.Resources = (ResourceDictionary)Load("Styles.xaml");
            SetPalette(prefs.Skin);
            Window = (Window)Load("Main.xaml");
            Window.TaskbarItemInfo = new TaskbarItemInfo();
            SetupDeck();
            Window.Closing += OnClosing;
            Window.PreviewKeyDown += Keys;

            link = Get<TextBox>("Link");
            format = Get<ComboBox>("Format");
            quality = Get<ComboBox>("Quality");
            SetupLength();
            link.TextChanged += (_, __) =>
            {
                bool empty = link.Text.Length == 0;
                SourceChanged();
                Show("Hint", empty);
                Show("Paste", empty);
                Show("Clear", !empty);
                Reset();
            };
            link.PreviewDragOver += (_, e) =>
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.UnicodeText) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            link.PreviewDrop += (_, e) =>
            {
                if (e.Data.GetData(DataFormats.UnicodeText) is string text) Fill(text);
                e.Handled = true;
            };
            Button("Paste").Click += (_, __) => Paste();
            Button("Clear").Click += (_, __) => { link.Clear(); link.Focus(); };
            Button("Minimize").Click += (_, __) => Window.WindowState = WindowState.Minimized;
            Button("Close").Click += (_, __) => Window.Close();
            Button("History").Click += (_, __) => Page(InMain ? "Recents" : "Form");
            SetupOptions();
            Button("Forget").Click += (_, __) => Forget();
            Button("Choose").Click += (_, __) => Choose();
            Button("OpenFolder").Click += (_, __) => TryOpen(() => Desktop.OpenFolder(prefs.Folder));
            Button("Download").Click += async (_, __) => await StartAsync();
            Button("Retry").Click += async (_, __) =>
            {
                if (recheckLink) { SourceChanged(); Reset(); }
                else await StartAsync();
            };
            Button("Cancel").Click += (_, __) => Stop();
            Button("Another").Click += (_, __) => NewLink();
            Button("Reveal").Click += (_, __) => TryOpen(() => Desktop.OpenFile(savedFile, true));
            Button("PlayFile").Click += (_, __) => TryOpen(() => Desktop.OpenFile(savedFile, false));

            Radio(prefs.IsVideo ? "Video" : "Audio").IsChecked = true;
            Radio("Audio").Checked += (_, __) => SelectMode(false);
            Radio("Video").Checked += (_, __) => SelectMode(true);
            format.SelectionChanged += (_, __) =>
            {
                if (updating || format.SelectedIndex < 0) return;
                if (prefs.IsVideo) prefs.Video = (string)format.SelectedItem;
                else prefs.Audio = (string)format.SelectedItem;
                SetQuality();
            };
            quality.SelectionChanged += (_, __) =>
            {
                if (updating || quality.SelectedIndex < 0) return;
                prefs.Qualities[(string)format.SelectedItem] = CurrentQuality();
                Reset();
            };
            SelectMode(prefs.IsVideo);
            SetFolder();
        }

        void SelectMode(bool isVideo)
        {
            prefs.IsVideo = isVideo;
            Show("SoftVideo", isVideo);
            UpdatePocketKeys();
            updating = true;
            var values = isVideo ? video : audio;
            string selected = isVideo ? prefs.Video : prefs.Audio;
            format.ItemsSource = values;
            format.SelectedItem = values.Contains(selected) ? selected : values[0];
            SetQuality();
        }

        void SetQuality()
        {
            updating = true;
            string ext = (string)format.SelectedItem;
            bool lossless = ext == "WAV" || ext == "FLAC";
            var options = prefs.IsVideo ? resolutions : lossless ? new[] { "Best" } : bitrates;
            var labels = prefs.IsVideo
                ? options.Select(v => v == "Best" ? "Best available" : v == "2160p" ? "Up to 4K" : "Up to " + v).ToArray()
                : lossless ? new[] { "Lossless" } : options;
            prefs.Qualities.TryGetValue(ext, out var choice);
            if (!options.Contains(choice)) choice = ext == "Opus" ? "192 kbps" : ext == "M4A" ? "256 kbps" : options[0];
            quality.ItemsSource = labels;
            quality.SelectedIndex = Array.IndexOf(options, choice);
            quality.IsEnabled = !lossless;
            quality.ToolTip = prefs.IsVideo ? "Use the best available resolution up to the selected limit."
                : lossless ? "Keeps the decoded audio. Quality depends on the source."
                : "Output bitrate. The source limits the sound quality.";
            updating = false;
            Reset();
        }

        string CurrentQuality() => prefs.IsVideo ? resolutions[quality.SelectedIndex]
            : (string)format.SelectedItem is "WAV" or "FLAC" ? "Best" : bitrates[quality.SelectedIndex];

        void SetFolder()
        {
            string path = prefs.Folder;
            if (IsWide && path.Length > 21)
            {
                // Show the destination, rather than a cut-off user profile path.
                string folder = Path.GetFileName(path.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(folder)) path = folder;
            }
            Label("Location").Text = path;
            Button("OpenFolder").ToolTip = "Open " + prefs.Folder;
        }

        void Choose()
        {
            try
            {
                string path = Desktop.ChooseFolder(Window, prefs.Folder);
                if (path == null) return;
                prefs.Folder = path;
                SetFolder();
                Reset();
                prefs.Save(prefsPath);
            }
            catch (Exception) { Error("Couldn’t open the folder picker. Try again."); }
        }

        void Paste()
        {
            try
            {
                var text = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(text)) Error("Copy a media link first, then click Paste.");
                else Fill(text);
            }
            catch (Exception) { Error("Can’t read the clipboard right now. Paste the link with Ctrl+V."); }
        }

        void Fill(string text)
        {
            link.Text = text.Trim();
            link.Focus();
            link.SelectAll();
        }

        void NewLink()
        {
            if (!InMain) Page("Form");
            link.Clear();
            ClearClip();
            Reset();
            link.Focus();
        }

        void State(string active)
        {
            foreach (var name in new[] { "Download", "Busy", "Result", "Error" }) Show(name, name == active);
            bool busy = active == "Busy";
            Element("Inputs").IsEnabled = !busy;
            Element("Inputs").Opacity = busy ? .84 : 1;
            Button("History").IsEnabled = !busy;
            Button("Settings").IsEnabled = !busy;
            Button("Skins").IsEnabled = !busy && !checking;
            Button("Colours").IsEnabled = !busy && !checking;
            SetDisplay(active);
            UpdateLength();
            if (!busy)
            {
                Element("Bar").BeginAnimation(FrameworkElement.MarginProperty, null);
                Window.TaskbarItemInfo.ProgressState = TaskbarItemProgressState.None;
            }
        }

        void Reset()
        {
            if (job == null) State("Download");
        }

        bool recheckLink;
        string errorTitle;

        void OnLinkChecked()
        {
            // A background result must never steal focus or replace a more recent
            // time validation error, finished download or active progress display.
            if (activeState == "Download" && sourceError != null && job == null)
                Error(sourceError, "CHECK LINK", true);
        }

        void Error(string message, string title = "CHECK INPUT", bool recheck = false)
        {
            errorTitle = title;
            recheckLink = recheck;
            Button("Retry").Content = recheck ? "Recheck" : "Try again";
            Label("Message").Text = message;
            Label("Message").ToolTip = message;
            State("Error");
        }

        static string CleanLink(string text)
        {
            text = text.Trim();
            if (text.Length == 0)
                throw new ArgumentException("Paste a link to the video or song you want to download.");
            if (!text.Contains("://") && text.Split('/')[0].Contains("."))
                text = "https://" + text;
            if (text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) ||
                !Uri.TryCreate(text, UriKind.Absolute, out var uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https") || uri.Host.Length == 0 ||
                (uri.HostNameType == UriHostNameType.Dns && !uri.Host.Contains(".") && uri.Host != "localhost") ||
                uri.UserInfo.Length != 0)
                throw new ArgumentException("That doesn’t look like a web link. Copy the full address from your browser.");
            var host = uri.Host.ToLowerInvariant();
            if (host == "youtube.com" || host.EndsWith(".youtube.com") ||
                host == "youtu.be" || host == "www.youtu.be")
            {
                string path = uri.AbsolutePath.TrimEnd('/');
                if (path == "/playlist")
                    throw new ArgumentException("That’s a playlist. Open one video and paste its link instead.");
                if (path == "" || path.StartsWith("/@") || path.StartsWith("/channel/") || path == "/results")
                    throw new ArgumentException("Open a video on YouTube, then copy its link from Share.");
                if (path == "/watch" && !System.Text.RegularExpressions.Regex.IsMatch(uri.Query, @"[?&]v=[\w-]{11}(?:&|$)"))
                    throw new ArgumentException("This YouTube link looks incomplete. Copy it again from Share.");
            }
            return text;
        }

        async Task StartAsync()
        {
            if (job != null || !InMain) return;
            if (!ReadClip(true, out double start, out double? end)) return;
            string url;
            try { url = CleanLink(link.Text); Tools.Check(); }
            catch (ArgumentException ex) { Error(ex.Message, "CHECK LINK"); link.Focus(); link.SelectAll(); return; }
            catch (FileNotFoundException) { Error("A download tool is missing. Restore the tools folder beside Dropwave.exe.", "MISSING TOOL"); return; }
            string ext = (string)format.SelectedItem, value = CurrentQuality();
            // If the user presses Download immediately, validate the clip against
            // the in-flight duration before transferring a potentially large file.
            bool validatePending = durationLookup != null && (start > 0 || end.HasValue);
            bool interruptedLookup = durationLookup != null && !validatePending;
            if (interruptedLookup) CancelDurationLookup();
            prefs.Save(prefsPath);
            var current = job = new CancellationTokenSource();
            Button("Cancel").IsEnabled = true;
            State("Busy");
            Progress("Reading link", -1, "");
            try
            {
                if (validatePending)
                {
                    await durationTask;
                    current.Token.ThrowIfCancellationRequested();
                    if (sourceError != null) { Error(sourceError, "CHECK LINK"); return; }
                    if (!ReadClip(true, out start, out end)) return;
                }
                string path = await MediaEngine.DownloadAsync(url, prefs.Folder, ext, value,
                    (stage, part, info) => Window.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (job == current && !current.IsCancellationRequested) Progress(stage, part, info);
                    })), current.Token, start, end);
                savedFile = path;
                var entry = new RecentFile { File = path, When = DateTime.UtcNow };
                try { entry.Bytes = new FileInfo(path).Length; } catch (IOException) { }
                if (prefs.KeepHistory)
                {
                    prefs.History.RemoveAll(e => e.File == path);
                    prefs.History.Insert(0, entry);
                    if (prefs.History.Count > 30) prefs.History.RemoveAt(30);
                }
                bool remembered = prefs.Save(prefsPath);
                Label("Saved").Text = remembered ? "Saved  ·  " + Size(entry.Bytes) : "Saved  ·  History unavailable";
                Label("Filename").Text = Path.GetFileName(path);
                Label("Filename").ToolTip = path;
                State("Result");
                link.Focus();
                link.SelectAll();
                if (prefs.RevealAfterSaving && !closeAfterStopping) TryOpen(() => Desktop.OpenFile(path, true));
            }
            catch (OperationCanceledException) { State("Download"); }
            catch (Exception ex)
            {
                if (current.IsCancellationRequested) State("Download");
                else if (ex is IOException) Error(ex.Message, "CAN’T SAVE FILE");
                else if (ex is InvalidOperationException || ex is ArgumentException)
                    Error(ex.Message, "DOWNLOAD FAILED");
                else Error("The download stopped unexpectedly. Please try again.", "DOWNLOAD FAILED");
            }
            finally
            {
                job = null;
                current.Dispose();
                if (closeAfterStopping) Window.Close();
                else if (interruptedLookup || (validatePending && !sourceFound && sourceError == null))
                    durationTask = LookupDuration(url);
            }
        }

        void Progress(string stage, double fraction, string detail)
        {
            Label("DisplayStatus").Text = stage.ToUpperInvariant();
            Label("Stage").Text = stage;
            Label("Detail").Text = string.IsNullOrEmpty(detail)
                ? (stage == "Reading link" ? "Looking for available streams…" : "Working on your " + format.SelectedItem + " file…") : detail;
            bool unknown = fraction < 0 || double.IsNaN(fraction);
            var bar = Element("Bar");
            var track = Element("Track");
            double width = track.ActualWidth > 1 ? track.ActualWidth : 374;
            bar.BeginAnimation(FrameworkElement.MarginProperty, null);
            bar.Width = width * (unknown ? .24 : Math.Min(fraction, 1));
            Label("Percent").Text = unknown ? "" : Math.Floor(fraction * 100) + "%";
            Window.TaskbarItemInfo.ProgressState = unknown ? TaskbarItemProgressState.Indeterminate : TaskbarItemProgressState.Normal;
            if (!unknown) Window.TaskbarItemInfo.ProgressValue = Math.Min(1, fraction);
            if (unknown && SystemParameters.ClientAreaAnimation)
                bar.BeginAnimation(FrameworkElement.MarginProperty, new ThicknessAnimation(
                    new Thickness(0), new Thickness(width * .76, 0, 0, 0), TimeSpan.FromSeconds(1))
                { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, AccelerationRatio = .3, DecelerationRatio = .3 });
        }

        void Stop()
        {
            if (job == null || job.IsCancellationRequested) return;
            Button("Cancel").IsEnabled = false;
            Progress("Cancelling…", -1, "Removing temporary files…");
            job.Cancel();
            CancelDurationLookup();
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (checking)
            {
                e.Cancel = true;
                closeAfterStopping = true;
                engineUpdate.Cancel();
                return;
            }
            if (job == null) { prefs.Save(prefsPath); return; }
            e.Cancel = true;
            if (closeAfterStopping) return;
            if (!job.IsCancellationRequested && MessageBox.Show(Window, "Cancel the current download and close Dropwave?",
                "Download in progress", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            if (job == null) { e.Cancel = false; return; }
            closeAfterStopping = true;
            Stop();
        }

        async void Keys(object sender, KeyEventArgs e)
        {
            if (IsWide && DockKey(e)) { e.Handled = true; return; }
            if (format.IsDropDownOpen || quality.IsDropDownOpen || length.IsDropDownOpen) return;
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            if (checking || job != null) return;
            if (e.Key == Key.Escape && !InMain) Page("Form");
            else if (ctrl && e.Key == Key.B) Page(Element("ColourMenu").IsVisible ? "Form" : "ColourMenu");
            else if (e.Key == Key.Enter && Element("Hex").IsKeyboardFocused) ApplyHex();
            else if (ctrl && e.Key == Key.K) Page(Element("Gallery").IsVisible ? "Form" : "Gallery");
            else if (ctrl && e.Key == Key.H) Page(InHistory ? "Form" : "Recents");
            else if (ctrl && e.Key == Key.OemComma) Page(Element("Options").IsVisible ? "Form" : "Options");
            else if (ctrl && e.Key == Key.N) NewLink();
            else if (ctrl && e.Key == Key.L) { if (!InMain) Page("Form"); link.Focus(); link.SelectAll(); }
            else if (ctrl && e.Key == Key.V && InMain && !(Keyboard.FocusedElement is TextBox)) Paste();
            else if (e.Key == Key.Enter && clipStart.IsKeyboardFocused) { clipEnd.Focus(); clipEnd.SelectAll(); }
            else if (e.Key == Key.Enter && InMain && !(Keyboard.FocusedElement is Button))
            {
                e.Handled = true;
                if (Element("Result").IsVisible) NewLink();
                else await StartAsync();
                return;
            }
            else return;
            e.Handled = true;
        }

        void TryOpen(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                string message = ex is IOException ? ex.Message : "Windows couldn’t open this item. Check the folder or your default media player.";
                MessageBox.Show(Window, message, "Dropwave", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        static string Size(long bytes) => bytes < 1000000 ? $"{bytes/1000d:0.#} KB"
            : bytes < 1000000000 ? $"{bytes/1000000d:0.#} MB" : $"{bytes/1000000000d:0.##} GB";

        bool InMain => Element("Form").Visibility == Visibility.Visible;

        void Page(string page)
        {
            if (IsWide && page == "ColourMenu") { ToggleLights(); return; }
            CloseLights();
            bool open = page != "Form";
            Show("Recents", page == "Recents");
            Show("Options", page == "Options");
            Show("Gallery", page == "Gallery");
            Show("ColourMenu", page == "ColourMenu");
            if (page == "ColourMenu") OpenColours();
            if (page == "Gallery") ShowGallery();
            Show("Settings", !open);
            Show("Form", !open);
            UpdateLength();
            Show("PageTitle", open);
            Label("PageTitle").Text = InHistory ? "Recent downloads" : page == "Gallery" ? "Choose a skin" :
                page == "ColourMenu" ? "Backlight colour" : "Settings";
            Label("HistoryText").Text = open ? "BACK" : "HISTORY";
            ArrangeMenu(open);
            Button("History").ToolTip = open ? "Back (Esc)" : "Recent downloads (Ctrl+H)";
            AutomationProperties.SetName(Button("History"), Label("HistoryText").Text);
            Get<System.Windows.Shapes.Path>("HistoryShape").Data = open ? Geometry.Parse("M17,10 H3 M9,4 L3,10 9,16")
                : (Geometry)Window.FindResource("Clock");
            if (InHistory) RenderHistory();
        }

        void Forget()
        {
            if (MessageBox.Show(Window, "Clear the download history? Your files will stay where you saved them.",
                "Dropwave", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            prefs.History.Clear();
            if (!prefs.Save(prefsPath))
                MessageBox.Show(Window, "Couldn’t save changes to your download history.", "Dropwave");
            RenderHistory();
        }

        void RenderHistory()
        {
            var list = Get<StackPanel>("Items");
            Label("HistoryCount").Text = prefs.History.Count == 0 && !IsWide ? "" : prefs.History.Count == 1 ? "01 FILE" : prefs.History.Count.ToString("D2") + " FILES";
            list.Children.Clear();
            Show("Empty", prefs.History.Count == 0);
            Show("Forget", prefs.History.Count > 0);
            foreach (var item in prefs.History)
            {
                string file = item.File;
                var row = new DockPanel { Margin = new Thickness(0, 9, 8, 9) };
                var line = new Border { BorderBrush = Brush("Subtle"), BorderThickness = new Thickness(0,0,0,1), Child = row };
                list.Children.Add(line);
                foreach (bool folder in new[] { true, false })
                {
                    string action = folder ? "Show in folder" : "Open file";
                    var button = new Button
                    {
                        Style = (Style)Window.FindResource("Small"), Width = 38, Padding = new Thickness(0),
                        Margin = new Thickness(6,0,0,0), ToolTip = action,
                        Content = new System.Windows.Shapes.Path
                        {
                            Data = (Geometry)Window.FindResource(folder ? "FolderIcon" : "Play"),
                            Style = (Style)Window.FindResource("Icon")
                        }
                    };
                    AutomationProperties.SetName(button, action + " " + Path.GetFileName(file));
                    button.Click += (_, __) => TryOpen(() => Desktop.OpenFile(file, folder));
                    DockPanel.SetDock(button, Dock.Right);
                    row.Children.Add(button);
                }
                var details = new StackPanel { ToolTip = file, Margin = new Thickness(0,0,8,0) };
                details.Children.Add(new TextBlock { Text = Path.GetFileName(file), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                details.Children.Add(new TextBlock {
                    Text = Size(item.Bytes) + "   ·   " + item.When.ToLocalTime().ToString("d MMM yyyy, HH:mm"),
                    Margin = new Thickness(0,4,0,0), FontSize = IsWide ? 11 : 13, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brush("Muted") });
                row.Children.Add(details);
            }
        }
    }
}
