using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Atlas
{
    /// <summary>
    /// Atlas.exe [--autostart] [--restart] [--snapshot dir] [--agent]
    /// --agent runs the Atlas agent instead (no window; Agent.cs).
    /// One copy runs; starting it again brings that copy forward. --autostart (from the Run key) starts minimized.
    /// --snapshot renders the board in every theme to PNGs and exits (never writes settings).
    /// </summary>
    public sealed class App : Application
    {
        private static Mutex _one;
        /// <summary>A second start sets this; the running copy comes forward (from the tray too).</summary>
        private const string ShowSignal = @"Local\Atlas.Show";
        private static EventWaitHandle _show;

        [STAThread]
        public static int Main(string[] args)
        {
            if (!args.Contains("--snapshot")) Legacy.Migrate();   // 2.20: first start as Atlas: settings and data from the Catalyzer folders (Legacy.cs)
            if (args.Contains("--agent")) return Agent.Run();   // 2.17: the Atlas agent, no window (Agent.cs)
            bool restart = args.Contains("--restart");
            int si = Array.IndexOf(args, "--snapshot");
            string snap = si >= 0 && si + 1 < args.Length ? args[si + 1] : null;
            if (snap != null) Prefs.Offline = true;
            else
            {
                // one copy: a second start just brings the first forward (a restart waits for the old one to leave)
                bool mine = false;
                for (int i = 0; i < (restart ? 40 : 1) && !mine; i++)
                {
                    _one = new Mutex(true, @"Local\Atlas.One", out mine);
                    if (!mine) { _one.Dispose(); if (restart) Thread.Sleep(150); }
                }
                if (!mine)
                {
                    try { using var ev = EventWaitHandle.OpenExisting(ShowSignal); ev.Set(); } catch { Forward(); }
                    return 0;
                }
                _show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal);
            }
            var app = new App();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException += (s, e) => { Log.Write(e.Exception); e.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write(e.ExceptionObject as Exception ?? new Exception("unknown"));
            app.Startup += (s, e) => app.Boot(args.Contains("--autostart"), snap);
            app.Exit += (s, e) => { PluginHost.I?.StopAll(); };
            return app.Run();
        }

        private void Boot(bool autostart, string snap)
        {
            Log.Write("start " + string.Join(" ", Environment.GetCommandLineArgs().Skip(1)));
            ThemeService.I.Init();
            TextMenus.Hook();   // a right-click in any text box opens a Atlas menu, never Windows' own (HubWindow.Orb.cs)
            var board = new Board();
            var host = new PluginHost(board);
            host.LoadAll();
            var w = new HubWindow(board);
            MainWindow = w;
            if (snap != null)
            {
                var args = Environment.GetCommandLineArgs(); int ci = Array.IndexOf(args, "--scenes");
                if (ci >= 0 && ci + 1 < args.Length) Scenes(w, board, snap, args[ci + 1].Split(',')); else Snapshot(w, board, snap);
                return;
            }
            if (autostart) { w.WindowState = WindowState.Minimized; w.ShowActivated = false; }
            w.Show();
            if (autostart) w.StartInTray();
            if (_show != null)
                new Thread(() => { try { while (_show.WaitOne()) Dispatcher.BeginInvoke(new Action(w.FromTray)); } catch { } }) { IsBackground = true, Name = "show-signal" }.Start();
            board.Rescan();
        }

        /// <summary>Render the window in each theme once the cards have settled.</summary>
        private async void Snapshot(HubWindow w, Board board, string dir)
        {
            Directory.CreateDirectory(dir);
            w.Width = 1600; w.Height = 940; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowActivated = false;
            w.Show();
            board.Rescan();
            while (board.Scanning) await System.Threading.Tasks.Task.Delay(200);
            foreach (var t in ThemeService.I.All.ToList())
            {
                ThemeService.I.Apply(t.Id);
                await System.Threading.Tasks.Task.Delay(1600);   // decode + entrance + git settle
                Save(w, Path.Combine(dir, "atlas-" + t.Id + ".png"));
            }
            w.OpenSettingsForSnapshot();
            await System.Threading.Tasks.Task.Delay(800);
            Save(w, Path.Combine(dir, "atlas-settings.png"));
            w.PromptForSnapshot();
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-close.png"));
            w.FeedForSnapshot();
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-feed.png"));
            w.NotesForSnapshot();
            await System.Threading.Tasks.Task.Delay(1000);
            Save(w, Path.Combine(dir, "atlas-notes.png"));
            w.GitForSnapshot();
            await System.Threading.Tasks.Task.Delay(1000);
            Save(w, Path.Combine(dir, "atlas-git.png"));
            foreach (var (tab, sub, file) in new[] { ("atlas", null, "atlas"), ("cabinet", "ideas", "cabinet-ideas"), ("cabinet", "notes", "cabinet-notes"), ("cabinet", "files", "codex-files"), ("lab", "groups", "lab-groups"), ("lab", "remote", "lab-remote"), ("warehouse", null, "warehouse"), ("lab", "all", "lab-all"), ("lab", "software", "lab-software") })
            {
                w.TabForSnapshot(tab, sub);
                await System.Threading.Tasks.Task.Delay(tab == "atlas" ? 25000 : 900);   // Atlas indexes every home first
                Save(w, Path.Combine(dir, "atlas-" + file + ".png"));
            }
            // 2.25 (chunk S): the deck in each layout, the info pane docked each way, each kind of selection
            bool firstDeck = true;
            foreach (var (layout, pane, sel, sub, file) in new[] { ("top", "bottom", "one", "software", "deck-top-bottom-one"), ("top", "right", "many", "software", "deck-top-right-many"), ("side", "bottom", "none", "all", "deck-side-bottom-board"), ("side", "right", "one", "software", "deck-side-right-one"), ("top", "bottom", "group", "groups", "deck-top-bottom-group"), ("side", "off", "none", "software", "deck-side-off") })
            {
                w.TabForSnapshot("lab", sub); w.DeckForSnapshot(layout, pane, sel);
                await System.Threading.Tasks.Task.Delay(firstDeck ? 9000 : 2500);   // the first reads every project's year (cached after)
                firstDeck = false;
                Save(w, Path.Combine(dir, "atlas-" + file + ".png"));
            }
            w.DeckForSnapshot("top", "bottom", "none");
            w.TabForSnapshot("cabinet", "files"); w.BrowseForSnapshot();   // FILES: a card opened (the Lab), Atlas's rail only
            await System.Threading.Tasks.Task.Delay(1600);
            Save(w, Path.Combine(dir, "atlas-codex-files-browse.png"));
            w.CodexSettingsForSnapshot();
            await System.Threading.Tasks.Task.Delay(1200);
            Save(w, Path.Combine(dir, "atlas-settings-codex.png"));
            w.Drawer(false); w.GoFilesHome();
            foreach (var kind in new[] { "md", "pdf", "csv" })   // 2.26: csv = Lattice, from the Nexus plugin   // a document open inside Atlas (Glyph, from the Nexus plugin)
            {
                w.DocForSnapshot(dir, kind);
                await System.Threading.Tasks.Task.Delay(1800);
                Save(w, Path.Combine(dir, "atlas-doc-" + kind + ".png"));
            }
            w.CloseDoc();
            var cf = Prefs.Value.CodeFilter; Prefs.Save(x => x.CodeFilter = "none");   // both filters off: the question in the middle
            w.TabForSnapshot("lab", "software");
            await System.Threading.Tasks.Task.Delay(1400);
            Save(w, Path.Combine(dir, "atlas-lab-pick.png"));
            Prefs.Save(x => x.CodeFilter = cf);
            w.Width = 1000; w.TabForSnapshot("lab", "software");   // a narrow window: the filters wrap under the first filter
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-lab-narrow.png"));
            w.Width = 1600;
            foreach (var (open, file) in new[] { ((string)null, "lists"), ("Shopping.md", "lists-shopping"), ("My Movies.csv", "lists-movies") })
            {
                w.ListsForSnapshot(open);
                await System.Threading.Tasks.Task.Delay(900);
                Save(w, Path.Combine(dir, "atlas-" + file + ".png"));
            }
            w.SnapshotDialogs(1);
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-welcome.png"));
            w.SnapshotDialogs(2);
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-newproject.png"));
            w.SnapshotDialogs(3);   // 2.23: ADD PROJECT with SOFTWARE picked (what NEW CODE PROJECT was)
            await System.Threading.Tasks.Task.Delay(900);
            Save(w, Path.Combine(dir, "atlas-addproject-software.png"));
            w.GitHubSetupForSnapshot();   // 2.17: the GitHub defaults slide-up
            await System.Threading.Tasks.Task.Delay(1100);
            Save(w, Path.Combine(dir, "atlas-github-setup.png"));
            w.GitHubSettingsForSnapshot();   // Settings → GitHub and Atlas agent
            await System.Threading.Tasks.Task.Delay(1200);
            Save(w, Path.Combine(dir, "atlas-settings-github.png"));
            w.ScaleForSnapshot(1.15, 0.8);   // 2.24: the size sliders off "as designed" (UI 115%, cards 80%)
            w.TabForSnapshot("lab", "software");
            await System.Threading.Tasks.Task.Delay(1200);
            Save(w, Path.Combine(dir, "atlas-scaled.png"));
            w.ScaleForSnapshot(1, 1);
            var orb = HubWindow.OrbForSnapshot();   // 2.22: the logo's power orb, on its own (a popup isn't in the window's picture)
            var holder = new System.Windows.Controls.Border { Child = orb, Background = (Brush)Current.TryFindResource("CzBg0Brush") };
            holder.Measure(new Size(orb.Width, orb.Height)); holder.Arrange(new Rect(0, 0, orb.Width, orb.Height)); holder.UpdateLayout();
            await System.Threading.Tasks.Task.Delay(300);
            Save(holder, Path.Combine(dir, "atlas-orb.png"));
            Shutdown();
        }

        /// <summary>--snapshot dir --scenes a,b: only the named scenes (quick checks while building; Snapshots.cs).</summary>
        private async void Scenes(HubWindow w, Board board, string dir, string[] names)
        {
            Directory.CreateDirectory(dir);
            w.Width = 1600; w.Height = 940; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -4000; w.Top = 0; w.ShowActivated = false;
            w.Show();
            board.Rescan();
            while (board.Scanning) await System.Threading.Tasks.Task.Delay(200);
            await System.Threading.Tasks.Task.Delay(1500);
            foreach (var n in names)
                try { await w.Scene(n.Trim(), dir, f => Save(w, Path.Combine(dir, "scene-" + f + ".png"))); }
                catch (Exception ex) { Log.Write("scene " + n + ": " + ex); }
            Shutdown();
        }

        internal static void SaveElement(FrameworkElement e, string file) => Save(e, file);

        private static void Save(FrameworkElement e, string file)
        {
            e.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(e);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using var f = File.Create(file); enc.Save(f);
            Log.Write("snapshot " + file);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

        private static void Forward()
        {
            var h = FindWindow(null, "Atlas");
            if (h == IntPtr.Zero) h = FindWindow(null, "Catalyzer");   // a copy from before the rename
            if (h == IntPtr.Zero) return;
            ShowWindow(h, IsIconic(h) ? 9 : 5);   // restore : show
            SetForegroundWindow(h);
        }
    }
}
