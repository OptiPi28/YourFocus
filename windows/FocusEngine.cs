using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace FokusZeit
{
    /// <summary>Schließt gewählte Apps, blockiert optional Neustarts und öffnet sie danach wieder.</summary>
    class FocusEngine
    {
        DispatcherTimer? _tick;
        Timer? _block;
        readonly List<(string name, string path)> _closed = new();
        readonly object _closedLock = new();
        DateTime _start, _end;
        bool _blockMode, _reopenMode;

        public bool IsRunning { get; private set; }
        public int TotalMinutes { get; private set; }
        public int Remaining => Math.Max(0, (int)Math.Round((_end - DateTime.Now).TotalSeconds));

        public event Action? Tick;
        public event Action<string>? Finished; // "timeout" | "stopped"
        public event Action? CloseFinished;    // Schließ-Phase durch (Hintergrund-Thread)

        public void Start(int minutes, IEnumerable<TrackedApp> apps, bool block, bool reopen)
        {
            TotalMinutes = minutes; _blockMode = block; _reopenMode = reopen;
            _start = DateTime.Now; _end = _start.AddMinutes(minutes);
            IsRunning = true;

            var list = apps.ToList();

            // Apps parallel schließen, weg vom UI-Thread: erst alle sanft
            // auffordern zu schließen, dann gemeinsam abwarten.
            Task.Run(() =>
            {
                CloseAll(list);
                CloseFinished?.Invoke();
            });

            _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            // Watchdog: bei Ablauf automatisch beenden (schließt + reopened).
            // Ohne diesen Zweig blieb der Fokus nach dem Countdown ewig aktiv.
            _tick.Tick += (_, __) =>
            {
                if (IsRunning && Remaining <= 0) Stop("timeout");
                else Tick?.Invoke();
            };
            _tick.Start();

            if (_blockMode)
            {
                _block = new Timer(_ => BlockSweep(), null, 700, 700);
            }
        }

        /// <summary>Schließt alle Prozesse aller Apps parallel (1 x 2,5 s gesamt statt pro App).</summary>
        void CloseAll(IReadOnlyList<TrackedApp> apps)
        {
            var procs = new List<Process>();
            lock (_closedLock)
            {
                _closed.Clear();
                foreach (var a in apps)
                {
                    _closed.Add((a.Name, a.ExePath));
                    procs.AddRange(FindByPath(a.ExePath));
                }
            }

            foreach (var p in procs)
                try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { }

            var deadline = DateTime.Now.AddMilliseconds(2500);
            while (DateTime.Now < deadline)
            {
                bool allGone = true;
                foreach (var p in procs)
                {
                    try { p.Refresh(); if (!p.HasExited) { allGone = false; break; } }
                    catch { }
                }
                if (allGone) break;
                Thread.Sleep(100);
            }

            foreach (var p in procs)
            {
                try { if (!p.HasExited) p.Kill(entireProcessTree: true); } catch { }
                finally { p.Dispose(); }
            }
        }

        void BlockSweep()
        {
            List<(string name, string path)> snapshot;
            lock (_closedLock) snapshot = _closed.ToList();
            var paths = snapshot.Select(c => c.path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var since = _start.AddSeconds(-1);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string? fp = SafePath(p);
                    if (fp == null || !paths.Contains(fp)) continue;
                    DateTime st;
                    try { st = p.StartTime.ToLocalTime(); } catch { st = DateTime.Now; }
                    if (st < since) continue;
                    p.Kill(entireProcessTree: true);
                }
                catch { }
                finally { p.Dispose(); }
            }
        }

        public void Stop(string reason)
        {
            if (!IsRunning) return;
            IsRunning = false;
            _tick?.Stop(); _block?.Dispose();
            _tick = null; _block = null;

            List<(string name, string path)> toReopen;
            lock (_closedLock) toReopen = _closed.ToList();

            if (_reopenMode)
                foreach (var (_, path) in toReopen)
                {
                    var alive = FindByPath(path);
                    bool running = alive.Count > 0;
                    foreach (var p in alive) p.Dispose();
                    if (running) continue;
                    try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                    catch { }
                }

            Finished?.Invoke(reason);
        }

        public static bool AnyRunning(string path)
        {
            var found = FindByPath(path);
            bool any = found.Count > 0;
            foreach (var p in found) p.Dispose();
            return any;
        }

        static List<Process> FindByPath(string path)
        {
            var list = new List<Process>();
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
            {
                string? fp = SafePath(p);
                if (fp != null && string.Equals(fp, path, StringComparison.OrdinalIgnoreCase)) list.Add(p);
                else p.Dispose();
            }
            return list;
        }

        static string? SafePath(Process p)
        {
            try { return p.MainModule?.FileName; } catch { return null; }
        }

        static bool WaitExit(Process p, int ms)
        {
            var deadline = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < deadline)
            {
                try { p.Refresh(); if (p.HasExited) return true; }
                catch { return true; }
                System.Threading.Thread.Sleep(120);
            }
            return false;
        }
    }
}
