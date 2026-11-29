using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace FokusZeit
{
    /// <summary>Headless-Verhaltenstest (Parallele zum Mac --test):
    /// FokusZeit.exe --test notepad 8 --block</summary>
    static class TestHarness
    {
        [DllImport("kernel32.dll")] static extern bool AllocConsole();

        public static void Run(List<string> args)
        {
            AllocConsole();
            if (args.Contains("--engine")) { EngineTest(args); return; }
            if (args.Contains("--enginet")) { EngineTimeoutTest(args); return; }
            int i = args.IndexOf("--test");
            string name = i + 1 < args.Count ? args[i + 1] : "notepad";
            int sec = i + 2 < args.Count && int.TryParse(args[i + 2], out var s) ? s : 6;
            bool block = args.Contains("--block");
            Log($"target='{name}' sec={sec} block={block}");

            var procs = Process.GetProcessesByName(name);
            if (procs.Length == 0) Log($"WARN: '{name}' läuft nicht — Test startet eigene Instanz");
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (procs.Length == 0)
            {
                try { Process.Start(name + ".exe"); Thread.Sleep(1200); procs = Process.GetProcessesByName(name); }
                catch (Exception ex) { Log("start failed: " + ex.Message); }
            }

            foreach (var p in procs)
            {
                try
                {
                    string path = p.MainModule!.FileName!;
                    paths.Add(path);
                    Log($"closing pid={p.Id} path={path}");
                    if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow();
                    if (!WaitExit(p, 2500)) { p.Kill(entireProcessTree: true); Log("force-killed"); }
                    else Log("closed cleanly");
                }
                catch (Exception ex) { Log("close err: " + ex.Message); }
                finally { p.Dispose(); }
            }

            var end = DateTime.Now.AddSeconds(sec);
            int kills = 0;
            if (block)
            {
                Thread.Sleep(1500);
                try
                {
                    var pr = Process.Start(name + ".exe");
                    Log($"relaunch zum Block-Test: pid={pr?.Id}");
                }
                catch (Exception ex) { Log("relaunch failed: " + ex.Message); }
            }
            while (DateTime.Now < end)
            {
                if (block)
                    foreach (var p in Process.GetProcesses())
                    {
                        try
                        {
                            string? fp = null;
                            try { fp = p.MainModule?.FileName; } catch { }
                            if (fp == null || !paths.Contains(fp)) continue;
                            DateTime st;
                            try { st = p.StartTime.ToLocalTime(); } catch { st = DateTime.Now; }
                            if (st < DateTime.Now.AddSeconds(-30) && kills == 0) continue;
                            p.Kill(entireProcessTree: true);
                            kills++;
                            Log($"BLOCKED relaunch pid={p.Id}");
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                Thread.Sleep(600);
            }

            foreach (var path in paths)
            {
                var alive = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
                foreach (var p in alive) p.Dispose();
                if (alive.Length > 0) { Log($"reopen skipped, already running: {path}"); continue; }
                try
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                    Log("reopened " + path);
                }
                catch (Exception ex) { Log("reopen failed: " + ex.Message); }
            }
            Thread.Sleep(1000);
            Log(block ? (kills >= 1 ? "PASS: Relaunch wurde geblockt" : "FAIL: Relaunch NICHT geblockt")
                      : "PASS: (kein Block-Modus getestet)");
            Log("DONE");
            Environment.ExitCode = kills >= 1 || !block ? 0 : 1;
        }

        /// <summary>Fährt den echten FocusEngine durch: schließen, blockieren, wieder öffnen.</summary>
        static void EngineTest(List<string> args)
        {
            int i = args.IndexOf("--engine");
            string name = i + 1 < args.Count ? args[i + 1] : "charmap";
            int sec = i + 2 < args.Count && int.TryParse(args[i + 2], out var s) ? s : 8;
            bool block = args.Contains("--block");
            Log($"ENGINE target='{name}' sec={sec} block={block}");

            var procs = Process.GetProcessesByName(name);
            if (procs.Length == 0)
            {
                try { Process.Start(name + ".exe"); Thread.Sleep(1200); procs = Process.GetProcessesByName(name); }
                catch (Exception ex) { Log("start failed: " + ex.Message); }
            }
            if (procs.Length == 0) { Log("FAIL: Ziel läuft nicht"); Environment.ExitCode = 1; return; }

            string path = "";
            foreach (var p in procs) { try { path = p.MainModule!.FileName!; } catch { } p.Dispose(); }
            if (string.IsNullOrEmpty(path)) { Log("FAIL: Pfad unbekannt"); Environment.ExitCode = 1; return; }

            var ta = new TrackedApp { Name = name, ExePath = path, Selected = true };
            var eng = new FocusEngine();
            eng.CloseFinished += () => Log("CLOSE_FINISHED (Hintergrund)");
            eng.Finished += r => Log("FINISHED " + r);

            var sw = Stopwatch.StartNew();
            eng.Start(1, new[] { ta }, block, true);
            Log($"Start() kam nach {sw.ElapsedMilliseconds} ms zurück (UI-Thread frei)");

            bool closed = false;
            sw = Stopwatch.StartNew();
            var until = DateTime.Now.AddSeconds(5);
            while (DateTime.Now < until)
            {
                if (!FocusEngine.AnyRunning(path))
                {
                    closed = true;
                    Log($"Ziel nach {sw.ElapsedMilliseconds} ms geschlossen");
                    break;
                }
                Thread.Sleep(100);
            }
            if (!closed) Log("FAIL: Ziel wurde NICHT geschlossen");

            int exit = closed ? 0 : 1;
            if (block)
            {
                Thread.Sleep(1500);
                try { var pr = Process.Start(path); Log($"relaunch zum Block-Test: pid={pr?.Id}"); }
                catch (Exception ex) { Log("relaunch failed: " + ex.Message); }
                until = DateTime.Now.AddSeconds(4);
                bool killed = false;
                while (DateTime.Now < until)
                {
                    if (!FocusEngine.AnyRunning(path)) { killed = true; break; }
                    Thread.Sleep(250);
                }
                Log(killed ? "BLOCKED: Engine hat Relaunch gekillt" : "FAIL: Relaunch NICHT geblockt");
                exit = killed ? 0 : 1;
            }

            eng.Stop("test"); // Triggert Reopen
            Thread.Sleep(1500);
            bool back = FocusEngine.AnyRunning(path);
            Log(back ? "reopen: Ziel läuft wieder" : "WARN: reopen ließ Ziel nicht starten");

            Log(closed && back && (block ? exit == 0 : true) ? "ENGINE PASS" : "ENGINE FAIL");
            Environment.ExitCode = closed && back && exit == 0 ? 0 : 1;
            Log("ENGINE DONE");
        }

        /// <summary>Timeout-Pfad: 1 Minute echte Fokuszeit, Watchdog muss automatisch
        /// beenden + reopenen. Dispatcher per PushFrame pumpen, damit der
        /// DispatcherTimer-Watchdog während des Tests feuert.</summary>
        static void EngineTimeoutTest(List<string> args)
        {
            int i = args.IndexOf("--enginet");
            string name = i + 1 < args.Count ? args[i + 1] : "charmap";
            Log($"ENGINET target='{name}' (Timeout-Pfad, ~65 s)");

            var procs = Process.GetProcessesByName(name);
            if (procs.Length == 0)
            {
                try { Process.Start(name + ".exe"); Thread.Sleep(1200); procs = Process.GetProcessesByName(name); }
                catch (Exception ex) { Log("start failed: " + ex.Message); }
            }
            if (procs.Length == 0) { Log("FAIL: Ziel läuft nicht"); Environment.ExitCode = 1; return; }

            string path = "";
            foreach (var p in procs) { try { path = p.MainModule!.FileName!; } catch { } p.Dispose(); }
            if (string.IsNullOrEmpty(path)) { Log("FAIL: Pfad unbekannt"); Environment.ExitCode = 1; return; }

            var ta = new TrackedApp { Name = name, ExePath = path, Selected = true };
            var eng = new FocusEngine();
            string? reason = null;
            eng.Finished += r => reason = r;
            eng.Start(1, new[] { ta }, false, true); // 1 Minute, ohne Block-Modus
            Log("gestartet; warte auf automatischen Timeout ...");

            var frame = new System.Windows.Threading.DispatcherFrame();
            var start = DateTime.Now;
            var poll = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            poll.Tick += (_, __) =>
            {
                if (reason != null || (DateTime.Now - start).TotalSeconds > 90) { poll.Stop(); frame.Continue = false; }
            };
            poll.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);

            Log("reason=" + (reason ?? "NULL"));
            bool timedOut = reason == "timeout";
            if (!timedOut) Log("FAIL: Timeout hat den Fokus nicht beendet");

            Thread.Sleep(2500); // Reopen abwarten
            bool back = FocusEngine.AnyRunning(path);
            Log(back ? "reopen: Ziel läuft wieder (automatisch)" : "FAIL: reopen nach Timeout unterblieben");

            Log(timedOut && back ? "ENGINET PASS" : "ENGINET FAIL");
            Environment.ExitCode = timedOut && back ? 0 : 1;
            Log("ENGINET DONE");
        }

        static bool WaitExit(Process p, int ms)
        {
            var deadline = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < deadline)
            {
                try { p.Refresh(); if (p.HasExited) return true; }
                catch { return true; }
                Thread.Sleep(120);
            }
            return false;
        }

        static readonly object LogLock = new();
        static void Log(string m)
        {
            var line = $"[fkz-test] {m}";
            lock (LogLock)
            {
                try { Console.WriteLine(line); Console.Out.Flush(); } catch { }
                try
                {
                    var f = Path.Combine(Path.GetTempPath(), "fkz_test.log");
                    File.AppendAllText(f, $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
                }
                catch { }
            }
        }
    }
}
