using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using SD = System.Drawing;
using SDF = System.Drawing.Imaging;

namespace FokusZeit
{
    public partial class MainWindow : Window
    {
        readonly Config _cfg = Config.Load();
        readonly ObservableCollection<TrackedApp> _apps = new();
        readonly FocusEngine _engine = new();
        int _minutes = 25;
        bool _suppressSave;
        public static MainWindow? Instance { get; private set; }

        public MainWindow()
        {
            Instance = this;
            InitializeComponent();

            // Auf kleinen Screens/HiDPI ans Arbeitsgebiet anpassen
            double waH = SystemParameters.WorkArea.Height;
            if (Height > waH - 16) Height = waH - 16;

            AppList.ItemsSource = _apps;
            _engine.Tick += OnEngineTick;
            _engine.Finished += OnFocusFinished;

            _minutes = Math.Clamp(_cfg.Minutes, 5, 120);
            Dial.Minutes = _minutes;
            MinValue.Text = _minutes.ToString();
            ReopenToggle.IsChecked = _cfg.Reopen;
            BlockToggle.IsChecked = _cfg.Block;

            RefreshApps();
            RestoreSelection(_cfg.Selected);
            UpdateChips();
            UpdateHint();

            Dial.FractionChanged += _ =>
            {
                _minutes = Dial.Minutes;
                MinValue.Text = _minutes.ToString();
                UpdateChips();
                SaveCfg();
            };

            Closing += OnClosingWindow;
        }

        // ---- App-Liste ----

        public void RefreshApps()
        {
            var selectedPaths = _apps.Where(a => a.Selected).Select(a => a.ExePath).ToList();
            _apps.Clear();
            foreach (var a in AppStore.ScanRunning())
            {
                a.Selected = selectedPaths.Contains(a.ExePath, StringComparer.OrdinalIgnoreCase);
                _apps.Add(a);
            }
            // ListBox-Selektion spiegeln
            _suppressSave = true;
            AppList.SelectedItems.Clear();
            foreach (var a in _apps.Where(a => a.Selected)) AppList.SelectedItems.Add(a);
            _suppressSave = false;
        }

        void RestoreSelection(IEnumerable<string> paths)
        {
            var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
            _suppressSave = true;
            AppList.SelectedItems.Clear();
            foreach (var a in _apps.Where(a => set.Contains(a.ExePath)))
            {
                a.Selected = true;
                AppList.SelectedItems.Add(a);
            }
            _suppressSave = false;
            UpdateHint();
        }

        void AppList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var sel = new HashSet<object>(AppList.SelectedItems.Cast<object>());
            foreach (var a in _apps) a.Selected = sel.Contains(a);
            UpdateHint();
            SaveCfg();
        }

        void UpdateHint()
        {
            int n = _apps.Count(a => a.Selected);
            SelHint.Text = $"{n} selected";
        }

