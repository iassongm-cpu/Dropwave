using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Input;

namespace Dropwave
{
    internal static class Timestamp
    {
        public static void Attach(TextBox box, Action changed)
        {
            box.PreviewTextInput += (_, e) =>
            {
                // A manually typed colon can also advance over the existing one.
                if (e.Text != ":" || box.SelectionLength != 0) return;
                int i = box.CaretIndex;
                if (i < box.Text.Length && box.Text[i] == ':')
                {
                    box.CaretIndex++;
                    e.Handled = true;
                }
                else if (i > 0 && box.Text[i - 1] == ':') e.Handled = true;
            };
            box.PreviewKeyDown += (_, e) =>
            {
                if (box.SelectionLength != 0 || Keyboard.Modifiers != ModifierKeys.None) return;
                int i = box.CaretIndex;
                string text = box.Text;
                if (e.Key == Key.Back && i == text.Length && Regex.IsMatch(text, @"^[0-9]{1,2}:[0-9]{2}:[0-9]?\z"))
                {
                    // Backspace from 01:02:3 returns to the complete 01:02.
                    int separator = text.LastIndexOf(':');
                    box.Select(separator, i - separator);
                    box.SelectedText = "";
                    e.Handled = true;
                }
                else if (e.Key == Key.Back && i > 1 && text[i - 1] == ':')
                {
                    // Skip a separator inside a time, or erase it with the digit at the end.
                    box.Select(i - 2, i == text.Length ? 2 : 1);
                    box.SelectedText = "";
                    e.Handled = true;
                }
                else if (e.Key == Key.Delete && i + 1 < text.Length && text[i] == ':')
                    box.CaretIndex++;
            };

            bool formatting = false;
            box.TextChanged += (_, e) =>
            {
                if (formatting) return;
                // Keep native selection and editing inside the field. Add separators
                // only when extending the time or replacing it (including paste).
                if (e.UndoAction != UndoAction.Undo && e.UndoAction != UndoAction.Redo &&
                    e.Changes.Any(c => c.AddedLength > 0 && c.Offset + c.AddedLength == box.Text.Length))
                {
                    string formatted = Format(box.Text);
                    if (formatted != box.Text)
                    {
                        formatting = true;
                        try
                        {
                            box.SelectAll();
                            box.SelectedText = formatted;
                            box.CaretIndex = formatted.Length;
                        }
                        finally { formatting = false; }
                    }
                }
                changed();
            };
        }

        // A four-digit entry is always minutes and seconds. A fifth digit adds
        // the hours group, so a late duration lookup cannot reinterpret an edit.
        static string Format(string text)
        {
            text = text.Trim();
            // Typing a decimal immediately after two digits means fractional seconds.
            if (Regex.IsMatch(text, @"^[0-9]{2}:?[.,][0-9]{0,3}\z"))
                return "00:" + text.Replace(":", "");
            var match = Regex.Match(text, @"^([0-9]{2})([0-9]{0,4})([.,][0-9]{0,3})?\z");
            if (match.Success)
            {
                string rest = match.Groups[2].Value;
                if (rest.Length > 2) rest = rest.Insert(2, ":");
                return match.Groups[1].Value + ":" + rest + match.Groups[3].Value;
            }
            // The first colon was already added while typing.
            return Regex.Replace(text, @"^([0-9]{1,2}:[0-9]{2})([0-9]{1,2})([.,][0-9]{0,3})?\z", "$1:$2$3");
        }

        // Return a correction for the field, or null for a valid time or blank.
        public static string Read(string text, string name, out double seconds)
        {
            seconds = 0;
            text = text.Trim().Replace(',', '.');
            if (text.Length == 0) return null;
            if (Regex.IsMatch(text, @"^(?:https?://|www\.|youtu\.be/|youtube\.)", RegexOptions.IgnoreCase))
                return "Paste the link below the times. Enter the " + name + " time here, like 01:15.";
            if (Regex.IsMatch(text, @"[^0-9:.]"))
                return "Enter the " + name + " time as 01:15 or 01:02:03. Colons are added for you.";
            if (Regex.IsMatch(text, @"\.[0-9]{4,}\z"))
                return "Use up to three decimal places for the " + name + " time, like 01:15.125.";
            if (Regex.IsMatch(text, @"(?:\A[0-9]{1,3}(?::[0-9]{2})?:[0-9]?|\.)\z"))
                return "Finish the " + name + " time. Use 01:15 or 01:02:03.";
            if (!Regex.IsMatch(text, @"^(?:[0-9]{1,2}|[0-9]{1,2}:[0-9]{2}|[0-9]{1,3}:[0-9]{2}:[0-9]{2})(?:\.[0-9]{1,3})?\z"))
                return "Enter the " + name + " time as 01:15 or 01:02:03.";
            var parts = Array.ConvertAll(text.Split(':'), p => double.Parse(p, CultureInfo.InvariantCulture));
            if (parts.Length >= 2 && parts[parts.Length - 2] > 59)
                return "Use minutes from 00 to 59 in the " + name + " time, like 01:02:03.";
            if (parts[parts.Length - 1] >= 60)
                return "Use seconds from 00 to 59 in the " + name + " time, like 01:30.";
            foreach (double part in parts) seconds = seconds * 60 + part;
            return null;
        }
    }
}
