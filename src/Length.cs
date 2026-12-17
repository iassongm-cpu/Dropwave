using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Dropwave
{
    public sealed partial class MainView
    {
        ComboBox length;
        TextBox clipStart, clipEnd;
        CancellationTokenSource durationLookup;
        Task durationTask = Task.CompletedTask;
        double? sourceDuration;
        bool sourceFound;
        string sourceError;
        bool IsClip => length.SelectedIndex == 1;

        void SetupLength()
        {
            length = Get<ComboBox>("Length");
            clipStart = Get<TextBox>("ClipStart");
            clipEnd = Get<TextBox>("ClipEnd");
            length.ItemsSource = new[] { "Full length", "Custom clip" };
            length.SelectedIndex = 0;
            length.IsEnabled = true;
            length.ToolTip = "Choose the full item or set clip times on the display.";
            Window.Closed += (_, __) => CancelDurationLookup();
            length.SelectionChanged += (_, __) => Reset();
            length.DropDownClosed += (_, __) =>
            {
                if (!IsClip) return;
                // Wait for the popup to release keyboard focus.
                Window.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (!clipStart.IsVisible || !clipStart.IsEnabled) return;
                    clipStart.Focus();
                    clipStart.SelectAll();
                }));
            };
            Timestamp.Attach(clipStart, Reset);
            Timestamp.Attach(clipEnd, Reset);
            DataObject.AddPastingHandler(clipStart, PasteFromTime);
            DataObject.AddPastingHandler(clipEnd, PasteFromTime);
        }

        void PasteFromTime(object sender, DataObjectPastingEventArgs e)
        {
            if (!(e.DataObject.GetData(DataFormats.UnicodeText) is string text)) return;
            // Pasting a URL after setting times is a common shortcut. Leave ordinary
            // timestamp pastes, including fractional seconds, to the native editor.
            if (!System.Text.RegularExpressions.Regex.IsMatch(text.Trim(),
                @"^(?:https?://|(?:www\.)?[\w-]+(?:\.[\w-]+)*\.[a-zA-Z]{2,}/)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                return;
            e.CancelCommand();
            Fill(text);
        }

        // Only the hints belong to a particular URL. The user's edits are
        // independent of the link, even if the lookup completes mid-keystroke.
        void SetSourceDuration(double? seconds)
        {
            sourceDuration = seconds.HasValue ? Math.Round(seconds.Value, 3) : null;
            clipStart.Tag = sourceDuration >= 3600 ? "00:00:00" : "00:00";
            clipEnd.Tag = sourceDuration.HasValue ? ClockTime(sourceDuration.Value) : "--:--";
        }

        void SourceChanged()
        {
            CancelDurationLookup();
            sourceFound = false;
            sourceError = null;
            SetSourceDuration(null);
            string url;
            try { url = CleanLink(link.Text); }
            catch (ArgumentException) { return; }
            durationTask = LookupDuration(url);
        }

        void CancelDurationLookup()
        {
            var pending = durationLookup;
            durationLookup = null;
            pending?.Cancel();
        }

        async Task LookupDuration(string url)
        {
            using var lookup = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            durationLookup = lookup;
            if (activeState == "Download") SetDisplay(activeState);
            try
            {
                // Avoid launching a separate process for each keystroke.
                await Task.Delay(400, lookup.Token);
                var result = await MediaEngine.DurationAsync(url, lookup.Token);
                lookup.Token.ThrowIfCancellationRequested();
                if (durationLookup != lookup) return;
                sourceFound = result.Found;
                sourceError = result.Error;
                SetSourceDuration(result.Seconds);
            }
            catch (OperationCanceledException)
            {
                if (durationLookup == lookup)
                    sourceError = "The site took too long to respond. Check your connection and try again.";
            }
            catch (Exception)
            {
                if (durationLookup == lookup)
                    sourceError = "Couldn’t read the link. Check that it opens in your browser and try again.";
            }
            finally
            {
                if (durationLookup == lookup)
                {
                    durationLookup = null;
                    if (activeState == "Download") SetDisplay(activeState);
                    UpdateLength();
                    OnLinkChecked();
                }
            }
        }

        void ClearClip()
        {
            length.SelectedIndex = 0;
            clipStart.Clear();
            clipEnd.Clear();
        }

        void UpdateLength()
        {
            bool edit = IsClip && InMain && activeState != "Busy";
            if (IsRonin) ArrangeClip(edit);
            Show("ClipPanel", edit);
            Show("Meter", !edit && !IsRonin);
            bool valid = ReadClip(false, out double start, out double? end);
            bool trim = IsClip && (!valid || start > 0 || end.HasValue);
            string action = "Download " + format.SelectedItem + (trim ? " clip" : "");
            Label("DownloadText").Text = action.ToUpperInvariant();
            AutomationProperties.SetName(Button("Download"), action);
            var duration = Label("ClipDuration");
            duration.Text = "";
            if (IsClip && valid)
            {
                double? stop = end ?? sourceDuration;
                if (stop > start) duration.Text = ClockTime(stop.Value - start);
                else if (!stop.HasValue && start > 0) duration.Text = "To end";
            }
        }

        static string ClockTime(double seconds)
        {
            long ms = (long)Math.Round(seconds * 1000);
            string prefix = ms >= 3600000 ? (ms / 3600000).ToString("00") + ":" : "";
            string fraction = ms % 1000 == 0 ? "" : "." + (ms % 1000).ToString("000").TrimEnd('0');
            return $"{prefix}{ms / 60000 % 60:00}:{ms / 1000 % 60:00}{fraction}";
        }

        bool ReadClip(bool explain, out double start, out double? end)
        {
            start = 0;
            end = null;
            if (!IsClip) return true;

            bool Invalid(TextBox field, string message)
            {
                if (explain)
                {
                    Error(message, field == clipStart ? "CHECK START TIME" : "CHECK END TIME");
                    field.Focus();
                    field.SelectAll();
                }
                return false;
            }
            string issue = Timestamp.Read(clipStart.Text, "start", out start);
            if (issue != null) return Invalid(clipStart, issue);
            if (start >= sourceDuration)
                return Invalid(clipStart, $"Choose a start time before {clipEnd.Tag}, the end of this file.");
            issue = Timestamp.Read(clipEnd.Text, "end", out double stop);
            if (issue != null) return Invalid(clipEnd, issue);
            if (!string.IsNullOrWhiteSpace(clipEnd.Text))
            {
                if (stop <= start)
                    return Invalid(clipEnd, $"Choose an end time later than {ClockTime(start)}, the start of your clip.");
                if (stop > sourceDuration)
                    return Invalid(clipEnd, $"This file ends at {clipEnd.Tag}. Enter an earlier end time or leave it blank.");
                end = stop;
            }
            return true;
        }
    }
}
