using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Atlas.Sdk;
using Nexus.UI.Wpf;

namespace Atlas.Nexus
{
    /// <summary>
    /// API 7: Glyph inside Atlas. Notes open as pages (lists, tables, pictures), other text with syntax colours, PDFs
    /// read only, through the kit's GlyphEditor (Nexus.Kit 1.4.0). Atlas never references Nexus: it only sees
    /// <see cref="IDocEditor"/>.
    /// </summary>
    internal class GlyphDoc : IDocEditor
    {
        private static readonly string[] Text =
        {
            ".md", ".markdown", ".mdown", ".mkd", ".txt", ".log", ".json", ".xml", ".yml", ".yaml", ".ini", ".cfg", ".conf", ".config",
            ".csv", ".tsv", ".ps1", ".psm1", ".cmd", ".bat", ".cs", ".js", ".ts", ".py", ".html", ".css", ".sql", ".gitignore",
        };

        public static bool Handles(string path)
        {
            var ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            return ext == ".pdf" || Array.IndexOf(Text, ext) >= 0;
        }

        public static DocEditorProvider Provider() => new DocEditorProvider
        {
            Name = "Glyph",
            Handles = Handles,
            ReadOnly = GlyphEditor.IsPdfPath,
            Create = () => new GlyphDoc(),
        };

        /// <summary>API 9: editors that also take loose text (Story Weaver's sections). Its own method, so an older Atlas
        /// never loads <see cref="IDocText"/>.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void UseText(DocEditorProvider p) => p.Create = GlyphText.Make;

        /// <summary>API 8: a Glyph window for the file (only on hosts that know PopOut: its own method, never JITted on older ones).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void AddPopOut(DocEditorProvider p) => p.PopOut = f => NexusPublicApi.OpenInGlyph(f);

        protected readonly GlyphEditor _g = new GlyphEditor();

        public GlyphDoc()
        {
            _g.Look.FontPx = 14; _g.Look.PagePx = 15; _g.Look.LineNumbers = true; _g.Look.Wrap = true;
            _g.DirtyChanged += () => Changed?.Invoke();
            _g.ModeChanged += () => Changed?.Invoke();
            _g.Notice += m => Notice?.Invoke(m);
        }

        public FrameworkElement View => _g;
        public bool IsDirty => _g.IsDirty;
        public bool IsReadOnly => _g.IsPdf;
        public string Mode => _g.IsPdf ? "PDF" : _g.PageMode ? "PAGE" : _g.CanPage ? "MARKDOWN  ·  RAW" : _g.SyntaxName;
        public event Action Changed;
        public event Action<string> Notice;

        public void Load(string path) { _g.Load(path); Changed?.Invoke(); }

        public virtual void Save()
        {
            if (_g.IsPdf) return;
            _g.Save();
            Changed?.Invoke();
        }

        public void SetLook(Func<Color> ink, Func<Color> accent, Func<Color> select, Func<Color> faint)
        {
            _g.Look.Ink = ink; _g.Look.Glow = accent; _g.Look.Select = select; _g.Look.Faint = faint;
            _g.ApplyLook();
        }

        public void FocusIn() => _g.FocusText();

        public void Close() { try { _g.ClosePdf(); } catch { } }
    }

    /// <summary>API 9: Glyph for loose text (a section of a Story Weaver entry). Never writes a file.</summary>
    internal sealed class GlyphText : GlyphDoc, IDocText
    {
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static IDocEditor Make() => new GlyphText();

        private bool _loose;

        public void LoadText(string text, string path)
        {
            _loose = true;
            if (_g.PageMode) _g.SetPageMode(false);
            _g.SetPath(path);
            _g.SetText(text ?? "", true);
            _g.Editor.ScrollToHome(); _g.Editor.CaretOffset = 0;
            if (_g.CanPage) _g.SetPageMode(true);
        }

        string IDocText.Text => _g.Text;

        public void MarkSaved() { _g.Editor.Document.UndoStack.MarkAsOriginalFile(); }

        private bool _compact, _hooked;

        /// <summary>Compact: a box among others. The page's tool bar shows only while you write in it (so a short
        /// section isn't half tool bar), and the page's wide margins come in.</summary>
        public void SetCompact(bool compact, bool effects)
        {
            _compact = compact;
            _g.Look.LineNumbers = !compact;
            _g.Look.FontPx = compact ? 13 : 14; _g.Look.PagePx = compact ? 14 : 15;
            _g.Look.Full = effects;
            _g.ApplyLook();
            var pg = _g.Page;
            pg.Box.Padding = compact ? new Thickness(10, 6, 12, 12) : new Thickness(22, 14, 22, 40);
            var bar = pg.Children.OfType<System.Windows.Controls.Border>().FirstOrDefault();
            if (bar == null) return;
            bar.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            if (_hooked) return;
            _hooked = true;
            _g.IsKeyboardFocusWithinChanged += (s, e) => { if (_compact) bar.Visibility = _g.IsKeyboardFocusWithin ? Visibility.Visible : Visibility.Collapsed; };
        }

        public override void Save() { if (!_loose) base.Save(); }
    }
}
