using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FokusZeit
{
    public class TrackedApp : INotifyPropertyChanged
    {
        string _name = ""; bool _selected; bool _closed;
        public string Name { get => _name; set { _name = value; Raise(nameof(Name)); } }
        public string ExePath { get; set; } = "";
        public ImageSource? Icon { get; set; }
        public int Pid { get; set; }
        public bool Selected { get => _selected; set { _selected = value; Raise(nameof(Selected)); } }
        public bool Closed { get => _closed; set { _closed = value; Raise(nameof(Closed)); } }

        public event PropertyChangedEventHandler? PropertyChanged;
        void Raise(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    }

    static class AppStore
    {
        static readonly HashSet<string> BlockedNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "dllhost", "svchost", "runtimebroker", "searchui", "shellexperiencehost",
            "startmenuexperiencehost", "textinputhost", "searchhost", "searchindexer",
            "widgets", "widgetservice", "widgetsystem", "phoneexperiencehost", "lockapp",
            "taskhostw", "ctfmon", "focusedtime", "microsoft.cpy", "applicationframehost",
            "microsoftstartfeedprovider", "msedgewebview2aux", "widgetservice",
            "windowsinternal.composableshell.experiences.textinput.inputapp", "fontdrvhost",
            "logonui", "useroobebroker", "generalfixupsbroker", "packagedserver", "widgetboard"
        };

        public static List<TrackedApp> ScanRunning()
        {
            int self = Environment.ProcessId;
            var result = new Dictionary<string, TrackedApp>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (p.Id == self) continue;
                    string name = p.ProcessName.ToLowerInvariant();
                    if (BlockedNames.Contains(name) || name.StartsWith("wfcs") || name.StartsWith("windows"))
                        continue;
                    if (name.EndsWith(".service") || name.EndsWith("_service")) continue; // Hintergrunddienste
                    if (name == "fokuszeit") continue;

                    string path;
                    try { path = p.MainModule?.FileName ?? ""; } catch { continue; }
                    if (string.IsNullOrEmpty(path)) continue;
                    // Shell-interne SystemApps-Hosts überspringen
                    if (path.StartsWith(@"C:\Windows\SystemApps\", StringComparison.OrdinalIgnoreCase))
                        continue;

                    bool hasWindow = p.MainWindowHandle != IntPtr.Zero &&
                                     !string.IsNullOrWhiteSpace(p.MainWindowTitle);

                    // Tray-/Hintergrund-Apps: nur wenn Hauptmodul unter Programm-Verzeichnissen
                    if (!hasWindow && name != "msedgewebview2")
                    {
                        if (!IsAppPath(path)) continue;
                    }
                    if (!hasWindow && name == "msedgewebview2") continue;

                    // msedgewebview2 (Teams/Outlook/OneNote-WebView2-Fenster): Titel als Namen
                    string display;
                    if (name == "msedgewebview2" && hasWindow)
                        display = CleanTitle(p.MainWindowTitle);
                    else
                        display = FriendlyName(p, path);

                    if (result.TryGetValue(path, out var ex))
                    {
                        if (hasWindow && ex.Pid == 0) { ex.Pid = p.Id; ex.Name = display; }
                        continue;
                    }

                    result[path] = new TrackedApp
                    {
                        Name = display,
                        ExePath = path,
                        Pid = hasWindow ? p.Id : 0,
                        Icon = LoadIcon(path)
                    };
                }
                catch { }
                finally { p.Dispose(); }
            }

            // Duplikate nach Anzeigename mergen (z. B. WebView2-Host + echte App):
            // echte exe mit Fenster schlägt generischen Host.
            var byName = new Dictionary<string, TrackedApp>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in result.Values)
            {
                if (!byName.TryGetValue(a.Name, out var cur)) { byName[a.Name] = a; continue; }
                bool curHost = Path.GetFileNameWithoutExtension(cur.ExePath)
                                   .Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);
                bool newHost = Path.GetFileNameWithoutExtension(a.ExePath)
                                   .Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);
                bool better = (a.Pid != 0 && cur.Pid == 0) || (curHost && !newHost);
                if (better) byName[a.Name] = a;
            }

            return byName.Values
                .OrderByDescending(a => a.Pid != 0)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        static string CleanTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "Unbekannt";
            title = title.Trim();
            return title.Length > 26 ? title[..26] + "…" : title;
        }

        static string FriendlyName(System.Diagnostics.Process p, string path)
        {
            try
            {
                var vi = p.MainModule!.FileVersionInfo;
                string prod = vi.ProductName?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(prod) && prod.Length <= 26)
                    return prod;
            }
            catch { }
            string baseName = Path.GetFileNameWithoutExtension(path);
            return baseName.Length > 26 ? baseName[..26] + "…" : baseName;
        }

        static bool IsAppPath(string path)
        {
            foreach (var var in new[] { "ProgramFiles", "ProgramW6432", "ProgramFiles(x86)", "LOCALAPPDATA" })
            {
                string? dir = Environment.GetEnvironmentVariable(var);
                if (!string.IsNullOrEmpty(dir) &&
                    path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static ImageSource? LoadIcon(string path)
        {
            try
            {
                using var ico = Icon.ExtractAssociatedIcon(path);
                if (ico == null) return null;
                var src = Imaging.CreateBitmapSourceFromHIcon(
                    ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                var scaled = new TransformedBitmap(src, new ScaleTransform(1.5, 1.5));
                scaled.Freeze();
                return scaled;
            }
            catch
            {
                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(
                        SystemIcons.Application.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                catch { return null; }
            }
        }
    }
}
