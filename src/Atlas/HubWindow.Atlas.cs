using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atlas.Index;
using Atlas.Cabinet;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// ATLAS, the front end to Me (Aaron, 2026-12-06: "Atlas(Codex, Atlas(Codifier), Warehouse)"): the first tab.
    /// FIND ANYTHING (the header search: names everywhere, the text inside notes and lists), BROWSE (every home, one
    /// click into it) and STORAGE HEALTH (sizes, what's only in the cloud, newest backups, possible duplicates). The
    /// index is built in the background when Atlas opens (AtlasIndex.Scan) and refreshed on REFRESH or after 10 minutes.
    /// </summary>
    public sealed partial class HubWindow
    {
        private List<AtlasFile> _atlasFiles;
        private DateTime _atlasAt;
        private bool _atlasBusy, _dupBusy;
        private List<DupGroup> _dups;
        private List<AtlasHit> _hits;
        private string _hitsFor;
        private CancellationTokenSource _findCts;

        private List<AtlasHome> AtlasHomes()
        {
            var l = new List<AtlasHome>();
            void Add(string name, string group, string path, bool namesOnly = false)
            {
                if (string.IsNullOrEmpty(path) || l.Any(h => string.Equals(h.Path, path, StringComparison.OrdinalIgnoreCase))) return;
                l.Add(new AtlasHome { Name = name, Group = group, Path = path, NamesOnly = namesOnly });
            }
            Add("IDEAS", "CODEX", PlacePath(Locations.Place.Ideas));
            Add("NOTES", "CODEX", PlacePath(Locations.Place.Notes));
            Add("LISTS", "CODEX", PlacePath(Locations.Place.Lists));
            Add("THE LAB", "CATALYZER", LabNow.Local());
            Add("CODE ON THIS PC", "SOFTWARE", ProjectsRoot, namesOnly: true);
            Add("THE WAREHOUSE", "WAREHOUSE", WarehousePath);
            return l;
        }

        private void EnsureAtlasIndex(bool force = false)
        {
            if (_atlasBusy) return;   // (offline too: reading local folders touches no network)
            if (!force && _atlasFiles != null && DateTime.Now - _atlasAt < TimeSpan.FromMinutes(10)) return;
            _atlasBusy = true;
            var homes = AtlasHomes();
            Task.Run(() =>
            {
                List<AtlasFile> files = null;
                try { files = AtlasIndex.Scan(homes); } catch (Exception ex) { Log.Write("atlas index: " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    _atlasBusy = false;
                    if (files != null) { _atlasFiles = files; _atlasAt = DateTime.Now; _hits = null; _hitsFor = null; _dups = null; }
                    if (Tab == "atlas") BuildPane();
                }));
            });
        }

        private void AtlasPane()
        {
            EnsureAtlasIndex();
            var head = new StackPanel { Margin = new Thickness(0, 2, 0, 12) };
            head.Children.Add(Cz.Head("ATLAS", 24, "CzTextBrush"));
            head.Children.Add(Cz.Mono("THE FRONT END TO ME  //  CODEX  ·  CATALYZER (THE LAB + SOFTWARE)  ·  THE WAREHOUSE", 10.5, "CzAccentBrush"));
            _pane.Children.Add(head);
            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            bar.Children.Add(new CzButton(_atlasBusy ? "INDEXING..." : "REFRESH", () => { EnsureAtlasIndex(force: true); BuildPane(); }, "", height: 30, tip: "READ EVERY HOME AGAIN  //  NAMES, SIZES, CLOUD OR ON THIS PC") { Margin = new Thickness(0, 0, 8, 6) });
            var meName = MeFolder();
            if (meName != null) bar.Children.Add(new CzButton("OPEN ME", () => PluginHost.I?.OpenFolder(meName), "", height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            if (InboxBadge() is FrameworkElement ib) _pane.Children.Add(ib);   // projects started remotely, waiting
            var f = _atlasFiles;
            _pane.Children.Add(Cz.Mono(f == null ? "INDEXING EVERY HOME..." : f.Count.ToString("N0") + " FILES  ·  " + AtlasIndex.Size(f.Sum(x => x.Size)) + "  ·  INDEXED " + _atlasAt.ToString("HH:mm") + (_atlasBusy ? "  ·  REFRESHING..." : "") + "  //  TYPE IN SEARCH (CTRL+F) TO FIND ANYTHING", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 14)));
            var q = _search.Text.Trim();
            if (q != "") { AtlasFind(q); return; }
            AtlasBrowse();
            MachinesSection();
            AtlasHealth();
        }

        /// <summary>Me: the folder that holds the Lab and the File Cabinet (their common parent), if they share one.</summary>
        private string MeFolder()
        {
            var lab = LabNow.Local(); var notes = PlacePath(Locations.Place.Notes);
            if (lab == null || notes == null) return null;
            var a = Path.GetDirectoryName(lab.TrimEnd('\\'));
            var b = Path.GetDirectoryName(Path.GetDirectoryName(notes.TrimEnd('\\')) ?? "");
            return a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase) ? a : a;
        }

        private static FrameworkElement Section(string text) =>
            Cz.Mono(text, 11, "CzSelectBrush").Also(t => t.Margin = new Thickness(0, 14, 0, 8));

        // ------------------------------------------------------------------ FIND ANYTHING

        private void AtlasFind(string q)
        {
            if (_atlasFiles == null) { _pane.Children.Add(Cz.Text("Indexing first, a moment...", 13, "CzTextFaintBrush")); return; }
            if (_hitsFor != q)
            {
                _findCts?.Cancel(); var cts = _findCts = new CancellationTokenSource();
                var files = _atlasFiles;
                Task.Run(async () =>
                {
                    try { await Task.Delay(220, cts.Token); var hits = AtlasIndex.Find(files, q, 200, cts.Token); await Dispatcher.InvokeAsync(() => { if (cts.IsCancellationRequested) return; _hits = hits; _hitsFor = q; if (Tab == "atlas") BuildPane(); }); }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { Log.Write("atlas find: " + ex.Message); }
                });
                _pane.Children.Add(Cz.Text("Looking everywhere for \"" + q + "\"...", 13, "CzTextFaintBrush"));
                return;
            }
            var hs = _hits ?? new List<AtlasHit>();
            _pane.Children.Add(Section(hs.Count == 0 ? "NOTHING FOUND FOR \"" + q.ToUpperInvariant() + "\"" : hs.Count + (hs.Count >= 200 ? "+" : "") + " FOUND FOR \"" + q.ToUpperInvariant() + "\"  //  NAMES FIRST, THEN INSIDE NOTES AND LISTS"));
            foreach (var h in hs) _pane.Children.Add(HitRow(h));
        }

        private FrameworkElement HitRow(AtlasHit h)
        {
            var f = h.File;
            var g = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 1, 0, 1), MinHeight = 38 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var where = Cz.Mono(f.Group + "\n" + f.Home, 9, "CzAccentBrush"); where.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(where);
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(Cz.Text(f.Name, 13.5, "CzTextBrush").Also(t => t.TextTrimming = TextTrimming.CharacterEllipsis));
            var sub = h.Snippet ?? Path.GetDirectoryName(f.Path);
            mid.Children.Add(Cz.Text(sub, 11, h.Snippet != null ? "CzTextDimBrush" : "CzTextFaintBrush").Also(t => t.TextTrimming = TextTrimming.CharacterEllipsis));
            Grid.SetColumn(mid, 1); g.Children.Add(mid);
            var meta = Cz.Mono((f.CloudOnly ? "CLOUD  ·  " : "") + AtlasIndex.Size(f.Size) + "  ·  " + f.Modified.ToString("yyyy-MM-dd"), 9.5, "CzTextFaintBrush");
            meta.VerticalAlignment = VerticalAlignment.Center; meta.Margin = new Thickness(10, 0, 4, 0);
            var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0) }; right.Children.Add(OpensChip(f.Path)); right.Children.Add(meta);
            Grid.SetColumn(right, 2); g.Children.Add(right);
            var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.45 };
            line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 3); g.Children.Add(line);
            g.ToolTip = f.Path;
            g.MouseLeftButtonUp += (s, a) => OpenDoc(f.Path);
            g.MouseRightButtonUp += (s, a) => new CzMenu().Show(g, f.Name.ToUpperInvariant(), new List<CzMenu.Item>
            {
                new CzMenu.Item { Text = OpensInside(f.Path) ? "Open in Atlas" : "Open", Click = () => OpenDoc(f.Path) },
                new CzMenu.Item { Text = "Open in its Windows app", Click = () => Launch.Shell(f.Path, null) },
                new CzMenu.Item { Text = "Show in Explorer", Click = () => Launch.Shell("explorer.exe", "/select,\"" + f.Path + "\"") },
                new CzMenu.Item { Text = "Copy path", Click = () => { try { Clipboard.SetText(f.Path); } catch { } } },
            });
            return g;
        }

        // ------------------------------------------------------------------ BROWSE

        private void AtlasBrowse()
        {
            _pane.Children.Add(Section("BROWSE"));
            var f = _atlasFiles ?? new List<AtlasFile>();
            int Count(string home, params string[] ext) => f.Count(x => x.Home == home && (ext.Length == 0 || ext.Contains(x.Ext)));
            var row = new WrapPanel();
            void Card(string group, string title, string detail, string glyph, Action go)
            {
                var b = new CzButton(group + "  ·  " + title, go, glyph, height: 40, tip: detail.ToUpperInvariant()) { Margin = new Thickness(0, 0, 10, 10), MinWidth = 210 };
                row.Children.Add(b);
            }
            void Go(string tab, Action<PrefsData> also = null) { Prefs.Save(x => { x.Tab = tab; also?.Invoke(x); }); BuildTabBar(); RebuildButtons(); Filter(); }
            Card("CODEX", "IDEAS " + Count("IDEAS", ".md"), "your ideas, one .md each", "", () => Go("cabinet", x => x.CabinetSub = "ideas"));
            Card("CODEX", "NOTES " + Count("NOTES", ".md"), "notes, one .md each", "", () => Go("cabinet", x => x.CabinetSub = "notes"));
            Card("CODEX", "LISTS " + Count("LISTS", ".md", ".csv", ".xlsx"), "lists (.md) and tables (.csv, .xlsx)", "", () => Go("cabinet", x => x.CabinetSub = "lists"));
            var items = LabItems;
            Card("CATALYZER", "THE LAB " + items.Count, "every project, every type", "", () => Go("lab", x => x.LabSub = "all"));
            Card("SOFTWARE", "CODE " + items.Count(i => i.IsCode) + " IN THE LAB", "software projects: git, the link, helpers, installs", "", () => Go("lab", x => x.LabSub = "software"));
            var wh = WarehousePath;
            Card("WAREHOUSE", "FINISHED WORK", wh != null && Directory.Exists(wh) ? string.Join(", ", Categories(wh)) : "not chosen yet", "", () => Go("warehouse"));
            _pane.Children.Add(row);
        }

        // ------------------------------------------------------------------ STORAGE HEALTH

        private void AtlasHealth()
        {
            _pane.Children.Add(Section("STORAGE HEALTH"));
            if (_atlasFiles == null) { _pane.Children.Add(Cz.Text("Indexing...", 12.5, "CzTextFaintBrush")); return; }
            var homes = AtlasHomes();
            foreach (var h in AtlasIndex.Health(_atlasFiles, homes)) _pane.Children.Add(HealthRow(h));
            var dupBar = new WrapPanel { Margin = new Thickness(0, 14, 0, 6) };
            dupBar.Children.Add(new CzButton(_dupBusy ? "LOOKING FOR DUPLICATES..." : _dups == null ? "FIND POSSIBLE DUPLICATES" : "LOOK AGAIN", FindDuplicates, "", height: 30,
                tip: "FILES OF 1 MB+ ON THIS PC WITH THE SAME SIZE AND FINGERPRINT  //  CLOUD-ONLY FILES ARE NEVER OPENED  //  NOTHING IS EVER DELETED") { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(dupBar);
            if (_dups != null)
            {
                if (_dups.Count == 0) _pane.Children.Add(Cz.Text("No duplicates of 1 MB or more on this PC.", 12.5, "CzOkBrush"));
                else
                {
                    _pane.Children.Add(Cz.Mono(_dups.Count + " GROUP(S)  ·  " + AtlasIndex.Size(_dups.Sum(d => d.Wasted)) + " IN EXTRA COPIES  //  CLICK A FILE TO SEE IT IN EXPLORER", 10, "CzWarnBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 6)));
                    foreach (var d in _dups.Take(40))
                    {
                        var box = new StackPanel { Margin = new Thickness(0, 4, 0, 8) };
                        box.Children.Add(Cz.Mono(AtlasIndex.Size(d.Size) + "  ×" + d.Files.Count, 10, "CzAccentBrush"));
                        foreach (var x in d.Files)
                        {
                            var xx = x;
                            var t = Cz.Text(x.Home + "  ·  " + x.Path, 11.5, "CzTextDimBrush"); t.Cursor = Cursors.Hand; t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = x.Path;
                            t.MouseLeftButtonUp += (s, a) => Launch.Shell("explorer.exe", "/select,\"" + xx.Path + "\"");
                            box.Children.Add(t);
                        }
                        _pane.Children.Add(box);
                    }
                }
            }
        }

        private FrameworkElement HealthRow(HomeHealth h)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            var name = new StackPanel();
            name.Children.Add(Cz.Text(h.Name, 13.5, "CzTextBrush"));
            name.Children.Add(Cz.Mono(h.Group, 9, "CzAccentBrush"));
            g.Children.Add(name);
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (!h.Exists) mid.Children.Add(Cz.Text("Not set or not there: " + (string.IsNullOrEmpty(h.Path) ? "choose it in Settings" : h.Path), 12, "CzWarnBrush"));
            else
            {
                mid.Children.Add(Cz.Text(AtlasIndex.Size(h.Bytes) + "  ·  " + h.Files.ToString("N0") + " files" + (h.Newest > DateTime.MinValue ? "  ·  last change " + h.Newest.ToString("yyyy-MM-dd") : ""), 12.5, "CzTextDimBrush"));
                // on this PC vs only in the cloud
                double frac = h.Bytes > 0 ? (double)h.LocalBytes / h.Bytes : 1;
                var track = new Grid { Height = 6, Margin = new Thickness(0, 5, 24, 0), HorizontalAlignment = HorizontalAlignment.Stretch };
                var bg = new Border { CornerRadius = new CornerRadius(3) }; bg.SetResourceReference(Border.BackgroundProperty, "CzLineBrush"); track.Children.Add(bg);
                var fill = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
                fill.SetResourceReference(Border.BackgroundProperty, frac >= 0.999 ? "CzOkBrush" : "CzAccentBrush");
                track.SizeChanged += (s, a) => fill.Width = Math.Max(2, a.NewSize.Width * frac);
                track.Children.Add(fill);
                mid.Children.Add(track);
            }
            Grid.SetColumn(mid, 1); g.Children.Add(mid);
            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (h.Exists)
            {
                bool codex = h.Group == "CODEX";
                right.Children.Add(Cz.Mono(h.CloudBytes == 0 ? "ALL ON THIS PC" : AtlasIndex.Size(h.CloudBytes) + " ONLY IN THE CLOUD", 9.5, h.CloudBytes == 0 ? "CzOkBrush" : (codex || h.Group == "CATALYZER") ? "CzWarnBrush" : "CzTextFaintBrush")
                    .Also(t => t.ToolTip = h.CloudBytes > 0 && (codex || h.Group == "CATALYZER") ? "CODEX AND THE LAB WORK BEST KEPT ON THIS PC  //  ONEDRIVE: RIGHT-CLICK THE FOLDER → ALWAYS KEEP ON THIS DEVICE" : null));
                if (codex)
                {
                    var b = h.LastBackup;
                    bool old = b == null || DateTime.Now - b.Value > TimeSpan.FromDays(8);
                    right.Children.Add(Cz.Mono(b == null ? "NO BACKUP YET" : "BACKED UP " + b.Value.ToString("yyyy-MM-dd"), 9.5, old ? "CzWarnBrush" : "CzOkBrush"));
                }
            }
            Grid.SetColumn(right, 2); g.Children.Add(right);
            g.Cursor = Cursors.Hand; g.ToolTip = h.Path;
            g.MouseLeftButtonUp += (s, a) => { if (h.Exists) PluginHost.I?.OpenFolder(h.Path); };
            return g;
        }

        private void FindDuplicates()
        {
            if (_dupBusy || _atlasFiles == null) return;
            _dupBusy = true; BuildPane();
            var files = _atlasFiles;
            Task.Run(() =>
            {
                List<DupGroup> d = null;
                try { d = AtlasIndex.Duplicates(files); } catch (Exception ex) { Log.Write("atlas duplicates: " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(() => { _dupBusy = false; _dups = d ?? new List<DupGroup>(); if (Tab == "atlas") BuildPane(); }));
            });
        }
    }
}
