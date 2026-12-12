using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Atlas.Sdk;

namespace Atlas
{
    /// <summary>
    /// Atlas opens documents inside itself (2026-12-06): notes as pages, text, PDFs read only, with the editor a plugin
    /// offers (API 7: the Nexus plugin's Glyph). Anything no editor handles opens in its Windows app. The open document
    /// covers the tab's area; Esc or CLOSE goes back (unsaved edits are saved on the way out, nothing is lost).
    /// </summary>
    public partial class HubWindow
    {
        private Grid _doc;
        private ContentControl _docHost;
        private TextBlock _docTitle, _docPath, _docMode, _docDirty;
        private IDocEditor _docEd;
        private Rectangle _docBack;
        private string _docFile;
        private CzButton _docWin;
        private Action<string> _docPop;

        /// <summary>Does Atlas open this file itself?</summary>
        internal bool OpensInside(string path) => PluginHost.I?.EditorFor(path) != null;
        internal bool OpensReadOnly(string path) { var e = PluginHost.I?.EditorFor(path); try { return e?.ReadOnly?.Invoke(path) == true; } catch { return false; } }

        /// <summary>Open a file: inside Atlas when an editor handles it, else in its Windows app.</summary>
        internal void OpenDoc(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var prov = PluginHost.I?.EditorFor(path);
            if (prov == null || !File.Exists(path)) { Launch.Shell(path, null); return; }
            CloseDoc();
            IDocEditor ed;
            try
            {
                ed = prov.Create();
                ed.SetLook(() => Col("CzTextBrush"), () => Col("CzAccentBrush"), () => Col("CzSelectBrush"), () => Col("CzTextFaintBrush"));
                ed.Load(path);
            }
            catch (Exception ex) { Log.Write("open in atlas: " + ex.Message); Launch.Shell(path, null); return; }
            _docEd = ed; _docFile = path;
            ed.Changed += DocStatus;
            ed.Notice += m => Dispatcher.BeginInvoke(new Action(() => DocToast(m)));
            BuildDoc();
            _docPop = prov.PopOut; _docWin.Visibility = prov.PopOut != null ? Visibility.Visible : Visibility.Collapsed;
            _docHost.Content = ed.View;
            _docTitle.Text = System.IO.Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
            Decode.Play(_docTitle, _docTitle.Text, 0, 0.35);
            _docPath.Text = path.ToUpperInvariant() + "   //   " + prov.Name.ToUpperInvariant();
            DocStatus();
            var bg = Col("CzBg0Brush"); _docBack.Fill = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));   // solid: the tab underneath must not show through
            _doc.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(new Action(() => { try { ed.FocusIn(); } catch { } }), System.Windows.Threading.DispatcherPriority.Input);
        }

        /// <summary>--snapshot: a sample note (lists, a table, a picture) or a small PDF, opened inside Atlas.</summary>
        internal void DocForSnapshot(string dir, string kind)
        {
            var d = System.IO.Path.Combine(dir, "doc-sample"); Directory.CreateDirectory(d);
            string f;
            if (kind == "csv")
            {
                f = System.IO.Path.Combine(d, "Movies.csv");
                File.WriteAllText(f, "Title,Year,Rating,Watched,Added,Status,Notes\nArrival,2016,9,yes,2026-11-02,Owned,\"linguistics, aliens\"\nInterstellar,2014,9.5,yes,2026-10-14,Owned,\nDune: Part Two,2024,8.5,yes,2026-12-01,Streaming,rewatch in IMAX\nBlade Runner 2049,2017,9,no,2026-12-08,To get,\nAnnihilation,2018,7.5,no,2026-12-10,To get,\nMoon,2009,8,yes,2026-09-21,Owned,Sam Rockwell\n");
            }
            else if (kind == "pdf")
            {
                f = System.IO.Path.Combine(d, "Field manual.pdf");
                var s = "BT /F1 26 Tf 60 720 Td (Field Manual) Tj ET BT /F1 12 Tf 60 690 Td 16 TL (Opened inside Atlas, read only.) Tj T* (Ctrl+wheel zooms, Ctrl+0 fits the width.) Tj ET 60 640 m 552 640 l S";
                var objs = new[] { "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [5 0 R] /Count 1 >>", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>", "<< /Length " + s.Length + " >>\nstream\n" + s + "\nendstream", "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents 4 0 R >>" };
                var sb = new System.Text.StringBuilder("%PDF-1.4\n"); var offs = new int[objs.Length];
                for (int i = 0; i < objs.Length; i++) { offs[i] = sb.Length; sb.Append(i + 1).Append(" 0 obj\n").Append(objs[i]).Append("\nendobj\n"); }
                int x = sb.Length; sb.Append("xref\n0 ").Append(objs.Length + 1).Append("\n0000000000 65535 f \n");
                foreach (var o in offs) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
                sb.Append("trailer\n<< /Size ").Append(objs.Length + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(x).Append("\n%%EOF\n");
                File.WriteAllBytes(f, System.Text.Encoding.ASCII.GetBytes(sb.ToString()));
            }
            else
            {
                f = System.IO.Path.Combine(d, "Trip plan.md");
                File.WriteAllText(f, "# Trip plan\n\nPack light. **Leave Friday at 6**, *before the traffic*, and <span style=\"color:#FFB74D\">check the ridge forecast</span>.\n\n## Checklist\n\n- [x] book the cabin\n- [ ] buy rope\n\n## Gear\n\n- Shelter\n  - tarp\n    - spare guy lines\n- Kitchen\n\n| Day | Where | Miles |\n| :--- | :---: | ---: |\n| Fri | Cabin | 0 |\n| Sat | Ridge | 9.5 |\n");
            }
            OpenDoc(f);
        }

        private Color Col(string key) => TryFindResource(key) is SolidColorBrush b ? b.Color : Colors.White;

        /// <summary>Back to the tab. Unsaved edits are saved first.</summary>
        internal bool CloseDoc()
        {
            if (_docEd == null) return true;
            if (_docEd.IsDirty && !_docEd.IsReadOnly)
            {
                try { _docEd.Save(); DocToast("SAVED  //  " + System.IO.Path.GetFileName(_docFile).ToUpperInvariant()); }
                catch (Exception ex) { DocToast("COULDN'T SAVE: " + ex.Message.ToUpperInvariant() + "  //  STILL OPEN"); return false; }
            }
            try { _docEd.Close(); } catch { }
            _docEd.Changed -= DocStatus;
            _docEd = null; _docFile = null;
            if (_docHost != null) _docHost.Content = null;
            if (_doc != null) _doc.Visibility = Visibility.Collapsed;
            if (Tab == "atlas" || Tab == "cabinet" || Tab == "warehouse") BuildPane();   // titles and previews may have changed
            return true;
        }

        private void SaveDoc()
        {
            if (_docEd == null || _docEd.IsReadOnly) return;
            try { _docEd.Save(); DocStatus(); DocToast("SAVED"); }
            catch (Exception ex) { DocToast("COULDN'T SAVE: " + ex.Message.ToUpperInvariant()); }
        }

        private void DocStatus()
        {
            if (_docEd == null || _docMode == null) return;
            _docMode.Text = _docEd.Mode + (_docEd.IsReadOnly ? "  ·  READ ONLY" : "");
            _docDirty.Text = _docEd.IsDirty ? "●  UNSAVED  //  CTRL+S" : _docEd.IsReadOnly ? "" : "✓  SAVED";
            _docDirty.SetResourceReference(TextBlock.ForegroundProperty, _docEd.IsDirty ? "CzWarnBrush" : "CzTextFaintBrush");
        }

        private void DocToast(string m)
        {
            if (_docPath == null) return;
            var keep = _docPath.Text;
            _docPath.Text = m.ToUpperInvariant();
            _docPath.SetResourceReference(TextBlock.ForegroundProperty, "CzAccentBrush");
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
            t.Tick += (s, e) => { t.Stop(); if (_docPath.Text == m.ToUpperInvariant()) { _docPath.Text = keep; _docPath.SetResourceReference(TextBlock.ForegroundProperty, "CzTextFaintBrush"); } };
            t.Start();
        }

        private void BuildDoc()
        {
            if (_doc.Children.Count > 0) return;
            _doc.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _doc.RowDefinitions.Add(new RowDefinition());
            _docBack = new Rectangle(); Grid.SetRowSpan(_docBack, 2); _doc.Children.Add(_docBack);
            var head = new Grid { Margin = new Thickness(28, 6, 28, 6) };
            head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            _docTitle = Cz.Text("", 20, "CzTextBrush", "CzFontHead", FontWeights.SemiBold);
            row.Children.Add(_docTitle);
            _docMode = Cz.Mono("", 10, "CzAccentBrush"); _docMode.VerticalAlignment = VerticalAlignment.Center; _docMode.Margin = new Thickness(14, 4, 0, 0);
            row.Children.Add(_docMode);
            _docDirty = Cz.Mono("", 10, "CzTextFaintBrush"); _docDirty.VerticalAlignment = VerticalAlignment.Center; _docDirty.Margin = new Thickness(14, 4, 0, 0);
            row.Children.Add(_docDirty);
            left.Children.Add(row);
            _docPath = Cz.Mono("", 9.5, "CzTextFaintBrush"); _docPath.TextTrimming = TextTrimming.CharacterEllipsis; _docPath.Margin = new Thickness(0, 2, 0, 0);
            left.Children.Add(_docPath);
            head.Children.Add(left);
            var bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            bar.Children.Add(new CzButton("SAVE", SaveDoc, "", height: 28, tip: "CTRL+S") { Margin = new Thickness(0, 0, 6, 0) });
            // 2.26: detach into the editor's own window (Glyph, Lattice): saved and closed here first, so only one window has it
            _docWin = new CzButton("WINDOW  ↗", () => { var f = _docFile; var pop = _docPop; if (f == null || pop == null || !CloseDoc()) return; try { pop(f); } catch (Exception ex) { Say("COULDN'T POP IT OUT: " + ex.Message.ToUpperInvariant()); } }, null, height: 28, tip: "ITS OWN WINDOW  //  SAVED AND CLOSED HERE FIRST") { Margin = new Thickness(0, 0, 6, 0) };
            bar.Children.Add(_docWin);
            bar.Children.Add(new CzButton("OPEN OUTSIDE", () => { var f = _docFile; if (f != null && CloseDoc()) Launch.Shell(f, null); }, "", height: 28, tip: "IN ITS WINDOWS APP") { Margin = new Thickness(0, 0, 6, 0) });
            bar.Children.Add(new CzButton("FOLDER", () => { var f = _docFile; if (f != null) Launch.Shell("explorer.exe", "/select,\"" + f + "\""); }, "", height: 28) { Margin = new Thickness(0, 0, 6, 0) });
            bar.Children.Add(new CzButton("CLOSE", () => CloseDoc(), "", primary: true, height: 28, tip: "ESC  //  SAVES FIRST"));
            Grid.SetColumn(bar, 1); head.Children.Add(bar);
            _doc.Children.Add(head);
            var line = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.6, Margin = new Thickness(28, 0, 28, 0) };
            line.SetResourceReference(Shape.FillProperty, "CzLineBrush"); _doc.Children.Add(line);
            _docHost = new ContentControl { Margin = new Thickness(18, 4, 18, 8), Focusable = false };
            Grid.SetRow(_docHost, 1); _doc.Children.Add(_docHost);
            _doc.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { SaveDoc(); e.Handled = true; }
                else if (e.Key == Key.Escape) { CloseDoc(); e.Handled = true; }
            };
        }

        private Grid MakeDocLayer() => _doc = new Grid { Visibility = Visibility.Collapsed };

        // ------------------------------------------------------------------ where a file opens: the chip

        /// <summary>A small chip that says where a file opens: ATLAS (lit, inside) or OUTSIDE (dim, its Windows app).</summary>
        internal FrameworkElement OpensChip(string path, bool isDir = false)
        {
            bool inside = !isDir && OpensInside(path);
            bool ro = inside && OpensReadOnly(path);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var dia = new Rectangle { Width = 6, Height = 6, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(45), Margin = new Thickness(2, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            string label, brush, tip;
            if (isDir) { label = "FOLDER"; brush = "CzTextFaintBrush"; tip = "OPENS HERE: ITS FILES"; dia.Fill = Brushes.Transparent; dia.SetResourceReference(Shape.StrokeProperty, "CzTextFaintBrush"); dia.StrokeThickness = 1; }
            else if (inside) { label = ro ? "ATLAS · VIEW" : "ATLAS"; brush = "CzAccentBrush"; tip = ro ? "OPENS INSIDE ATLAS, READ ONLY" : "OPENS INSIDE ATLAS, READY TO EDIT"; dia.SetResourceReference(Shape.FillProperty, "CzAccentBrush"); }
            else { label = "OUTSIDE ↗"; brush = "CzWarnBrush"; tip = "OPENS IN ITS WINDOWS APP"; dia.Fill = Brushes.Transparent; dia.SetResourceReference(Shape.StrokeProperty, "CzWarnBrush"); dia.StrokeThickness = 1.2; }
            sp.Children.Add(dia);
            var t = Cz.Mono(label, 9, brush); t.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(t);
            var b = new Border { Child = sp, Padding = new Thickness(6, 2, 8, 2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2), ToolTip = tip, VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(Border.BorderBrushProperty, inside ? "CzAccentSoftBrush" : "CzLineBrush");
            if (inside)
            {
                // a lit edge, drawn once (no animation per row): the glow is a soft gradient behind the chip
                var glow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                var c = Col("CzAccentBrush");
                glow.GradientStops.Add(new GradientStop(Color.FromArgb(70, c.R, c.G, c.B), 0));
                glow.GradientStops.Add(new GradientStop(Color.FromArgb(10, c.R, c.G, c.B), 1));
                glow.Freeze();
                b.Background = glow;
            }
            return b;
        }
    }
}
