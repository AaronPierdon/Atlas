using System;
using Atlas.Lab;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>Settings: a glass drawer sliding in from the right - GENERAL, PROJECT FOLDERS, THEME, PLUGINS, ABOUT.</summary>
    public sealed partial class HubWindow
    {
        private readonly Grid _drawerHost = new Grid { Visibility = Visibility.Collapsed };
        private readonly StackPanel _drawerBody = new StackPanel { Margin = new Thickness(26, 22, 24, 26) };
        private bool _drawerOpen, _restartNeeded;

        internal void OpenSettingsForSnapshot() => OpenSettings("general");

        internal void Drawer(bool open)
        {
            if (_drawerHost.Children.Count == 0) BuildSettingsShell();   // 2.28: a Settings window with tabs (HubWindow.SettingsTabs.cs)
            _drawerOpen = open;
            if (open) { BuildSettings(); _drawerHost.Visibility = Visibility.Visible; }
            if (Cz.Still) { _drawerHost.Opacity = 1; _setScale.ScaleX = _setScale.ScaleY = 1; if (!open) _drawerHost.Visibility = Visibility.Collapsed; return; }
            var ease = new CubicEase { EasingMode = open ? EasingMode.EaseOut : EasingMode.EaseIn };
            var f = new DoubleAnimation(open ? 0 : 1, open ? 1 : 0, TimeSpan.FromMilliseconds(open ? 220 : 160));
            if (!open) f.Completed += (s, e) => { if (!_drawerOpen) _drawerHost.Visibility = Visibility.Collapsed; };
            _drawerHost.BeginAnimation(OpacityProperty, f);
            var sc = new DoubleAnimation(open ? 0.965 : 1, open ? 1 : 0.975, TimeSpan.FromMilliseconds(open ? 260 : 160)) { EasingFunction = ease };
            _setScale.BeginAnimation(ScaleTransform.ScaleXProperty, sc); _setScale.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        private static FrameworkElement Section(string label, string right = null)
        {
            var g = new Grid { Margin = new Thickness(0, 22, 0, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dia = new Rectangle { Width = 6, Height = 6, Margin = new Thickness(1, 0, 10, 0), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(45), VerticalAlignment = VerticalAlignment.Center };
            dia.SetResourceReference(Shape.FillProperty, "CzAccentBrush");
            g.Children.Add(dia);
            var t = Cz.Head(label, 13, "CzAccentBrush"); Grid.SetColumn(t, 1); g.Children.Add(t);
            var line = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            line.Fill = new LinearGradientBrush(Cz.T.Accent.A(0.45), Cz.T.Accent.A(0), 0);
            var lg = new Grid(); lg.Children.Add(line);
            if (right != null) { var r = Cz.Mono(right, 10, "CzTextFaintBrush"); r.HorizontalAlignment = HorizontalAlignment.Right; r.Background = Brushes.Transparent; lg.Children.Add(r); }
            Grid.SetColumn(lg, 1); g.Children.Add(lg);
            Grid.SetColumn(t, 1); Grid.SetColumn(lg, 2); g.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star); g.ColumnDefinitions[1].Width = GridLength.Auto;
            return g;
        }

        private static TextBlock Note(string text) { var t = Cz.Text(text, 11.5, "CzTextFaintBrush"); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; t.Margin = new Thickness(0, 2, 0, 8); return t; }

        private void BuildSettings()
        {
            var b = _drawerBody; b.Children.Clear();
            BuildSetRail();
            var tab = _setTab;
            var host = PluginHost.I;
            if (tab == "graphics") GraphicsTop(b);
            if (tab == "places") PlacesTop(b);
            if (tab == "search") SearchTab(b);
            if (tab == "storage") StorageTab(b);

            if (tab == "general")
            {
            // ---------------- GENERAL
            b.Children.Add(Section("General"));
            b.Children.Add(new CzToggle(Launch.AtStartup, on => Launch.AtStartup = on, "Run at Windows start") { Margin = new Thickness(0, 4, 0, 10) });
            b.Children.Add(Cz.Mono("GITHUB", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 12, 0, 6)));
            var gh = new WrapPanel();
            gh.Children.Add(Cz.Mono(Prefs.Value.GitHubLogin != null ? "SIGNED IN AS " + Prefs.Value.GitHubLogin.ToUpperInvariant() + "   " : "NOT SIGNED IN   ", 11, Prefs.Value.GitHubLogin != null ? "CzOkBrush" : "CzTextFaintBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 8, 8); }));
            gh.Children.Add(new CzButton(Prefs.Value.GitHubLogin != null ? "CHECK" : "SIGN IN", async () =>
            {
                try { var login = await GitHub.Login(); Prefs.Save(p => p.GitHubLogin = login); Say("GITHUB  //  SIGNED IN AS " + login.ToUpperInvariant()); }
                catch (Exception ex) { Log.Write("github: " + ex.Message, show: true); }
                BuildSettings();
            }, "\uE77B") { Margin = new Thickness(0, 0, 8, 8) });
            gh.Children.Add(new CzButton("WELCOME AGAIN", () => { Drawer(false); Welcome(); }, "\uE80F") { Margin = new Thickness(0, 0, 8, 8) });
            b.Children.Add(gh);
            b.Children.Add(Note("GitHub uses the sign-in git already has on this PC. Atlas never stores or shows the key."));
            foreach (var (plugin, ps) in PluginHost.I?.Settings ?? new List<(string, PluginSetting)>())
            {
                bool on; try { on = ps.Get(); } catch { on = false; }
                var setting = ps;
                b.Children.Add(new CzToggle(on, v => { try { setting.Set(v); } catch (Exception ex) { Log.Write(plugin + ": " + ex.Message, show: true); } }, setting.Label) { Margin = new Thickness(0, 8, 0, 2), ToolTip = plugin.ToUpperInvariant() + " PLUGIN" });
                if (setting.Note != null) b.Children.Add(Note(setting.Note));
            }
            b.Children.Add(new CzToggle(Prefs.Value.NotesAutoSync, on => { Prefs.Save(p => p.NotesAutoSync = on); PluginHost.I?.UpdateBadges(); }, "Auto-sync notes") { Margin = new Thickness(0, 8, 0, 4), ToolTip = "NOTES.MD ONLY: COMMITS AND PUSHES ITSELF A MINUTE AFTER YOUR LAST EDIT IN THE NOTES PANEL" });
            b.Children.Add(Cz.Mono("NOTES BACKUPS, PER PROJECT", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 8)));
            var nb = new WrapPanel();
            foreach (var (mb, label) in new[] { (0, "OFF"), (25, "25 MB"), (100, "100 MB"), (500, "500 MB") })
            {
                var v = mb;
                nb.Children.Add(new CzButton(label, () => { Prefs.Save(p => p.NotesCacheMB = v); BuildSettings(); }, null, primary: Prefs.Value.NotesCacheMB == v) { Margin = new Thickness(0, 0, 8, 8) });
            }
            nb.Children.Add(new CzButton("OPEN", () => { Directory.CreateDirectory(NotesCache.Root); Launch.Shell("explorer.exe", "\"" + NotesCache.Root + "\""); }, "\uE838", tip: "%LOCALAPPDATA%\\ATLAS\\NOTES-CACHE") { Margin = new Thickness(0, 0, 8, 8) });
            b.Children.Add(nb);
            b.Children.Add(Note("Every version of a project's NOTES.md that Atlas sees, the oldest dropped first past the cap. A project's backups go when it leaves the board (hidden projects keep theirs). OFF takes no new backups. In use now: " + Size(NotesCache.Size()) + "."));
            b.Children.Add(new CzToggle(Prefs.Value.CloseToTray, on => { Prefs.Save(p => p.CloseToTray = on); BuildSettings(); }, "Close to the tray") { Margin = new Thickness(0, 8, 0, 4), ToolTip = "X KEEPS ATLAS RUNNING IN THE TRAY (IT KEEPS CHECKING GITHUB)  //  TRAY OR LOGO RIGHT-CLICK: POWER OFF" });
            b.Children.Add(Note(Prefs.Value.CloseToTray
                ? "X hides Atlas to the tray; right-click the tray icon or the ATLAS logo → Power off to quit. Starting with Windows goes straight to the tray."
                : "X quits Atlas (with helpers running, the choice below decides). Starting with Windows opens it minimized."));
            b.Children.Add(Cz.Mono("CLOSING WHILE HELPERS RUN", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 8)));
            var close = new WrapPanel();
            foreach (var (id, label, glyph) in new[] { ("ask", "ASK", "\uE897"), ("stop", "STOP ALL & EXIT", "\uE71A"), ("tray", "KEEP IN TRAY", "\uE70D") })
            {
                var v = id;
                close.Children.Add(new CzButton(label, () => { Prefs.Save(p => p.CloseWithWork = v); BuildSettings(); }, glyph, primary: Prefs.Value.CloseWithWork == v) { Margin = new Thickness(0, 0, 8, 8) });
            }
            b.Children.Add(close);
            b.Children.Add(Note("Helpers always stop if Atlas itself stops - nothing is left running behind your back."));

            }
            if (tab == "lab")
            {
            // ---------------- THE LAB
            b.Children.Add(Section("The Lab", OneDriveOn ? "ONEDRIVE  //  SIGNED IN" : "ONEDRIVE  //  NOT SIGNED IN"));
            b.Children.Add(LabSetup(() => { if (_drawerOpen) BuildSettings(); }));
            b.Children.Add(Cz.Mono("SOURCE FOLDER (SOFTWARE PROJECTS)", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 6)));
            b.Children.Add(Cz.Mono(ProjectsRoot.ToUpperInvariant(), 11.5, "CzTextBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 4); }));
            b.Children.Add(Note("Where code lives: every software project here is a card under SOFTWARE. Never inside OneDrive."));
            b.Children.Add(LabV2Settings());

            }
            if (tab == "lab")
            {
            // ---------------- GITHUB (2.17)
            b.Children.Add(Section("GitHub", LabSettings.Current.SoftwareOnGitHub ? "CODE PROJECTS GO ON GITHUB TOO" : "ONLY WHEN YOU PUBLISH"));
            b.Children.Add(GitHubSettings());

            }
            if (tab == "lab")
            {
            // ---------------- THE ATLAS AGENT (2.17)
            b.Children.Add(Section("Atlas agent", Agent.Alive() ? "RUNNING" : "NOT RUNNING"));
            b.Children.Add(AgentSettings());

            }
            if (tab == "places")
            {
            // ---------------- LOCATIONS (2.1.0)
            b.Children.Add(Section("Codex and Warehouse", Prefs.Value.CodexAuto ? "THE CODEX FOLLOWS ITS FOLDER" : "WHERE THEY ARE"));
            b.Children.Add(CabinetSettings());

            }
            if (tab == "connect")
            {
            // ---------------- GOOGLE TASKS
            b.Children.Add(Section("Google Tasks", Cabinet.GoogleTasks.SignedIn ? "SIGNED IN" : "NOT SIGNED IN"));
            b.Children.Add(GoogleSettings());

            }
            if (tab == "storage")
            {
            // ---------------- BACKUPS (2.6.0)
            b.Children.Add(BackupSettings());

            }
            if (tab == "connect")
            {
            // ---------------- LOCAL AI (2.4.0)
            b.Children.Add(Section("Local AI", "TITLES FOR IDEAS AND NOTES"));
            b.Children.Add(AiSettings());

            }
            if (tab == "graphics")
            {
            // ---------------- VISUALS
            bool remote = Visuals.Remote;
            b.Children.Add(Section("Visuals", (remote ? "REMOTE DESKTOP" : "THIS PC") + "  //  " + Visuals.Level.ToString().ToUpperInvariant()));
            foreach (var (isRemote, label) in new[] { (false, "ON THIS PC"), (true, "OVER REMOTE DESKTOP") })
            {
                var now = isRemote == remote;
                b.Children.Add(Cz.Mono(label + (now ? "   ◂ NOW" : ""), 10, now ? "CzAccentBrush" : "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 8)));
                var cur = Visuals.Parse(isRemote ? Prefs.Value.VisualsRemote : Prefs.Value.VisualsLocal, isRemote ? VisualLevel.Eco : VisualLevel.Full);
                var row = new WrapPanel();
                foreach (var (lv, tip) in new[]
                {
                    (VisualLevel.Full, "EVERYTHING MOVES  //  GLOW  //  THE THEME'S OWN BACKDROP"),
                    (VisualLevel.Balanced, "AMBIENT MOTION AT 12 FPS  //  FEWER SPARKS  //  ATLAS'S BACKDROP"),
                    (VisualLevel.Eco, "NOTHING MOVES ON ITS OWN  //  NO GLOW  //  STATUS LIGHTS STILL BREATHE, SLOWLY"),
                    (VisualLevel.Static, "NOTHING MOVES AT ALL  //  NO GLOW"),
                })
                {
                    var v = lv; var r = isRemote;
                    row.Children.Add(new CzButton(v.ToString().ToUpperInvariant(), () => { Visuals.Set(r, v); BuildSettings(); }, null, primary: cur == v, tip: tip) { Margin = new Thickness(0, 0, 8, 8) });
                }
                b.Children.Add(row);
            }
            b.Children.Add(new CzToggle(Prefs.Value.HexFloor, on => { Prefs.Save(p => p.HexFloor = on); Visuals.Poke(); }, "Hex floor") { Margin = new Thickness(0, 8, 0, 4), ToolTip = "THE HEX LATTICE ON ATLAS'S WINDOW FLOOR (A THEME'S OWN BACKDROP, AT FULL, BRINGS ITS OWN)" });
            b.Children.Add(new CzToggle(Prefs.Value.ReduceMotion, on => { Prefs.Save(p => p.ReduceMotion = on); Visuals.Poke(); }, "Reduce motion") { Margin = new Thickness(0, 4, 0, 4) });
            b.Children.Add(Note("Remote Desktop draws Atlas on the CPU, so every animated frame and glow costs heat there. FULL: everything. BALANCED: ambient motion slowed, fewer sparks. ECO: nothing moves on its own and no glow; hovers, drawers and status lights still respond. STATIC: nothing moves. Whatever the level, ambient motion stops while Atlas is minimized, in the tray, locked or its remote session is disconnected."));

            }
            if (tab == "places")
            {
            // ---------------- FOLDERS
            b.Children.Add(Section("Source folders", Prefs.Value.Roots.Count + Prefs.Value.Extra.Count + " FOLDERS"));
            b.Children.Add(Note("Where your code lives, like Documents for files: every software project (a git folder, or one with a catalyzer.json) in these is a card under SOFTWARE. The first is where new code projects go. 'archives' is never scanned."));
            var rootsNow = Prefs.Value.Roots.ToList();
            for (int ri = 0; ri < rootsNow.Count; ri++)
            {
                var r = rootsNow[ri];
                b.Children.Add(PathRow(r, ri == 0 ? "NEW" : "SCAN", () => { Prefs.Save(p => p.Roots.Remove(r)); _board.Rescan(); BuildSettings(); }));
                if (ri > 0) b.Children.Add(new CzButton("NEW CODE PROJECTS GO HERE", () => { Prefs.Save(p => { p.Roots.Remove(r); p.Roots.Insert(0, r); }); _board.Rescan(); BuildSettings(); }, "\uE8FB", height: 24) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(64, 0, 0, 6) });
            }
            foreach (var r in Prefs.Value.Extra.ToList()) b.Children.Add(PathRow(r, "PROJECT", () => { Prefs.Save(p => p.Extra.Remove(r)); _board.Rescan(); BuildSettings(); }));
            var addRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            addRow.Children.Add(new CzButton("ADD FOLDER", () => { AddFolder(); BuildSettings(); }, "") { Margin = new Thickness(0, 0, 8, 0) });
            addRow.Children.Add(new CzButton("BRING THEM ALL IN…", BringThemIn, "\uE896", tip: "EVERY SOFTWARE PROJECT HERE: INTO THE LAB AND ONTO GITHUB, LOOKED OVER FIRST (HubWindow.BringIn.cs)") { Margin = new Thickness(0, 0, 8, 0) });
            if (Prefs.Value.Hidden.Count > 0)
                addRow.Children.Add(new CzButton("SHOW " + Prefs.Value.Hidden.Count + " HIDDEN", () => { Prefs.Save(p => p.Hidden.Clear()); _board.Rescan(); BuildSettings(); }, ""));
            b.Children.Add(addRow);

            }
            if (tab == "graphics")
            {
            // ---------------- THEME
            b.Children.Add(Section("Theme", ThemeService.I.All.Count + " THEMES"));
            var themes = new WrapPanel();
            foreach (var t in ThemeService.I.All)
            {
                var th = t;
                themes.Children.Add(ThemeChip(th));
            }
            b.Children.Add(themes);
            b.Children.Add(Note("Plugins can bring themes (the Nexus plugin follows your live Nexus theme)."));

            }
            if (tab == "plugins")
            {
            // ---------------- PLUGINS
            b.Children.Add(Section("Plugins", (host?.Plugins.Count(p => p.Running) ?? 0) + " RUNNING"));
            if (host == null || host.Plugins.Count == 0) b.Children.Add(Note("No plugins yet. A plugin is a .dll built on Atlas.Sdk (docs\\PLUGINS.md)."));
            else foreach (var p in host.Plugins) b.Children.Add(PluginRow(p));
            var prow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            prow.Children.Add(new CzButton("ADD / IMPORT", ImportPlugin, "", primary: true, tip: "A PLUGIN .DLL (ITS FOLDER COMES ALONG) OR A .ZIP") { Margin = new Thickness(0, 0, 8, 8) });
            prow.Children.Add(new CzButton("PLUGINS FOLDER", () => { Directory.CreateDirectory(PluginHost.UserFolder); Launch.Shell("explorer.exe", "\"" + PluginHost.UserFolder + "\""); }, "") { Margin = new Thickness(0, 0, 8, 8) });
            if (_restartNeeded) prow.Children.Add(new CzButton("RESTART ATLAS", Restart, "", tip: "PLUGIN CHANGES TAKE EFFECT AFTER A RESTART") { Margin = new Thickness(0, 0, 8, 8) });
            b.Children.Add(prow);
            if (_restartNeeded) b.Children.Add(Note("Plugin changes take effect after a restart."));

            }
            if (tab == "about")
            {
            // ---------------- ABOUT
            b.Children.Add(Section("About"));
            b.Children.Add(Cz.Mono("ATLAS  V" + (host?.AppVersion ?? "0.1") + "   //   PLUGIN API " + Api.Version, 11, "CzTextDimBrush"));
            var about = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            about.Children.Add(new CzButton("LOG", () => Launch.Shell("explorer.exe", "\"" + System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atlas") + "\""), "") { Margin = new Thickness(0, 0, 8, 8) });
            about.Children.Add(new CzButton("SETTINGS FILE", () => Launch.Shell("explorer.exe", "\"" + Prefs.Folder + "\""), "") { Margin = new Thickness(0, 0, 8, 8) });
            b.Children.Add(about);
                    }
        }

        private FrameworkElement PathRow(string path, string kind, Action remove)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2), Height = 28 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var k = Cz.Mono(kind, 9.5, "CzAccentBrush"); k.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(k);
            var t = Cz.Mono(path.ToUpperInvariant(), 10.5, "CzTextBrush"); t.VerticalAlignment = VerticalAlignment.Center; t.ToolTip = path; Grid.SetColumn(t, 1); g.Children.Add(t);
            var x = new CzIconButton("", remove, "REMOVE", 26, 10); Grid.SetColumn(x, 2); g.Children.Add(x);
            return g;
        }

        private FrameworkElement ThemeChip(AtlasTheme t)
        {
            bool on = Cz.T.Id == t.Id;
            var g = new Grid { Width = 140, Height = 66, Margin = new Thickness(0, 0, 10, 10), Cursor = Cursors.Hand, Background = Brushes.Transparent, ToolTip = t.Name + "  //  FROM " + t.Source.ToUpperInvariant() };
            var glass = new Glass { Cut = 8, Tint = t.Accent, Lit = on ? 1 : 0 };
            g.Children.Add(glass);
            var sp = new StackPanel { Margin = new Thickness(12, 9, 10, 8) };
            var swatch = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            foreach (var c in new[] { t.Bg1, t.Accent, t.Select, t.Text })
                swatch.Children.Add(new Rectangle { Width = 16, Height = 8, Margin = new Thickness(0, 0, 4, 0), Fill = c.Brush(), Stroke = t.PanelEdge.Brush(), StrokeThickness = 0.6 });
            sp.Children.Add(swatch);
            var n = Cz.Text(t.Name.ToUpperInvariant(), 12, on ? "CzSelectBrush" : "CzTextBrush", "CzFontHead", FontWeights.SemiBold); sp.Children.Add(n);
            sp.Children.Add(Cz.Mono(t.Source.ToUpperInvariant(), 9, "CzTextFaintBrush"));
            g.Children.Add(sp);
            g.MouseEnter += (s, e) => { if (!on) glass.Lit = 0.5; };
            g.MouseLeave += (s, e) => { if (!on) glass.Lit = 0; };
            g.MouseLeftButtonUp += (s, e) => { ThemeService.I.Apply(t.Id); BuildSettings(); };
            return g;
        }

        private FrameworkElement PluginRow(PluginInfo p)
        {
            var g = new Grid { Margin = new Thickness(0, 4, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var tg = new CzToggle(p.On && p.Error == null, on => { if (p.Id == null) return; PluginHost.I.Switch(p, on); _restartNeeded = true; BuildSettings(); }) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 12, 0) };
            if (p.Error != null) tg.IsEnabled = false;
            g.Children.Add(tg);
            var sp = new StackPanel();
            var name = new StackPanel { Orientation = Orientation.Horizontal };
            name.Children.Add(Cz.Text(p.Name ?? "?", 14, "CzTextBrush", "CzFontHead", FontWeights.SemiBold));
            var meta = Cz.Mono("   V" + (p.Version ?? "?") + (p.Author != null ? "  //  " + p.Author.ToUpperInvariant() : "") + "  //  " + (p.Bundled ? "BUNDLED" : "ADDED") + (p.Running ? "  //  RUNNING" : ""), 9.5, p.Running ? "CzOkBrush" : "CzTextFaintBrush");
            meta.VerticalAlignment = VerticalAlignment.Center;
            name.Children.Add(meta);
            sp.Children.Add(name);
            if (!string.IsNullOrWhiteSpace(p.Description)) { var d = Cz.Text(p.Description, 12, "CzTextDimBrush"); d.TextWrapping = TextWrapping.Wrap; d.TextTrimming = TextTrimming.None; d.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(d); }
            if (p.Error != null) { var e = Cz.Text(p.Error, 11.5, "CzWarnBrush"); e.TextWrapping = TextWrapping.Wrap; e.TextTrimming = TextTrimming.None; sp.Children.Add(e); }
            var f = Cz.Mono(p.Folder.ToUpperInvariant(), 9, "CzTextFaintBrush"); f.ToolTip = p.Folder; f.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(f);
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            return g;
        }

        private void ImportPlugin()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "A Atlas plugin", Filter = "Atlas plugin (*.dll;*.zip)|*.dll;*.zip" };
            if (d.ShowDialog(this) != true) return;
            if (PluginHost.I.Import(d.FileName) != null) { _restartNeeded = true; Say("PLUGIN ADDED  //  RESTART TO LOAD IT"); BuildSettings(); }
        }

        private void Restart()
        {
            try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false }); } catch (Exception ex) { Log.Write("restart: " + ex.Message, show: true); return; }
            _exiting = true;
            Application.Current.Shutdown();
        }
    }
}
