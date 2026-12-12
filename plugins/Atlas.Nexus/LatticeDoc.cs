using System;
using System.Windows;
using System.Windows.Media;
using Atlas.Sdk;
using Nexus.UI.Wpf;

namespace Atlas.Nexus
{
    /// <summary>
    /// Lattice inside Atlas (Nexus.Kit 1.7.0, 2026-12-12): CSV and TSV files, and workbooks (a folder with a
    /// datapackage.json), open in the kit's LatticeView; Excel workbooks too, read only (kit 1.8.0: OPEN IN EXCEL, CONVERT). Registered after Glyph, so it wins for tables. Pop-out: the
    /// Lattice app when Nexus has it installed, else the kit's own Lattice window in Atlas's process (this plugin ships
    /// the kit with Atlas, so a table always opens, Nexus installed or not). Atlas never references Nexus: it only sees
    /// <see cref="IDocEditor"/>.
    /// </summary>
    internal sealed class LatticeDoc : IDocEditor
    {
        public static bool Handles(string path) => LatticeData.IsTable(path) || LatticeData.IsPackage(path) || LatticeXlsx.IsExcel(path);

        public static DocEditorProvider Provider() => new DocEditorProvider { Name = "Lattice", Handles = Handles, ReadOnly = LatticeXlsx.IsExcel, Create = () => new LatticeDoc() };

        /// <summary>API 8: the pop-out (its own method, never JITted on an older Atlas).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void AddPopOut(DocEditorProvider p) => p.PopOut = f => { if (!NexusPublicApi.OpenInLattice(f)) LatticeWindow.Open(f); };

        private readonly LatticeView _v = new LatticeView { CanDetach = false, ShowTitle = false };   // Atlas's header shows the name and has its own WINDOW button

        public LatticeDoc()
        {
            _v.DirtyChanged += () => Changed?.Invoke();
            _v.Notice += m => Notice?.Invoke(m);
            _v.PathChanged += p => { Notice?.Invoke("NOW A WORKBOOK  //  " + p); Changed?.Invoke(); };
        }

        public FrameworkElement View => _v;
        public bool IsDirty => _v.IsDirty;
        public bool IsReadOnly => _v.Book?.ReadOnly == true;   // an Excel workbook: shown, never written
        public string Mode => _v.Book?.ReadOnly == true ? "EXCEL  ·  READ ONLY" : _v.Book?.Package != null ? "WORKBOOK  ·  " + _v.Book.Tables.Count + " TABLES" : "CSV";
        public event Action Changed;
        public event Action<string> Notice;

        public void Load(string path) { _v.Load(path); Changed?.Invoke(); }

        public void Save()
        {
            var (ok, why) = _v.Save();
            if (!ok) throw new InvalidOperationException(why);   // Atlas keeps it open and says why
            Changed?.Invoke();
        }

        public void SetLook(Func<Color> ink, Func<Color> accent, Func<Color> select, Func<Color> faint)
        {
            var L = _v.Look; L.Ink = ink; L.Glow = accent; L.Select = select; L.Faint = faint;
            _v.ApplyLook();
        }

        public void FocusIn() => _v.FocusGrid();
        public void Close() => _v.Close();
    }
}
