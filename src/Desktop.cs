using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Dropwave
{
    public sealed class RecentFile
    {
        public string File { get; set; }
        public DateTime When { get; set; }
        public long Bytes { get; set; }
    }

    public sealed class Preferences
    {
        public string Folder { get; set; }
        public string Skin { get; set; } = "Seafoam";
        public string Housing { get; set; } = "Gundam";
        public Dictionary<string,string> Backlights { get; set; } = new Dictionary<string,string>();
        public bool ShowWave { get; set; }
        public bool IsVideo { get; set; }
        public bool KeepHistory { get; set; } = true;
        public bool RevealAfterSaving { get; set; }
        public string Audio { get; set; } = "MP3";
        public string Video { get; set; } = "MP4";
        public Dictionary<string,string> Qualities { get; set; } = new Dictionary<string,string>();
        public List<RecentFile> History { get; set; } = new List<RecentFile>();

        public static string Downloads => Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
            "{374DE290-123F-4565-9164-39C4925E467B}", null) as string
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        public static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Dropwave", "preferences.json");

        public static Preferences Read(string path)
        {
            var value = new Preferences();
            try
            {
                if (File.Exists(path))
                    value = new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(path)) ?? value;
                if (string.IsNullOrWhiteSpace(value.Folder) || !Path.IsPathRooted(value.Folder))
                    value.Folder = Downloads;
                value.History = (value.History ?? new List<RecentFile>())
                    .Where(r => r != null && Desktop.IsMedia(r.File)).Take(30).ToList();
                value.Qualities ??= new Dictionary<string, string>();
                value.Backlights ??= new Dictionary<string, string>();
            }
            catch (Exception) { return new Preferences { Folder = Downloads }; }
            return value;
        }

        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { return false; }
        }
    }

    internal static class Desktop
    {
        static readonly string[] MediaExtensions = {".mp3",".m4a",".wav",".opus",".flac",".mp4",".mkv",".webm"};
        public static bool IsMedia(string file) => !string.IsNullOrWhiteSpace(file)
            && Path.IsPathRooted(file) && MediaExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);

        public static void OpenFile(string file, bool reveal)
        {
            if (!IsMedia(file) || !File.Exists(file))
                throw new FileNotFoundException("This file has been moved or deleted.");
            if (reveal)
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "explorer.exe"), "/select," + Runner.Quote(file)) { UseShellExecute = false });
            else
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }

        public static void OpenFolder(string path)
        {
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("This folder isn’t available. Choose another folder.");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }

        // Use the native Windows Explorer picker (address bar, bookmarks and New folder).
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class FileDialog { }
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
            void SetOptions(uint options); void GetOptions(out uint options);
            void SetDefaultFolder(); void SetFolder(IShellItem item);
            void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel(); void GetResult(out IShellItem item);
        }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(); void GetParent();
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
        [DllImport("shell32", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr bind, ref Guid iid, out IShellItem result);

        public static string ChooseFolder(Window owner, string path)
        {
            var dialog = (IFileDialog)new FileDialog();
            IShellItem current = null, selected = null;
            try
            {
                dialog.GetOptions(out var options);
                dialog.SetOptions(options | 0x20 | 0x40 | 0x800 | 0x02000000);
                dialog.SetTitle("Save downloads to");
                dialog.SetOkButtonLabel("Select folder");
                Guid iid = typeof(IShellItem).GUID;
                if (Directory.Exists(path) && SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out current) >= 0)
                    dialog.SetFolder(current);
                int hr = dialog.Show(new WindowInteropHelper(owner).Handle);
                if (hr == unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(hr);
                dialog.GetResult(out selected);
                selected.GetDisplayName(0x80058000, out string name);
                return name;
            }
            finally
            {
                if (selected != null) Marshal.ReleaseComObject(selected);
                if (current != null) Marshal.ReleaseComObject(current);
                Marshal.ReleaseComObject(dialog);
            }
        }
    }
}
