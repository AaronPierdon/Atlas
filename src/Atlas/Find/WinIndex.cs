using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Media.Imaging;

namespace Atlas.Find
{
    /// <summary>
    /// The Windows Search index (2.28): tags (System.Keywords, what File Explorer's Details pane and Photos write), titles
    /// and comments, and the words inside documents Atlas can't read itself (PDF, Word, Excel, PowerPoint). Read-only; it
    /// asks Windows, so nothing is opened or downloaded. Folders that Windows doesn't index simply return nothing.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class WinIndex
    {
        private const string Conn = "Provider=Search.CollatorDSO;Extended Properties='Application=Windows';";
        public static string LastError;

        private static string Scope(string path) => "SCOPE='file:" + path.Replace('\\', '/').TrimEnd('/').Replace("'", "''") + "'";
        private static string Lit(string s) => s.Replace("'", "''").Replace("\"", "");

        /// <summary>Every tagged or titled file under the roots (the catalogue fuzzy tag search runs on).</summary>
        public static List<Tagged> TaggedUnder(IEnumerable<Root> roots, int max = 60000, CancellationToken ct = default)
        {
            var list = new List<Tagged>();
            foreach (var r in roots.Where(r => !string.IsNullOrEmpty(r.Path) && Directory.Exists(r.Path)))
            {
                ct.ThrowIfCancellationRequested();
                var sql = "SELECT TOP " + max + " System.ItemPathDisplay, System.ItemNameDisplay, System.Keywords, System.Title, System.Comment, System.Author, System.Size, System.DateModified FROM SystemIndex WHERE " + Scope(r.Path) +
                          " AND (System.Keywords IS NOT NULL OR System.Title IS NOT NULL OR System.Comment IS NOT NULL)";
                Run(sql, rd =>
                {
                    var t = new Tagged
                    {
                        Path = S(rd[0]), Name = S(rd[1]), Tags = Many(rd[2]), Title = S(rd[3]), Comment = S(rd[4]), Author = string.Join(", ", Many(rd[5])),
                        Size = rd[6] is DBNull ? 0 : Convert.ToInt64(rd[6]), Modified = rd[7] is DateTime d ? d.ToLocalTime() : DateTime.MinValue,
                        Place = r.Kind, RootName = r.Name,
                    };
                    if (t.Path.Length > 0) list.Add(t);
                }, ct);
            }
            return list;
        }

        /// <summary>Documents under the roots whose words match (Windows' full-text index; Office files and PDFs only).</summary>
        public static List<(string path, string name, long size, DateTime modified, Root root)> Words(IEnumerable<Root> roots, Query q, int max = 300, CancellationToken ct = default)
        {
            var res = new List<(string, string, long, DateTime, Root)>();
            var all = q.All.Concat(q.Phrases).Select(t => "\"" + Lit(t) + "\"").ToList();
            var any = q.Any.Select(t => "\"" + Lit(t) + "\"").ToList();
            if (all.Count == 0 && any.Count == 0) return res;
            var cond = string.Join(" AND ", all.Concat(any.Count > 0 ? new[] { "(" + string.Join(" OR ", any) + ")" } : Array.Empty<string>()));
            foreach (var n in q.None) cond += " AND NOT \"" + Lit(n) + "\"";
            // Windows Search's SQL has no IN: an OR chain (2.28.1; IN failed every query)
            var exts = string.Join(" OR ", Catalog.OfficeExt.Select(e => "System.FileExtension = '" + e + "'"));
            foreach (var r in roots.Where(r => !string.IsNullOrEmpty(r.Path) && Directory.Exists(r.Path)))
            {
                ct.ThrowIfCancellationRequested();
                var sql = "SELECT TOP " + max + " System.ItemPathDisplay, System.ItemNameDisplay, System.Size, System.DateModified FROM SystemIndex WHERE " + Scope(r.Path) +
                          " AND (" + exts + ") AND CONTAINS(*, '" + cond.Replace("'", "''") + "')";
                Run(sql, rd => res.Add((S(rd[0]), S(rd[1]), rd[2] is DBNull ? 0 : Convert.ToInt64(rd[2]), rd[3] is DateTime d ? d.ToLocalTime() : DateTime.MinValue, r)), ct);
            }
            return res;
        }

        private static void Run(string sql, Action<OleDbDataReader> row, CancellationToken ct)
        {
            try
            {
                using var c = new OleDbConnection(Conn);
                c.Open();
                using var cmd = new OleDbCommand(sql, c) { CommandTimeout = 20 };
                using var rd = cmd.ExecuteReader();
                while (rd.Read()) { ct.ThrowIfCancellationRequested(); try { row(rd); } catch (Exception) { } }
                LastError = null;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { LastError = ex.Message; Log.Write("windows index: " + ex.Message); }
        }

        private static string S(object o) => o is DBNull || o == null ? "" : o is string[] a ? string.Join(", ", a) : o is object[] b ? string.Join(", ", b) : o.ToString();
        private static string[] Many(object o) => o switch
        {
            string[] a => a.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray(),
            object[] b => b.Select(x => x?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray(),
            string s when s.Length > 0 => s.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(),
            _ => Array.Empty<string>(),
        };
    }

    /// <summary>
    /// Thumbnails from Windows' own thumbnail cache (IShellItemImageFactory), made on one background thread. A cloud-only
    /// file only gets a thumbnail Windows already has (never a download); anything else gets the file type's icon.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class ShellThumb
    {
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx, cy; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);

        private static readonly System.Collections.Concurrent.BlockingCollection<(string path, int px, bool cloud, Action<BitmapSource> done)> _q = new System.Collections.Concurrent.BlockingCollection<(string, int, bool, Action<BitmapSource>)>();
        private static Thread _worker;

        public static void Get(string path, int px, bool cloudOnly, Action<BitmapSource> done)
        {
            if (_worker == null)
            {
                _worker = new Thread(Work) { IsBackground = true, Name = "thumbs" };
                _worker.SetApartmentState(ApartmentState.STA);
                _worker.Start();
            }
            _q.Add((path, px, cloudOnly, done));
        }

        private static void Work()
        {
            foreach (var (path, px, cloud, done) in _q.GetConsumingEnumerable())
            {
                BitmapSource bmp = null;
                try
                {
                    SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var f);
                    // THUMBNAILONLY 0x8 · INCACHEONLY 0x10 · BIGGERSIZEOK 0x1 · ICONONLY 0x4
                    int flags = cloud ? 0x8 | 0x10 : 0x8 | 0x1;
                    IntPtr h;
                    if (f.GetImage(new SIZE { cx = px, cy = px }, flags, out h) != 0 || h == IntPtr.Zero) f.GetImage(new SIZE { cx = px, cy = px }, 0x4, out h);
                    if (h != IntPtr.Zero)
                    {
                        try { bmp = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); bmp.Freeze(); }
                        finally { DeleteObject(h); }
                    }
                    Marshal.ReleaseComObject(f);
                }
                catch (Exception) { }
                try { done(bmp); } catch (Exception) { }
            }
        }
    }
}