        void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshApps();
            UpdateHint();
        }

        // ---- Zeit ----

        void Chip_Click(object sender, RoutedEventArgs e)
        {
            if (int.Parse((string)((Button)sender).Content) is int m)
            {
                _minutes = m;
                Dial.Minutes = m;
                MinValue.Text = m.ToString();
                UpdateChips();
                SaveCfg();
            }
        }

        void UpdateChips()
        {
            string on = _minutes.ToString();
            foreach (var c in new[] { Chip15, Chip25, Chip45, Chip50, Chip90 })
                c.Tag = (string)c.Content == on ? "on" : "off";
        }

        public void SetMinutesPublic(int m)
        {
            _minutes = Math.Clamp(m, 5, 120);
            Dial.Minutes = _minutes;
            MinValue.Text = _minutes.ToString();
            UpdateChips();
            SaveCfg();
        }

        void Toggle_Changed(object sender, RoutedEventArgs e)
        {
            if (IsLoaded) SaveCfg();
        }

        // ---- Focus ----

        void StartStop_Click(object sender, RoutedEventArgs e)
        {
            if (_engine.IsRunning) { _engine.Stop("stopped"); return; }

            var picked = _apps.Where(a => a.Selected).ToList();
            if (picked.Count == 0) { StatusLine.Text = "Please select apps first."; return; }

            _minutes = Dial.Minutes;
            foreach (var a in picked) a.Closed = false;
            _engine.Start(_minutes, picked, BlockToggle.IsChecked == true, ReopenToggle.IsChecked == true);
            EnterFocusUi();

            // Closing runs in parallel on a background thread now; show a spinner
            // in the button until all apps are done (CloseFinished).
            _engine.CloseFinished -= OnCloseFinished;
            _engine.CloseFinished += OnCloseFinished;
            StartButton.Tag = "busy";
            StartButton.Content = "Closing apps …";
        }

        void OnCloseFinished()
        {
            Dispatcher.BeginInvoke(() =>
            {
                if ((StartButton.Tag as string) != "busy") return;
                StartButton.Tag = null;
                if (_engine.IsRunning) StartButton.Content = "■  End focus";
            });
        }

        public void StartMinutes(int m)
        {
            SetMinutesPublic(m);
            if (!_engine.IsRunning) StartStop_Click(this, new RoutedEventArgs());
        }

        void EnterFocusUi()
        {
            MinutesUI.Visibility = Visibility.Collapsed;
            CountUI.Visibility = Visibility.Visible;
            Dial.Interactive = false;
            Dial.Fraction = 1;
            AppList.IsEnabled = false;
            Chip15.IsEnabled = Chip25.IsEnabled = Chip45.IsEnabled = Chip50.IsEnabled = Chip90.IsEnabled = false;
            StartButton.Content = "■  End focus";
            StatusLine.Text = "";
        }

        void LeaveFocusUi()
        {
            MinutesUI.Visibility = Visibility.Visible;
            CountUI.Visibility = Visibility.Collapsed;
            Dial.Interactive = true;
            Dial.Minutes = _minutes;
            AppList.IsEnabled = true;
            Chip15.IsEnabled = Chip25.IsEnabled = Chip45.IsEnabled = Chip50.IsEnabled = Chip90.IsEnabled = true;
            StartButton.Tag = null;
            StartButton.Content = "▶  Start focus";
        }

        void OnEngineTick()
        {
            int r = _engine.Remaining;
            TimeValue.Text = $"{r / 60:00}:{r % 60:00}";
            Dial.Fraction = Math.Clamp((double)r / (_engine.TotalMinutes * 60.0), 0, 1);
        }

        void OnFocusFinished(string reason)
        {
            Dispatcher.Invoke(() =>
            {
                LeaveFocusUi();
                foreach (var a in _apps) a.Closed = false;
                bool reopened = ReopenToggle.IsChecked == true;
                StatusLine.Text = reopened
                    ? "Focus ended – apps reopened."
                    : "Focus ended.";
                App.Notify("Focus ended", reopened
                    ? "Your apps are back."
                    : "Focus stopped.");
            });
        }

        // ---- Tray / Life-cycle ----

        void OnClosingWindow(object? sender, CancelEventArgs e)
        {
            e.Cancel = true;   // ins Tray minimieren statt beenden
            Hide();
        }

        public void ShowFromTray() { Show(); WindowState = WindowState.Normal; Activate(); }

        void SaveCfg()
        {
            if (_suppressSave) return;
            _cfg.Minutes = _minutes;
            _cfg.Reopen = ReopenToggle.IsChecked == true;
            _cfg.Block = BlockToggle.IsChecked == true;
            _cfg.Selected = _apps.Where(a => a.Selected).Select(a => a.ExePath).ToList();
            _cfg.Save();
        }

        // ---- Selbst-Screenshot (--shot) ----

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int left, top, right, bottom; }

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        public void PrepareShot(bool simFocus, bool busy = false)
        {
            if (!simFocus && !busy) return;
            MinutesUI.Visibility = Visibility.Collapsed;
            CountUI.Visibility = Visibility.Visible;
            TimeValue.Text = "14:47";
            Dial.Interactive = false;
            Dial.Fraction = 0.59;
            AppList.IsEnabled = false;
            StartButton.Content = busy ? "Closing apps …" : "■  End focus";
            if (busy) StartButton.Tag = "busy";
            _suppressSave = true;
            foreach (var a in _apps.Where(a => a.Selected).Take(2)) a.Closed = true;
            if (_apps.Count(a => a.Selected) == 0)
                foreach (var a in _apps.Take(3))
                {
                    a.Selected = true;
                    a.Closed = true;
                    AppList.SelectedItems.Add(a);
                }
            _suppressSave = false;
            UpdateHint();
        }

        public void CaptureShot(string outPath)
        {
            // Software-Rendering: funktioniert auch ohne sichtbaren Desktop (SSH-Session)
            if (Content is not System.Windows.Media.Visual v) return;
            int w = (int)Math.Ceiling(ActualWidth), h = (int)Math.Ceiling(ActualHeight);
            if (w < 10 || h < 10) return;

            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = TryFindResource("WindowBrush") as System.Windows.Media.Brush
                      ?? System.Windows.Application.Current?.TryFindResource("WindowBrush") as System.Windows.Media.Brush;
                if (bg != null)
                    dc.DrawRectangle(bg, null, new System.Windows.Rect(0, 0, w, h));
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(v)
                { Stretch = System.Windows.Media.Stretch.None }, null,
                new System.Windows.Rect(0, 0, w, h));
            }
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(outPath);
            enc.Save(fs);
        }
    }
}
