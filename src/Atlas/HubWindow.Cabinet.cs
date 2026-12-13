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
using Atlas.Cabinet;
using Atlas.Lab;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// The File Cabinet and The Warehouse tabs (spec revision 2026-11-30 20:49): plain files in plain folders, shown as
    /// lists you can search, open and add to. Ideas and Notes are one .md each (<see cref="CabinetFiles"/>); Lists are
    /// bare-bones for now; The Warehouse shows each category folder's contents. Google Tasks feeds Ideas and Notes
    /// (<see cref="GoogleTasks"/>). Thin on purpose: Atlas is one window onto these folders, not their owner.
    /// </summary>
    public sealed partial class HubWindow
    {
        private readonly StackPanel _pane = new StackPanel { Margin = new Thickness(28, 6, 28, 20) };
        private readonly ScrollViewer _paneScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, Visibility = Visibility.Collapsed };
        private readonly Dictionary<string, (DateTime at, DateTime dirTime, List<CabinetFiles.Entry> list)> _cabCache = new Dictionary<string, (DateTime, DateTime, List<CabinetFiles.Entry>)>(StringComparer.OrdinalIgnoreCase);
        private bool _gtBusy;

        private void InitCabinet()
        {
            _paneScroll.Content = _pane;
            GoogleTasks.ClientId = Prefs.Value.GoogleClientId; GoogleTasks.ClientSecret = Prefs.Value.GoogleClientSecret;
            Marks.Set(Prefs.Value.FolderMarks, Prefs.Value.OldMarks);
            LocalAi.Endpoint = string.IsNullOrWhiteSpace(Prefs.Value.AiEndpoint) ? LocalAi.DefaultEndpoint : Prefs.Value.AiEndpoint;
            LocalAi.Model = string.IsNullOrWhiteSpace(Prefs.Value.AiModel) ? LocalAi.DefaultModel : Prefs.Value.AiModel;
        }

        /// <summary>Title maker for imports and RETITLE: the local AI when it's on and ready, else the fallback.</summary>
        private async Task<Func<string, Task<Titles.Named>>> Namer()
        {
            if (!Prefs.Value.AiOn || !await LocalAi.Ready()) return text => Task.FromResult(Titles.Fallback(text));
            var client = LocalAi.Client(); var model = LocalAi.Model;
            return text => Titles.Name(client, model, text);
        }

        private bool _retitling;
        /// <summary>RETITLE: Tasks ideas / notes without a model-made title get one; the full text stays in the body.</summary>
        private void RetitleDialog(Locations.Place place)
        {
            var folder = PlacePath(place);
            if (_retitling || folder == null || !Directory.Exists(folder)) return;
            var todo = CabinetFiles.List(folder).Where(CabinetFiles.NeedsTitle).ToList();
            if (todo.Count == 0) { Say("NOTHING TO RETITLE  //  EVERY GOOGLE TASKS " + (place == Locations.Place.Ideas ? "IDEA" : "NOTE") + " HAS A SHORT TITLE"); return; }
            var d = Dialog("Retitle " + todo.Count + " " + (place == Locations.Place.Ideas ? "ideas" : "notes"), 620, onEsc: null);
            d.Body.Children.Add(Para("These came from Google Tasks with the whole text as their title. Each gets a short title (1–4 words, at most 30 characters) from the local AI, and its file is renamed to it. The full text you wrote moves into the body word for word; the id stays the same, so attachments stay linked. A checked backup zip is made first. Imports from your old files keep their own titles.", 13));
            d.Body.Children.Add(Cz.Mono(("FOR EXAMPLE: " + string.Join("  ·  ", todo.Take(3).Select(e => e.Title.Length > 40 ? e.Title.Substring(0, 40) + "…" : e.Title))).ToUpperInvariant(), 10, "CzTextDimBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 8, 0, 0); }));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("BACK UP AND RETITLE", () => { d.Close(); _ = Retitle(place, folder, todo); }, "", primary: true));
        }

        private async Task Retitle(Locations.Place place, string folder, List<CabinetFiles.Entry> todo)
        {
            _retitling = true; ShowTab();
            try
            {
                Say("BACKING UP " + place.ToString().ToUpperInvariant() + " FIRST...");
                var b = await Task.Run(() => CabinetFiles.Backup(folder));
                Log.Write("backed up " + b.Files + " file(s) → " + Path.GetFileName(b.Zip) + " before RETITLE", show: true);
                var namer = await Namer();
                int ok = 0, auto = 0, failed = 0;
                foreach (var e in todo)
                {
                    try
                    {
                        var n = await namer(CabinetFiles.TextOf(e));
                        await Task.Run(() => CabinetFiles.Retitle(e.Path, n));
                        if (n.By == "ai") ok++; else auto++;
                        if ((ok + auto) % 10 == 0) Say("RETITLING  " + (ok + auto) + " / " + todo.Count + "...");
                    }
                    catch (Exception ex) { failed++; Log.Write("retitle " + Path.GetFileName(e.Path) + ": " + ex.Message); }
                }
                Log.Write("retitled " + ok + " with the local AI" + (auto > 0 ? ", " + auto + " with a stand-in title (AI off: RETITLE again later)" : "") + (failed > 0 ? ", " + failed + " failed (see the log)" : ""), show: true);
            }
            catch (Exception ex) { Log.Write("retitle: " + ex.Message, show: true); }
            finally { _retitling = false; _cabCache.Remove(folder); ShowTab(); }
        }

        private bool _backingUp;
        private async void BackupPlace(Locations.Place place)
        {
            var folder = PlacePath(place);
            if (_backingUp || folder == null || !Directory.Exists(folder)) return;
            _backingUp = true; ShowTab();
            Say("BACKING UP " + place.ToString().ToUpperInvariant() + "...");
            try
            {
                var r = await System.Threading.Tasks.Task.Run(() => CabinetFiles.Backup(folder));
                Log.Write("backed up " + r.Files + " file(s) from " + place + " → " + Path.Combine(Marks.ArchiveFolderName, Path.GetFileName(r.Zip)) + " (" + (r.Bytes / 1024.0 / 1024.0).ToString("0.0") + " MB, checked)", show: true);
            }
            catch (Exception ex) { Log.Write("backup " + place + ": " + ex.Message, show: true); }
            finally { _backingUp = false; ShowTab(); }
        }

        /// <summary>--snapshot: sample lists in a temp folder (never Aaron's), and a list opened in the pane.</summary>
        internal void ListsForSnapshot(string open)
        {
            var dir = Path.Combine(Path.GetTempPath(), "atlas-snap-lists");
            if (!Directory.Exists(dir))
            {
                var shop = Lists.NewSimple(dir, "Shopping");
                Lists.EditSimple(shop, x => { foreach (var t in new[] { "eggs", "oat milk", "basil", "coffee filters" }) x.Items.Add(new Lists.Item { Text = t }); x.Items[1].Done = true; x.Items[2].Note = "the big bunch"; });
                Lists.NewSimple(dir, "Mom's favourite things");
                Directory.CreateDirectory(Path.Combine(dir, "Media"));
                var mv = Lists.NewColumns(Path.Combine(dir, "Media"), "My Movies", new[] { "Title", "Year", "Rating", "Notes" });
                foreach (var r in new[] { new[] { "Arrival", "2016", "9", "linguistics, aliens" }, new[] { "Interstellar", "2014", "9.5", "" }, new[] { "Dune: Part Two", "2024", "8.5", "rewatch in IMAX" } }) Data.Sheets.AddRow(mv, 0, r);
                Lists.WriteStyle(mv, new Lists.Style { Columns = { ["Rating"] = new Lists.ColumnStyle { Type = "number", Width = 8, Align = "right" }, ["Notes"] = new Lists.ColumnStyle { Width = 28 } } });
            }
            Prefs.Save(x => { x.Places["lists"] = dir; x.Tab = "cabinet"; x.CabinetSub = "lists"; });
            _listOpen = open == null ? null : Directory.GetFiles(dir, open, SearchOption.AllDirectories).FirstOrDefault(); _listTab = 0;
            CloseGit(); CloseNotes(); CloseFeed(); ClosePrompt(); Drawer(false);
            BuildTabBar(); RebuildButtons(); Filter();
        }

        /// <summary>--snapshot: show a main tab and sub-tab (in memory only; snapshots never write settings).</summary>
        internal void TabForSnapshot(string tab, string sub)
        {
            CloseGit(); CloseNotes(); CloseFeed(); ClosePrompt(); Drawer(false);
            Prefs.Save(x => { x.Tab = tab; if (tab == "cabinet") x.CabinetSub = sub; else if (tab == "lab") x.LabSub = sub; else x.WarehouseSub = sub; });
            BuildTabBar(); RebuildButtons(); Filter();
        }

        // ------------------------------------------------------------------ places

        private string PlacePath(Locations.Place p)
        {
            // "use my Codex folder as is": the Codex folder itself is Files, and Ideas / Notes / Lists are its folders by name
            if (Prefs.Value.CodexAuto && p != Locations.Place.Warehouse && CodexMaster() is string m)
                return p == Locations.Place.Files ? m : CodexChild(m, p.ToString());
            // FILES not chosen: the Codex folder itself
            if (p == Locations.Place.Files && !Prefs.Value.Places.ContainsKey(Locations.Key(p))) return CodexMaster();
            return Locations.Get(p, LabNow.Local(), Prefs.Value.Places, OneDrive.LocalRoot(Prefs.Value.LabDrive ?? "personal"));
        }
        private string WarehousePath => PlacePath(Locations.Place.Warehouse);

        private void ChoosePlace(Locations.Place p)
        {
            if (Prefs.Value.CodexAuto && p != Locations.Place.Warehouse) { Say("THE CODEX FOLLOWS ITS FOLDER  //  " + p.ToString().ToUpperInvariant() + " IS ITS " + p.ToString().ToUpperInvariant() + " FOLDER  //  SETTINGS → CODEX TO CHANGE THAT"); return; }
            var cur = PlacePath(p);
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = p + ": choose its folder", InitialDirectory = cur != null && Directory.Exists(cur) ? cur : OneDrive.LocalRoot(Prefs.Value.LabDrive ?? "personal") ?? "" };
            if (dlg.ShowDialog(this) != true) return;
            var stored = Locations.ToStored(dlg.FolderName, OneDrive.LocalRoot(Prefs.Value.LabDrive ?? "personal"));
            Prefs.Save(x => x.Places[Locations.Key(p)] = stored);
            Say(p.ToString().ToUpperInvariant() + "  //  " + dlg.FolderName.ToUpperInvariant());
            _cabCache.Clear();
            if (_drawerOpen) BuildSettings();
            RefreshAtlasRail();
            ShowTab();
        }

        // ------------------------------------------------------------------ which view shows

        /// <summary>The Lab tab shows cards; the File Cabinet and The Warehouse show their lists.</summary>
        private void ShowTab()
        {
            bool cards = Tab == "lab" && LabSub is not "groups" and not "remote";
            _scroll.Visibility = cards ? Visibility.Visible : Visibility.Collapsed;
            bool browse = FilesBrowserTab;
            _paneScroll.Visibility = cards || browse ? Visibility.Collapsed : Visibility.Visible;
            ShowDocuments(browse);
            if (!cards && !browse) BuildPane();
            PlaceInfo();   // 2.25: the info pane shows on the Lab's card tabs and GROUPS
        }

        private void BuildPane()
        {
            _pane.Children.Clear();
            if (Tab == "atlas") { AtlasPane(); return; }
            if (Tab == "lab") { if (LabSub == "groups") GroupsPane(); else if (LabSub == "remote") RemotePane(); return; }
            if (Tab == "cabinet")
            {
                var sub = Prefs.Value.CabinetSub ?? "ideas";
                if (sub == "files" && BrowserOn) { if (_filesHome || _browser == null) FilesHome(); return; }   // cards, else the browser layer (HubWindow.Documents.cs)
                if (sub == "notes") CabinetList(Locations.Place.Notes, "notes");
                else if (sub == "files") CodexFiles();
                else if (sub == "lists") ListsPane();
                else CabinetList(Locations.Place.Ideas, "ideas");
            }
            else WarehouseList();
        }

        private List<CabinetFiles.Entry> Cached(string folder)
        {
            DateTime dirTime = DateTime.MinValue;
            try { dirTime = Directory.GetLastWriteTimeUtc(folder); } catch { }
            if (_cabCache.TryGetValue(folder, out var c) && c.dirTime == dirTime && DateTime.Now - c.at < TimeSpan.FromSeconds(20)) return c.list;
            var list = CabinetFiles.List(folder);
            _cabCache[folder] = (DateTime.Now, dirTime, list);
            return list;
        }

        private bool Hit(CabinetFiles.Entry e, string q) => q == "" || e.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Body.Contains(q, StringComparison.OrdinalIgnoreCase) || (e.Category ?? "").Contains(q, StringComparison.OrdinalIgnoreCase);

        private void CabinetList(Locations.Place place, string what)
        {
            var folder = PlacePath(place);
            var bar = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            if (place == Locations.Place.Ideas) bar.Children.Add(new CzButton("NEW IDEA", () => NewEntryDialog(true), "", primary: true, height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            if (place == Locations.Place.Notes) bar.Children.Add(new CzButton("NEW NOTE", () => NewEntryDialog(false), "", primary: true, height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            if (place != Locations.Place.Lists)
                bar.Children.Add(new CzButton(_gtBusy ? "GOOGLE TASKS..." : "FROM GOOGLE TASKS", () => _ = ImportFromTasks(place == Locations.Place.Ideas), "", height: 30, tip: "SAVE EACH TASK HERE, READ IT BACK, THEN MARK IT DONE IN GOOGLE TASKS") { Margin = new Thickness(0, 0, 8, 6), IsEnabled = !_gtBusy });
            if (folder != null && Directory.Exists(folder) && place != Locations.Place.Lists)
                bar.Children.Add(new CzButton(_retitling ? "RETITLING..." : "RETITLE", () => RetitleDialog(place), "", height: 30, tip: "SHORT TITLES FROM THE LOCAL AI FOR GOOGLE TASKS ITEMS  //  THE FULL TEXT STAYS IN THE BODY") { Margin = new Thickness(0, 0, 8, 6), IsEnabled = !_retitling });
            if (folder != null && Directory.Exists(folder))
                bar.Children.Add(new CzButton(_backingUp ? "BACKING UP..." : "BACK UP", () => BackupPlace(place), "", height: 30, tip: "EVERYTHING IN " + what.ToUpperInvariant() + " (ATTACHMENTS TOO) INTO ONE CHECKED ZIP IN " + Marks.ArchiveFolderName.ToUpperInvariant() + "  //  NOTHING IS MOVED OR DELETED") { Margin = new Thickness(0, 0, 8, 6), IsEnabled = !_backingUp });
            if (folder != null) bar.Children.Add(new CzButton("OPEN FOLDER", () => { Directory.CreateDirectory(folder); PluginHost.I?.OpenFolder(folder); }, "", height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton("FOLDER…", () => ChoosePlace(place), "", height: 30, tip: "WHERE " + what.ToUpperInvariant() + " LIVE") { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            if (folder == null) { _pane.Children.Add(Cz.Text("Choose the folder for " + what + " first (FOLDER…), or set The Lab: " + what + " default to The File Cabinet\\" + place + " next to it.", 13.5, "CzTextFaintBrush")); return; }
            var all = Directory.Exists(folder) ? Cached(folder) : new List<CabinetFiles.Entry>();
            var q = _search.Text.Trim();
            var shown = all.Where(e => Hit(e, q)).ToList();
            _pane.Children.Add(Cz.Mono(folder.ToUpperInvariant() + "   //   " + (q == "" ? all.Count + " " + what.ToUpperInvariant() : shown.Count + " OF " + all.Count + " MATCH \"" + q.ToUpperInvariant() + "\""), 10, "CzTextFaintBrush").Also(t => { t.Margin = new Thickness(0, 0, 0, 8); t.TextTrimming = TextTrimming.CharacterEllipsis; }));
            if (all.Count == 0) { _pane.Children.Add(Cz.Text(place == Locations.Place.Lists ? "No lists here yet. Lists get their own view later (md and csv); for now this shows the folder's files." : "Nothing here yet: " + (place == Locations.Place.Ideas ? "NEW IDEA" : "NEW NOTE") + ", or bring them in FROM GOOGLE TASKS.", 13.5, "CzTextFaintBrush")); return; }
            foreach (var e in shown.Take(400)) _pane.Children.Add(EntryRow(e, place));
            if (shown.Count > 400) _pane.Children.Add(Cz.Mono("+" + (shown.Count - 400) + " MORE  //  SEARCH (CTRL+F) TO NARROW", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 8, 0, 0)));
        }

        private FrameworkElement EntryRow(CabinetFiles.Entry e, Locations.Place place)
        {
            var g = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 1, 0, 1), MinHeight = 40 };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = Cz.Text(e.Title, 14, "CzTextBrush"); title.TextTrimming = TextTrimming.CharacterEllipsis;
            left.Children.Add(title);
            var preview = e.Body.Replace("\n", "  ").Trim();
            if (place == Locations.Place.Notes && preview.StartsWith(e.Title)) preview = preview.Substring(e.Title.Length).Trim();
            if (preview != "") left.Children.Add(Cz.Text(preview.Length > 160 ? preview.Substring(0, 160) + "…" : preview, 11.5, "CzTextFaintBrush").Also(t => t.TextTrimming = TextTrimming.CharacterEllipsis));
            g.Children.Add(left);
            var meta = string.Join("  ·  ", new[] { e.Created.ToString("yyyy-MM-dd"), e.Category, e.Status, e.Source == "google-tasks" ? "TASKS" : null, e.IsMd ? null : Path.GetExtension(e.Path).TrimStart('.').ToUpperInvariant() }.Where(x => !string.IsNullOrEmpty(x))).ToUpperInvariant();
            var m = Cz.Mono(meta, 9.5, "CzTextFaintBrush"); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(10, 0, 4, 0);
            var right = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; right.Children.Add(OpensChip(e.Path)); right.Children.Add(m);
            Grid.SetColumn(right, 1); g.Children.Add(right);
            var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.5 };
            line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 2); g.Children.Add(line);
            g.ToolTip = e.Path;
            g.MouseLeftButtonUp += (s, a) => OpenDoc(e.Path);
            g.MouseRightButtonUp += (s, a) =>
            {
                var items = new List<CzMenu.Item>
                {
                    new CzMenu.Item { Text = OpensInside(e.Path) ? "Open in Atlas" : "Open", Click = () => OpenDoc(e.Path) },
                    new CzMenu.Item { Text = "Open in its Windows app", Click = () => Launch.Shell(e.Path, null) },
                    new CzMenu.Item { Text = "Show in Explorer", Click = () => Launch.Shell("explorer.exe", "/select,\"" + e.Path + "\"") },
                };
                if (e.IsMd && (place == Locations.Place.Ideas || place == Locations.Place.Notes))
                {
                    bool toIdea = place == Locations.Place.Notes;
                    items.Add(new CzMenu.Item { Separator = true });
                    items.Add(new CzMenu.Item { Text = toIdea ? "Move to Ideas" : "Move to Notes", Hint = "ITS ATTACHMENTS GO WITH IT", Click = () => MoveEntry(e, toIdea) });
                }
                new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }.Show(g, e.Title.ToUpperInvariant(), items);
                a.Handled = true;
            };
            return g;
        }

        private void MoveEntry(CabinetFiles.Entry e, bool toIdea)
        {
            var dest = PlacePath(toIdea ? Locations.Place.Ideas : Locations.Place.Notes);
            if (dest == null) { Say("CHOOSE THE " + (toIdea ? "IDEAS" : "NOTES") + " FOLDER FIRST  //  SETTINGS → FILE CABINET"); return; }
            try
            {
                var np = CabinetFiles.MoveTo(e.Path, dest, toIdea);
                _cabCache.Remove(Path.GetDirectoryName(e.Path)); _cabCache.Remove(dest);
                Say("MOVED TO " + (toIdea ? "IDEAS" : "NOTES") + "  //  " + Path.GetFileNameWithoutExtension(np).ToUpperInvariant());
                ShowTab();
            }
            catch (Exception ex) { Log.Write("move " + Path.GetFileName(e.Path) + ": " + ex.Message, show: true); }
        }

        private void NewEntryDialog(bool idea)
        {
            var place = idea ? Locations.Place.Ideas : Locations.Place.Notes;
            var folder = PlacePath(place);
            if (folder == null) { ChoosePlace(place); return; }
            var d = Dialog(idea ? "New idea" : "New note", 620, onEsc: null);
            d.Body.Children.Add(Para(idea ? "One small file in your Ideas folder: the title is its name; the rest is yours. It starts unsorted." : "One small file in your Notes folder, named from its first line. Windows search finds it by any word in it.", 13));
            TextBox title = null;
            if (idea) { d.Body.Children.Add(Caption("idea")); var (tr, tb) = Field("e.g. A kcal counter that reads receipts"); title = tb; d.Body.Children.Add(tr); }
            d.Body.Children.Add(Caption(idea ? "more (optional)" : "note"));
            var (br, body) = Field(idea ? "anything about it" : "e.g. Mom's favourite colour: teal", "", 140);
            body.AcceptsReturn = true; body.TextWrapping = TextWrapping.Wrap; body.VerticalContentAlignment = VerticalAlignment.Top; body.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            d.Body.Children.Add(br);
            var (st, set) = Step(""); st.Visibility = Visibility.Collapsed; d.Body.Children.Add(st);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", () =>
            {
                try
                {
                    var path = idea ? CabinetFiles.NewIdea(folder, title.Text, body.Text) : CabinetFiles.NewNote(folder, body.Text);
                    Say("SAVED  //  " + Path.GetFileName(path).ToUpperInvariant());
                    _cabCache.Remove(folder); d.Close(); ShowTab();
                }
                catch (Exception ex) { st.Visibility = Visibility.Visible; set(ex.Message.ToUpperInvariant(), Tone.Warn, false); }
            }, "", primary: true));
            Dispatcher.BeginInvoke(new Action(() => (title ?? body).Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        // ------------------------------------------------------------------ google tasks

        private static (string id, string title) ListPref(string v) { if (string.IsNullOrEmpty(v)) return (null, null); var i = v.IndexOf('|'); return i < 0 ? (v, v) : (v.Substring(0, i), v.Substring(i + 1)); }

        private async Task ImportFromTasks(bool ideas)
        {
            if (_gtBusy) return;
            var place = ideas ? Locations.Place.Ideas : Locations.Place.Notes;
            var folder = PlacePath(place);
            var (listId, listTitle) = ListPref(ideas ? Prefs.Value.GoogleIdeasList : Prefs.Value.GoogleNotesList);
            if (!GoogleTasks.Configured || !GoogleTasks.SignedIn || folder == null)
            { OpenSettings("connect"); Say("SET UP GOOGLE TASKS FIRST  //  SETTINGS → GOOGLE TASKS (SIGN IN)"); return; }
            if (listId == null) { ChooseListsDialog(() => _ = ImportFromTasks(ideas)); return; }
            _gtBusy = true; ShowTab();
            try
            {
                // the link is the list's id: a rename is fine (say so), a list that's gone stops everything
                var (state, now) = GoogleTasks.Check(listId, listTitle, await GoogleTasks.Lists());
                if (state == GoogleTasks.Link.Gone)
                {
                    Log.Write("google tasks: the " + (ideas ? "ideas" : "notes") + " list \"" + listTitle + "\" is gone from Google Tasks (deleted?). Nothing imported; choose the lists again.", show: true);
                    _gtBusy = false; ShowTab(); ChooseListsDialog(null, (ideas ? "IDEAS" : "NOTES") + " LIST \"" + listTitle + "\" IS GONE FROM GOOGLE TASKS"); return;
                }
                if (state == GoogleTasks.Link.Renamed)
                {
                    Log.Write("google tasks: your " + (ideas ? "ideas" : "notes") + " list \"" + listTitle + "\" is now \"" + now + "\" in Google Tasks. Still linked (by its id).", show: true);
                    Prefs.Save(x => { var v = listId + "|" + now; if (ideas) x.GoogleIdeasList = v; else x.GoogleNotesList = v; });
                    listTitle = now;
                }
                Say("READING " + listTitle.ToUpperInvariant() + " IN GOOGLE TASKS...");
                var tasks = await GoogleTasks.Tasks(listId);
                var r = await GoogleTasks.Import(tasks, folder, ideas, t => GoogleTasks.Complete(listId, t.Id), await Namer());
                Log.Write("google tasks → " + place + ": " + r.Say + (r.Problems.Count > 0 ? "  //  " + string.Join(" | ", r.Problems.Take(3)) : ""), show: true);
            }
            catch (Exception ex) { Log.Write("google tasks: " + ex.Message, show: true); }
            finally { _gtBusy = false; _cabCache.Remove(folder ?? ""); ShowTab(); }
        }

        /// <summary>Which Google Tasks list is ideas and which is notes, locked in by the lists' ids (a rename in Tasks keeps
        /// the link; Atlas says so). Two different lists; either may be none.</summary>
        private async void ChooseListsDialog(Action after = null, string problem = null)
        {
            List<GoogleTasks.TaskList> lists;
            try { lists = await GoogleTasks.Lists(); }
            catch (Exception ex) { Log.Write("google lists: " + ex.Message, show: true); return; }
            var (iid, it) = ListPref(Prefs.Value.GoogleIdeasList);
            var (nid, nt) = ListPref(Prefs.Value.GoogleNotesList);
            var warn = new List<string>();
            if (problem != null) warn.Add(problem);
            foreach (var (what, id, t) in new[] { ("IDEAS", iid, it), ("NOTES", nid, nt) })
            {
                if (id == null) continue;
                var (st, now) = GoogleTasks.Check(id, t, lists);
                if (st == GoogleTasks.Link.Gone && problem == null) warn.Add(what + " LIST \"" + t + "\" IS GONE FROM GOOGLE TASKS: CHOOSE AGAIN");
                if (st == GoogleTasks.Link.Renamed) warn.Add(what + " LIST \"" + t + "\" IS NOW \"" + now + "\" IN GOOGLE TASKS: STILL LINKED");
            }
            GoogleTasks.TaskList Find(string id) => lists.FirstOrDefault(l => l.Id == id);
            var pick = new[] { Find(iid), Find(nid) };
            bool already = iid != null || nid != null;

            var d = Dialog(already ? "Change your Google Tasks lists" : "Choose your Google Tasks lists", 620, onEsc: null);
            d.Body.Children.Add(Para("Which list holds your ideas, and which your notes? Each open task in them becomes one .md file in your File Cabinet, then it's marked done in Tasks. They're locked in by the list itself, not its name: renaming a list in Tasks keeps the link (Atlas tells you); deleting it breaks it." + (already ? " Changing a list only changes where new tasks come from; files already saved stay as they are." : ""), 13));
            foreach (var w in warn) d.Body.Children.Add(Cz.Mono(w.ToUpperInvariant(), 10.5, "CzWarnBrush").Also(x => { x.TextWrapping = TextWrapping.Wrap; x.Margin = new Thickness(0, 6, 0, 0); }));
            var (st2, set) = Step(""); st2.Visibility = Visibility.Collapsed;
            for (int k = 0; k < 2; k++)
            {
                int kk = k;
                d.Body.Children.Add(Caption(k == 0 ? "ideas list" : "notes list"));
                CzButton b = null;
                string Label() => (pick[kk]?.Title ?? "NONE").ToUpperInvariant() + "  \u25BE";
                b = new CzButton(Label(), () =>
                {
                    var items = lists.Select(l => new CzMenu.Item { Text = l.Title + (pick[1 - kk]?.Id == l.Id ? "  (the " + (kk == 0 ? "notes" : "ideas") + " list)" : ""), Click = () => { pick[kk] = l; b.SetLabel(Label()); } }).ToList();
                    items.Add(new CzMenu.Item { Separator = true });
                    items.Add(new CzMenu.Item { Text = "None", Click = () => { pick[kk] = null; b.SetLabel(Label()); } });
                    new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom }.Show(b, "GOOGLE TASKS LISTS", items);
                }, "", height: 30) { HorizontalAlignment = HorizontalAlignment.Left };
                d.Body.Children.Add(b);
            }
            d.Body.Children.Add(st2);
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("LOCK IN", () =>
            {
                if (pick[0] != null && pick[1] != null && pick[0].Id == pick[1].Id)
                { st2.Visibility = Visibility.Visible; set("IDEAS AND NOTES NEED TWO DIFFERENT LISTS", Tone.Warn, false); return; }
                if (pick[0] == null && pick[1] == null)
                { st2.Visibility = Visibility.Visible; set("CHOOSE AT LEAST ONE LIST", Tone.Warn, false); return; }
                Prefs.Save(x => { x.GoogleIdeasList = pick[0] == null ? null : pick[0].Id + "|" + pick[0].Title; x.GoogleNotesList = pick[1] == null ? null : pick[1].Id + "|" + pick[1].Title; });
                Say("LOCKED IN  //  IDEAS \u2190 " + (pick[0]?.Title ?? "NONE").ToUpperInvariant() + "  //  NOTES \u2190 " + (pick[1]?.Title ?? "NONE").ToUpperInvariant());
                d.Close(); if (_drawerOpen) BuildSettings();
                after?.Invoke();
            }, "", primary: true));
        }

        /// <summary>Settings → Local AI: status, SET UP AI (install Ollama, start it, download the model), on / off, model.</summary>
        private FrameworkElement AiSettings()
        {
            var box = new StackPanel();
            box.Children.Add(Note("The local AI gives ideas and notes from Google Tasks a short title (1–4 words). It runs on this PC only (Ollama, 127.0.0.1); nothing is sent anywhere. With it off, or on a PC without it, they get a stand-in title from their first words, and RETITLE fixes them later. SET UP AI installs Ollama and downloads the model (about 3 GB), once per PC."));
            var status = Cz.Mono("CHECKING...", 10.5, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 6, 0, 6));
            box.Children.Add(status);
            async void Refresh()
            {
                var st = await LocalAi.Check();
                status.Text = (Prefs.Value.AiOn ? "" : "OFF  //  ") + st.Say;
                status.SetResourceReference(TextBlock.ForegroundProperty, st.HasModel && Prefs.Value.AiOn ? "CzOkBrush" : "CzWarnBrush");
            }
            Refresh();
            var (mRow, mBox) = Field("model (ollama.com/library), e.g. " + LocalAi.DefaultModel, LocalAi.Model, 34);
            mBox.LostKeyboardFocus += (s, e) => { var v = mBox.Text.Trim(); if (v == "" || v == LocalAi.Model) return; Prefs.Save(x => x.AiModel = v); LocalAi.Model = v; Refresh(); };
            box.Children.Add(mRow);
            var acts = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            acts.Children.Add(new CzButton("SET UP AI", async () =>
            {
                try { await LocalAi.SetUp(t => Dispatcher.Invoke(() => { Say(t); status.Text = t; })); }
                catch (Exception ex) { Log.Write("local AI: " + ex.Message, show: true); }
                Refresh();
            }, "", primary: true, height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            acts.Children.Add(new CzButton("TEST", async () =>
            {
                var n = await Titles.Name(LocalAi.Client(), LocalAi.Model, "Use the sound of a woodpecker as percussion in a song, slow it down for a deep kick");
                Say("TEST TITLE: \"" + n.Title.ToUpperInvariant() + "\"  //  " + (n.By == "ai" ? "FROM " + LocalAi.Model.ToUpperInvariant() : "STAND-IN (THE AI DIDN'T ANSWER)"));
            }, "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            acts.Children.Add(new CzButton(Prefs.Value.AiOn ? "TURN OFF" : "TURN ON", () => { Prefs.Save(x => x.AiOn = !x.AiOn); if (_drawerOpen) BuildSettings(); }, "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            box.Children.Add(acts);
            return box;
        }

        /// <summary>Settings → Locations and Google Tasks.</summary>
        private FrameworkElement CabinetSettings()
        {
            var box = new StackPanel();
            box.Children.Add(CodexSettings());   // Files, Ideas, Notes, Lists, more, "as is" (HubWindow.Codex.cs)
            foreach (var p in new[] { Locations.Place.Warehouse })
            {
                var pp = p;
                var path = PlacePath(p);
                bool set = Prefs.Value.Places.ContainsKey(Locations.Key(p));
                box.Children.Add(Cz.Mono((p == Locations.Place.Warehouse ? "THE WAREHOUSE" : "FILE CABINET → " + p.ToString().ToUpperInvariant()), 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 10, 0, 4)));
                var row = new WrapPanel();
                row.Children.Add(Cz.Mono(path == null ? "NOT SET" : path.ToUpperInvariant() + (set ? "" : "  (DEFAULT, NEXT TO THE LAB)") + (path != null && !Directory.Exists(path) ? "  //  NOT THERE YET" : ""), 10.5, path != null && Directory.Exists(path) ? "CzTextBrush" : "CzWarnBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 380; t.Margin = new Thickness(0, 0, 10, 6); }));
                row.Children.Add(new CzButton("CHOOSE", () => ChoosePlace(pp), "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
                if (path != null && Directory.Exists(path)) row.Children.Add(new CzButton("OPEN", () => PluginHost.I?.OpenFolder(path), "", height: 26) { Margin = new Thickness(0, 0, 6, 6) });
                box.Children.Add(row);
            }
            // folder marks (principles 07): never projects, categories or entries
            box.Children.Add(Cz.Mono("FOLDER MARKS  //  FOR TOP-LEVEL AND KEY CONTAINER FOLDERS ONLY  //  _NAME STAYS FOR SOFTWARE PROJECTS AND THE LAB'S OWN FOLDERS", 10, "CzTextDimBrush").Also(t => t.Margin = new Thickness(0, 14, 0, 4)));
            var marks = new WrapPanel();
            foreach (var (kind, label) in new[] { (Marks.Kind.AppData, "app data / temp / dev"), (Marks.Kind.Exports, "exports"), (Marks.Kind.Imports, "imports / unsorted"), (Marks.Kind.Drawer, "drawer / library"), (Marks.Kind.Backups, "backups / archives") })
            {
                var k = kind;
                var (r, tb) = Field(label, Marks.Of(k), 34);
                r.Width = 170; r.Margin = new Thickness(0, 0, 10, 6);
                tb.LostKeyboardFocus += (s2, e2) =>
                {
                    var v = tb.Text.Trim(); var old = Marks.Of(k);
                    if (v == old) return;
                    if (!Marks.Valid(v)) { Say("A MARK IS 1-6 CHARACTERS, NO SPACES OR < > : \" / \\ | ? *"); tb.Text = old; return; }
                    Prefs.Save(x => { if (!x.OldMarks.Contains(old)) x.OldMarks.Add(old); x.FolderMarks[k.ToString()] = v; });
                    Marks.Set(Prefs.Value.FolderMarks, Prefs.Value.OldMarks);
                    Say(label.ToUpperInvariant() + " MARK: " + v + "  //  FOLDERS WITH " + old + " ARE STILL SKIPPED; RENAME THEM WHEN YOU LIKE");
                };
                marks.Children.Add(r);
            }
            box.Children.Add(marks);
            return box;
        }

        private FrameworkElement GoogleSettings()
        {
            var box = new StackPanel();
            box.Children.Add(Note("Google Tasks is how ideas and notes get in from your phone's widget: Atlas saves each task as a file, reads it back, then marks it done in Tasks (still there under Completed). It needs your own free Google client, once: console.cloud.google.com → a new project → APIs & Services → enable the Google Tasks API → Google Auth Platform (External; add the Google account whose Tasks you use as a test user) → Audience → Publish app (or the sign-in ends after 7 days) → Clients → Create client → Desktop app → copy its ID and secret here. Google will warn the app isn't verified: it's yours, so Advanced → continue."));
            var (idRow, id) = Field("client ID (….apps.googleusercontent.com)", Prefs.Value.GoogleClientId ?? "", 34);
            id.LostKeyboardFocus += (s, e) => { var v = id.Text.Trim(); if (v == (Prefs.Value.GoogleClientId ?? "")) return; Prefs.Save(x => x.GoogleClientId = v == "" ? null : v); GoogleTasks.ClientId = v; };
            box.Children.Add(idRow);
            var (secRow, sec) = Field("client secret", Prefs.Value.GoogleClientSecret ?? "", 34);
            sec.LostKeyboardFocus += (s, e) => { var v = sec.Text.Trim(); if (v == (Prefs.Value.GoogleClientSecret ?? "")) return; Prefs.Save(x => x.GoogleClientSecret = v == "" ? null : v); GoogleTasks.ClientSecret = v; };
            box.Children.Add(secRow);
            var acts = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            if (!GoogleTasks.SignedIn)
                acts.Children.Add(new CzButton("SIGN IN WITH GOOGLE", async () =>
                {
                    GoogleTasks.ClientId = id.Text.Trim(); GoogleTasks.ClientSecret = sec.Text.Trim();
                    Prefs.Save(x => { x.GoogleClientId = GoogleTasks.ClientId; x.GoogleClientSecret = GoogleTasks.ClientSecret; });
                    Say("SIGNING IN TO GOOGLE TASKS  //  FINISH IN THE BROWSER");
                    bool ok = false;
                    try { await GoogleTasks.SignIn(CancellationToken.None); Say("SIGNED IN TO GOOGLE TASKS"); ok = true; }
                    catch (Exception ex) { Log.Write("google sign-in: " + ex.Message, show: true); }
                    if (_drawerOpen) BuildSettings();
                    if (ok && (Prefs.Value.GoogleIdeasList == null || Prefs.Value.GoogleNotesList == null)) ChooseListsDialog();
                }, "", primary: true, height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            else
            {
                acts.Children.Add(Cz.Mono("SIGNED IN   ", 10.5, "CzOkBrush").Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 4, 6); }));
                var (iid, it) = ListPref(Prefs.Value.GoogleIdeasList);
                var (nid, nt) = ListPref(Prefs.Value.GoogleNotesList);
                foreach (var (label, t) in new[] { ("IDEAS ← ", it), ("NOTES ← ", nt) })
                    acts.Children.Add(Cz.Mono(label + (t == null ? "NOT CHOSEN" : "\"" + t.ToUpperInvariant() + "\"  (LOCKED)") + "   ", 10.5, t == null ? "CzWarnBrush" : "CzTextBrush").Also(x => { x.VerticalAlignment = VerticalAlignment.Center; x.Margin = new Thickness(0, 0, 4, 6); }));
                acts.Children.Add(new CzButton(iid == null && nid == null ? "CHOOSE LISTS" : "CHANGE LISTS…", () => ChooseListsDialog(), "", primary: iid == null || nid == null, height: 26) { Margin = new Thickness(0, 0, 8, 6) });
                acts.Children.Add(new CzButton("SIGN OUT", () => { GoogleTasks.SignOut(); if (_drawerOpen) BuildSettings(); }, "", height: 26) { Margin = new Thickness(0, 0, 8, 6) });
            }
            box.Children.Add(acts);
            return box;
        }

        // ------------------------------------------------------------------ the warehouse

        private static IEnumerable<string> Categories(string root) =>
            root != null && Directory.Exists(root) ? Directory.GetDirectories(root).Select(Path.GetFileName).Where(n => !LabV2.Skip(n)).OrderBy(n => n, StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>();

        private void WarehouseList()
        {
            var root = WarehousePath;
            var bar = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            if (root != null && Directory.Exists(root)) bar.Children.Add(new CzButton("OPEN FOLDER", () => PluginHost.I?.OpenFolder(Path.Combine(root, Prefs.Value.WarehouseSub ?? "")), "", height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton("FOLDER…", () => ChoosePlace(Locations.Place.Warehouse), "", height: 30, tip: "WHERE THE WAREHOUSE IS") { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            if (root == null || !Directory.Exists(root)) { _pane.Children.Add(Cz.Text("Choose The Warehouse's folder first (FOLDER…): where finished work and releases go, a folder per category.", 13.5, "CzTextFaintBrush")); return; }
            var cat = Prefs.Value.WarehouseSub;
            var dir = cat != null && Directory.Exists(Path.Combine(root, cat)) ? Path.Combine(root, cat) : root;
            var q = _search.Text.Trim();
            var entries = new List<FileSystemInfo>();
            try { entries = new DirectoryInfo(dir).EnumerateFileSystemInfos().Where(f => !LabV2.Skip(f.Name) && !f.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)).Where(f => q == "" || f.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f is DirectoryInfo).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList(); } catch { }
            _pane.Children.Add(Cz.Mono(dir.ToUpperInvariant() + "   //   " + entries.Count + " ITEM(S)", 10, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
            if (entries.Count == 0) { _pane.Children.Add(Cz.Text("Nothing here yet.", 13.5, "CzTextFaintBrush")); return; }
            foreach (var f in entries.Take(400))
            {
                var g = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, MinHeight = 34, Margin = new Thickness(0, 1, 0, 1) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(Cz.Icon(f is DirectoryInfo ? "" : "", 13, f is DirectoryInfo ? "CzAccentBrush" : "CzTextDimBrush").Also(i => i.VerticalAlignment = VerticalAlignment.Center));
                var n = Cz.Text(f.Name, 14, "CzTextBrush"); n.VerticalAlignment = VerticalAlignment.Center; n.TextTrimming = TextTrimming.CharacterEllipsis; Grid.SetColumn(n, 1); g.Children.Add(n);
                var w = Cz.Mono(f.LastWriteTime.ToString("yyyy-MM-dd") + (f is FileInfo fi ? "  ·  " + Vault.Size(fi.Length) : ""), 9.5, "CzTextFaintBrush"); w.VerticalAlignment = VerticalAlignment.Center; w.Margin = new Thickness(10, 0, 0, 0);
                var wr = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; wr.Children.Add(OpensChip(f.FullName, f is DirectoryInfo)); wr.Children.Add(w); Grid.SetColumn(wr, 2); g.Children.Add(wr);
                var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.5 };
                line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 3); g.Children.Add(line);
                var path = f.FullName; bool isDir = f is DirectoryInfo;
                g.MouseLeftButtonUp += (s, a) => { if (isDir) PluginHost.I?.OpenFolder(path); else OpenDoc(path); };
                _pane.Children.Add(g);
            }
        }
    }
}
