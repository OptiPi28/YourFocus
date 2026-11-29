using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows;
using WF = System.Windows.Forms;

namespace FokusZeit
{
    public partial class App : Application
    {
        WF.NotifyIcon? _tray;
        public static App? Self { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Self = this;

            var args = Environment.GetCommandLineArgs().Skip(1).ToList();
            if (args.Contains("--test") || args.Contains("--engine") || args.Contains("--enginet")) { TestHarness.Run(args); Shutdown(); return; }

            var win = new MainWindow();

            bool shot = args.Contains("--shot");
            if (shot)
            {
                int idx = args.IndexOf("--out");
                string outPath = idx >= 0 && idx + 1 < args.Count
                    ? args[idx + 1]
                    : System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fokuszeit_shot.png");
                win.Show();
                if (args.Contains("--simfocus") || args.Contains("--busy"))
                    win.PrepareShot(simFocus: true, busy: args.Contains("--busy"));
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                t.Tick += (_, __) =>
                {
                    t.Stop();
                    win.CaptureShot(outPath);
                    if (_tray != null) _tray.Visible = false;
                    Shutdown();
                };
                t.Start();
            }
            else
            {
                win.Show();
            }

            SetupTray(win);
        }

        void SetupTray(MainWindow win)
        {
            Icon ico;
            try { ico = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); }
            catch { ico = SystemIcons.Application; }

            var menu = new WF.ContextMenuStrip();
            menu.Items.Add("Open Your Focus", null, (_, __) => win.Dispatcher.Invoke(win.ShowFromTray));
            menu.Items.Add(new WF.ToolStripSeparator());
            foreach (var m in new[] { 15, 25, 45, 50, 90 })
            {
                int mins = m;
                menu.Items.Add($"Start {mins} min", null,
                    (_, __) => win.Dispatcher.Invoke(() => win.StartMinutes(mins)));
            }
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Detect new apps", null,
                (_, __) => win.Dispatcher.Invoke(() => { win.ShowFromTray(); win.RefreshApps(); }));
            menu.Items.Add("Quit", null, (_, __) => Dispatcher.Invoke(() => Shutdown()));

            _tray = new WF.NotifyIcon
            {
                Icon = ico,
                Text = "Your Focus",
                Visible = true,
                ContextMenuStrip = menu
            };
            _tray.DoubleClick += (_, __) => win.Dispatcher.Invoke(win.ShowFromTray);
        }

        public static void Notify(string title, string body)
        {
            try { Self?._tray?.ShowBalloonTip(2500, title, body, WF.ToolTipIcon.Info); }
            catch { }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tray != null) _tray.Visible = false;
            base.OnExit(e);
        }
    }
}
