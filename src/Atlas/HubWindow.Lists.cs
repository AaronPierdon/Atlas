using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Atlas.Cabinet;
using Atlas.Data;

namespace Atlas
{
    /// <summary>FILE CABINET → LISTS (2.8.0): every list in the Lists folder and its sub-folders; a list opens right here
    /// (tick, add, remove); a columnar list or an Excel workbook opens in the shared table view (add a row, change a cell,
    /// remove a row, Excel one click away).</summary>
    public partial class HubWindow
    {
        private string _listOpen;
        private int _listTab;
        private DateTime _listsRepaired;

        private void ListsPane()
        {
            var folder = PlacePath(Locations.Place.Lists);
            if (_listOpen != null && File.Exists(_listOpen)) { ListView(_listOpen); return; }
            _listOpen = null;
            var bar = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            bar.Children.Add(new CzButton("NEW LIST", () => NewListDialog(false), "", primary: true, height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton("NEW COLUMNAR LIST", () => NewListDialog(true), "", height: 30, tip: "A TABLE: YOU NAME THE COLUMNS (TITLE, YEAR, RATING...)") { Margin = new Thickness(0, 0, 8, 6) });
            if (folder != null) bar.Children.Add(new CzButton("OPEN FOLDER", () => { Directory.CreateDirectory(folder); PluginHost.I?.OpenFolder(folder); }, "", height: 30) { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton("FOLDER…", () => ChoosePlace(Locations.Place.Lists), "", height: 30, tip: "WHERE LISTS LIVE") { Margin = new Thickness(0, 0, 8, 6) });
            _pane.Children.Add(bar);
            if (folder == null) { _pane.Children.Add(Cz.Text("Choose the folder for lists first (FOLDER…).", 13.5, "CzTextFaintBrush")); return; }
            if (DateTime.Now - _listsRepaired > TimeSpan.FromMinutes(1))
            {
                _listsRepaired = DateTime.Now;
                try { foreach (var m in Lists.RepairStyles(folder)) Log.Write("lists: a style file followed its list: " + m); } catch (Exception ex) { Log.Write("lists repair: " + ex.Message); }
            }
            var all = Lists.All(folder);
            var q = _search.Text.Trim();
            var shown = all.Where(i => q == "" || i.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || i.Group.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            _pane.Children.Add(Cz.Mono(folder.ToUpperInvariant() + "  //  " + shown.Count + " LIST" + (shown.Count == 1 ? "" : "S") + "  //  SUB-FOLDERS ARE GROUPS: MOVE FILES IN EXPLORER, ATLAS FOLLOWS", 9.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
            if (all.Count == 0) { _pane.Children.Add(Cz.Text("No lists yet: NEW LIST for things like a shopping list, NEW COLUMNAR LIST for things like My Movies. Excel files you put in this folder show here too.", 13.5, "CzTextFaintBrush").Also(t => t.TextWrapping = TextWrapping.Wrap)); return; }
            string group = null;
            foreach (var i in shown)
            {
                if (i.Group != group) { group = i.Group; if (group != "") _pane.Children.Add(Cz.Mono(("▸ " + group).ToUpperInvariant(), 10.5, "CzAccentBrush").Also(t => t.Margin = new Thickness(0, 12, 0, 4))); }
                _pane.Children.Add(ListRow(i));
            }
        }

        private FrameworkElement ListRow(Lists.Info i)
        {
            var g = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(i.Group == "" ? 0 : 14, 1, 0, 1), MinHeight = 38 };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = Cz.Text(i.Name, 14, "CzTextBrush"); t.VerticalAlignment = VerticalAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis;
            g.Children.Add(t);
            var what = i.Shape == Lists.Shape.Simple ? "LIST  ·  " + i.Count + " TO GO" : i.Shape == Lists.Shape.Columns ? "COLUMNS  ·  " + i.Count + " ROW" + (i.Count == 1 ? "" : "S") : "EXCEL";
            var m = Cz.Mono(what + "  ·  " + i.Modified.ToString("yyyy-MM-dd"), 9.5, "CzTextFaintBrush"); m.VerticalAlignment = VerticalAlignment.Center; m.Margin = new Thickness(16, 0, 4, 0);
            Grid.SetColumn(m, 1); g.Children.Add(m);
            var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.5 };
            line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 2); g.Children.Add(line);
            g.ToolTip = i.Path;
            g.MouseLeftButtonUp += (s, a) => OpenList(i.Path);
            g.MouseRightButtonUp += (s, a) => { ListMenu(g, i.Path); a.Handled = true; };
            return g;
        }

        /// <summary>2.26: a CSV opens in Lattice when the Nexus plugin brings it (a workbook, every type drawn its own way);
        /// .md lists and Excel workbooks, and every CSV without the plugin, open in Atlas's own list view.</summary>
        private void OpenList(string path)
        {
            if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && PluginHost.I?.EditorFor(path)?.Name == "Lattice") { OpenDoc(path); return; }
            _listOpen = path; _listTab = 0; ShowTab();
        }

        private void ListMenu(FrameworkElement at, string path)
        {
            var items = new List<CzMenu.Item>
            {
                new CzMenu.Item { Text = "Open here", Click = () => OpenList(path) },
                new CzMenu.Item { Text = path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) ? "Open in Excel" : "Open in its app", Click = () => Launch.Shell(path, null) },
                new CzMenu.Item { Text = "Show in Explorer", Click = () => Launch.Shell("explorer.exe", "/select,\"" + path + "\"") },
            };
            if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) items.Add(new CzMenu.Item { Text = "Export to Excel (.xlsx)", Hint = "INTO ↑ EXPORTS", Click = () => ExportList(path, true) });
            new CzMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }.Show(at, Path.GetFileNameWithoutExtension(path).ToUpperInvariant(), items);
        }

        /// <summary>A columnar list as an .xlsx in the Lists folder's <c>↑ Exports</c>, opened in Excel if asked.</summary>
        private void ExportList(string csv, bool open)
        {
            try
            {
                var folder = PlacePath(Locations.Place.Lists) ?? Path.GetDirectoryName(csv);
                var dir = Path.Combine(folder, Marks.Of(Marks.Kind.Exports) + " Exports"); Directory.CreateDirectory(dir);
                var x = Sheets.ExportXlsx(csv, Path.Combine(dir, Path.GetFileNameWithoutExtension(csv) + ".xlsx"));
                Say("EXPORTED  //  " + Path.GetFileName(x).ToUpperInvariant() + " IN " + Path.GetFileName(dir).ToUpperInvariant());
                if (open) Launch.Shell(x, null);
            }
            catch (Exception ex) { Log.Write("export: " + ex.Message, show: true); }
        }

        // ------------------------------------------------------------------ one list open

        private void ListView(string path)
        {
            var bar = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
            bar.Children.Add(new CzButton("◂ ALL LISTS", () => { _listOpen = null; ShowTab(); }, "", height: 30) { Margin = new Thickness(0, 0, 14, 6) });
            bar.Children.Add(Cz.Text(Path.GetFileNameWithoutExtension(path), 17, "CzTextBrush", w: FontWeights.SemiBold).Also(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(0, 0, 16, 6); }));
            _pane.Children.Add(bar);
            try
            {
                if (path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) SimpleListView(path, bar);
                else TableView(path, bar);
            }
            catch (Exception ex) { _pane.Children.Add(Cz.Text("Couldn't open it: " + ex.Message, 13, "CzWarnBrush")); }
        }

        private void SimpleListView(string path, WrapPanel bar)
        {
            var list = Lists.ReadSimple(path);
            bar.Children.Add(new CzButton("CLEAR TICKED", () => Edit(() => Lists.EditSimple(path, s => s.Items.RemoveAll(i => i.Done))), "", height: 28, tip: "REMOVE THE TICKED ITEMS (THEY'RE IN THE BACKUPS)") { Margin = new Thickness(0, 0, 8, 6), IsEnabled = list.Items.Any(i => i.Done) });
            bar.Children.Add(new CzButton("OPEN FILE", () => Launch.Shell(path, null), "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            var add = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var (row, box) = Field("add an item and press Enter", "", 36); row.Width = 520; row.Margin = new Thickness(0, 0, 8, 0);
            void Add() { var t = box.Text.Trim(); if (t == "") return; Edit(() => Lists.EditSimple(path, s => s.Items.Add(new Lists.Item { Text = t }))); }
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Add(); e.Handled = true; } };
            add.Children.Add(row);
            add.Children.Add(new CzButton("ADD", Add, "", primary: true, height: 34));
            _pane.Children.Add(add);
            var q = _search.Text.Trim();
            for (int k = 0; k < list.Items.Count; k++)
            {
                var it = list.Items[k]; int idx = k;
                if (q != "" && !it.Text.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                var g = new Grid { Background = Brushes.Transparent, MinHeight = 34, Margin = new Thickness(0, 1, 0, 1) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
                var tick = Cz.Text(it.Done ? "▣" : "▢", 17, it.Done ? "CzOkBrush" : "CzTextDimBrush"); tick.Cursor = Cursors.Hand; tick.VerticalAlignment = VerticalAlignment.Center;
                tick.MouseLeftButtonUp += (s, e) => Edit(() => Lists.EditSimple(path, x => { if (idx < x.Items.Count) x.Items[idx].Done = !x.Items[idx].Done; }));
                g.Children.Add(tick);
                var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var t = Cz.Text(it.Text, 14, it.Done ? "CzTextFaintBrush" : "CzTextBrush"); if (it.Done) t.TextDecorations = TextDecorations.Strikethrough;
                txt.Children.Add(t);
                if (it.Note != "") txt.Children.Add(Cz.Text(it.Note.Replace("\n", "  ·  "), 11.5, "CzTextFaintBrush"));
                Grid.SetColumn(txt, 1); g.Children.Add(txt);
                var x = Cz.Mono("✕", 11, "CzTextFaintBrush"); x.Cursor = Cursors.Hand; x.VerticalAlignment = VerticalAlignment.Center; x.HorizontalAlignment = HorizontalAlignment.Center; x.ToolTip = "REMOVE";
                x.MouseLeftButtonUp += (s, e) => Edit(() => Lists.EditSimple(path, l => { if (idx < l.Items.Count) l.Items.RemoveAt(idx); }));
                Grid.SetColumn(x, 2); g.Children.Add(x);
                var line = new System.Windows.Shapes.Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.4 };
                line.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "CzLineBrush"); Grid.SetColumnSpan(line, 3); g.Children.Add(line);
                _pane.Children.Add(g);
            }
            if (list.Items.Count == 0) _pane.Children.Add(Cz.Text("Empty: add the first item above.", 13, "CzTextFaintBrush"));
            Dispatcher.BeginInvoke(new Action(() => box.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void TableView(string path, WrapPanel bar)
        {
            var sheet = Sheets.Open(path);
            if (_listTab >= sheet.Tabs.Count) _listTab = 0;
            var tab = sheet.Tabs.Count > 0 ? sheet.Tabs[_listTab] : new Sheets.Tab();
            bool ro = sheet.ReadOnly;
            if (!ro) bar.Children.Add(new CzButton("ADD ROW", () => RowDialog(path, tab, -1), "", primary: true, height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton(sheet.Kind == Sheets.Kind.Xlsx ? "OPEN IN EXCEL" : "OPEN IN EXCEL (.XLSX)", () => { if (sheet.Kind == Sheets.Kind.Xlsx) Launch.Shell(path, null); else ExportList(path, true); }, "", height: 28, tip: sheet.Kind == Sheets.Kind.Xlsx ? "THE SAME FILE: NOTHING TO CONVERT" : "A REAL .XLSX WITH YOUR STYLES, IN ↑ EXPORTS") { Margin = new Thickness(0, 0, 8, 6) });
            bar.Children.Add(new CzButton("SHOW IN EXPLORER", () => Launch.Shell("explorer.exe", "/select,\"" + path + "\""), "", height: 28) { Margin = new Thickness(0, 0, 8, 6) });
            if (sheet.Tabs.Count > 1)
            {
                var tabs = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
                for (int k = 0; k < sheet.Tabs.Count; k++) { int kk = k; tabs.Children.Add(new CzButton(sheet.Tabs[k].Name.ToUpperInvariant(), () => { _listTab = kk; ShowTab(); }, "", primary: k == _listTab, height: 26) { Margin = new Thickness(0, 0, 6, 4) }); }
                _pane.Children.Add(tabs);
            }
            if (ro) _pane.Children.Add(Cz.Mono(("READ ONLY HERE: " + sheet.ReadOnlyWhy).ToUpperInvariant(), 10, "CzWarnBrush").Also(t => { t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 8); }));
            else if (sheet.Kind == Sheets.Kind.Xlsx) _pane.Children.Add(Cz.Mono("FORMULAS (IN THE ACCENT COLOUR) ARE KEPT AND CHANGED IN EXCEL ONLY  //  A CHECKED BACKUP IS MADE BEFORE THE FIRST CHANGE", 9.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 8)));
            var rows = Math.Max(0, tab.Rows.Count - 1);
            _pane.Children.Add(Cz.Mono(rows + " ROW" + (rows == 1 ? "" : "S") + (ro ? "" : "  //  CLICK A CELL TO CHANGE IT"), 9.5, "CzTextFaintBrush").Also(t => t.Margin = new Thickness(0, 0, 0, 6)));
            _pane.Children.Add(SheetView.Build(tab, ro ? null : (r, c) => CellDialog(path, tab, r, c), ro ? null : r => Edit(() => Sheets.DeleteRow(path, _listTab, r)), _search.Text.Trim()));
        }

        private void CellDialog(string path, Sheets.Tab tab, int row, int col)
        {
            var cell = tab.Rows[row + 1].Count > col ? tab.Rows[row + 1][col] : new Sheets.Cell();
            if (cell.Formula != null) { Say("THAT CELL IS A FORMULA (" + cell.Formula.ToUpperInvariant() + ")  //  CHANGE IT IN EXCEL"); return; }
            var head = col < tab.Rows[0].Count ? tab.Rows[0][col].Text : "value";
            var d = Dialog(head, 520, onEsc: null);
            var (r, box) = Field(head, cell.Value, 40);
            d.Body.Children.Add(r);
            void Save() { d.Close(); Edit(() => Sheets.SetCell(path, _listTab, row, col, box.Text)); }
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Save(); e.Handled = true; } };
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("SAVE", Save, "", primary: true));
            Dispatcher.BeginInvoke(new Action(() => { box.Focus(); box.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void RowDialog(string path, Sheets.Tab tab, int _)
        {
            var heads = tab.Rows.Count > 0 ? tab.Rows[0].Select(h => h.Text).ToList() : new List<string> { "value" };
            var d = Dialog("Add a row", 560, onEsc: null);
            var boxes = new List<TextBox>();
            foreach (var h in heads)
            {
                d.Body.Children.Add(Caption(h));
                var (r, b) = Field(h == "" ? "value" : h, "", 36); d.Body.Children.Add(r); boxes.Add(b);
            }
            if (Path.GetExtension(path).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)) d.Body.Children.Add(Para("Leave a formula column empty and the formula above carries down.", 12));
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("ADD", () => { d.Close(); Edit(() => Sheets.AddRow(path, _listTab, boxes.Select(b => b.Text.Trim()).ToList())); }, "", primary: true));
            Dispatcher.BeginInvoke(new Action(() => boxes.FirstOrDefault()?.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void NewListDialog(bool columns)
        {
            var folder = PlacePath(Locations.Place.Lists);
            if (folder == null) { ChoosePlace(Locations.Place.Lists); return; }
            var d = Dialog(columns ? "New columnar list" : "New list", 600, onEsc: null);
            d.Body.Children.Add(Para(columns ? "A table you can add rows to here and open in Excel: My Movies, My Shows, My Music. One CSV file." : "A simple list with checkboxes: Shopping, Black Friday, Mom's favourite things. One small .md file.", 13));
            d.Body.Children.Add(Caption("name"));
            var (nr, name) = Field(columns ? "e.g. My Movies" : "e.g. Shopping"); d.Body.Children.Add(nr);
            TextBox cols = null;
            if (columns) { d.Body.Children.Add(Caption("columns, separated by commas")); var (cr, cb) = Field("e.g. Title, Year, Rating, Notes"); cols = cb; d.Body.Children.Add(cr); }
            d.Buttons.Children.Add(Btn("CANCEL", d.Close));
            d.Buttons.Children.Add(Btn("CREATE", () =>
            {
                var n = name.Text.Trim(); if (n == "") return;
                try
                {
                    var p = columns ? Lists.NewColumns(folder, n, (cols.Text ?? "").Split(',')) : Lists.NewSimple(folder, n);
                    d.Close(); _listOpen = p; _listTab = 0; ShowTab();
                }
                catch (Exception ex) { Log.Write("new list: " + ex.Message, show: true); }
            }, "", primary: true));
            Dispatcher.BeginInvoke(new Action(() => name.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>Run a change, then redraw; a failure (the file is open in Excel, say) is said in plain words.</summary>
        private void Edit(Action change)
        {
            try { change(); }
            catch (Exception ex) { Log.Write("lists: " + ex.Message, show: true); }
            ShowTab();
        }
    }
}
