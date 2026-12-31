// Legge il testo dentro PDF, Word, Excel, PowerPoint e file di testo con i lettori gia' inclusi in Windows. Tutto sul PC.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Lettore
{
    [DllImport("query.dll", CharSet = CharSet.Unicode)] static extern int LoadIFilter(string p, IntPtr u, [MarshalAs(UnmanagedType.IUnknown)] out object f);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHCreateStreamOnFileEx(string f, int mode, int attr, bool create, IntPtr t, out IStream s);
    [StructLayout(LayoutKind.Sequential)] struct Chunk { public int Id, Break, Flags, Locale; public Guid Set; public int Kind; public IntPtr Data; public int Source, Start, Length; }
    [ComImport, Guid("89BCB740-6119-101A-BCB7-00DD010655AF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFilter
    {
        [PreserveSig] int Init(int flags, int n, IntPtr a, out int f);
        [PreserveSig] int GetChunk(out Chunk c);
        [PreserveSig] int GetText(ref int n, [Out, MarshalAs(UnmanagedType.LPArray)] char[] b);
    }
    [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPersistStream { void GetClassID(out Guid g); [PreserveSig] int IsDirty(); [PreserveSig] int Load(IStream s); }
    static readonly Guid Pdf = new Guid("6C337B26-3E38-4F98-813B-FBA18BAB64F5"); // il lettore PDF di Windows

    static readonly HashSet<string> Plain = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".json", ".xml", ".log", ".ini", ".srt", ".tsv" };
    static readonly HashSet<string> Office = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".docx", ".doc", ".xlsx", ".xls", ".pptx", ".ppt", ".rtf", ".odt", ".ods", ".odp", ".html", ".htm" };
    public static readonly HashSet<string> Photos = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif", ".bmp", ".gif", ".tif", ".tiff" };
    public static bool Can(string p) { var e = Path.GetExtension(p); return Plain.Contains(e) || Office.Contains(e); }

    static readonly ConcurrentDictionary<string, string> known = new ConcurrentDictionary<string, string>();
    // Vuoto se dentro non c'e' testo (per esempio una scansione) o se non si apre
    public static string Text(string path, int max)
    {
        try
        {
            var i = new FileInfo(path); if (!i.Exists || i.Length > 80 << 20) return "";
            var key = path + "|" + i.LastWriteTimeUtc.Ticks + "|" + max; string t; if (known.TryGetValue(key, out t)) return t;
            if (Plain.Contains(i.Extension)) using (var r = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.Default, true)) { var b = new char[max]; t = new string(b, 0, r.ReadBlock(b, 0, max)); }
            else if (i.Extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)) t = Sheets(path, max);
            else t = Filtered(path, i.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase), max);
            t = System.Text.RegularExpressions.Regex.Replace(t.Replace("\0", ""), @"[ \t\u00A0]+", " ").Trim();
            if (known.Count > 1500) known.Clear();
            known[key] = t; return t;
        }
        catch { return ""; }
    }
    // Excel a parte: il lettore di Windows salta i numeri, cioe' proprio cio' che serve
    static string Sheets(string path, int max)
    {
        System.Xml.Linq.XNamespace n = "http://schemas.openxmlformats.org/spreadsheetml/2006/main"; var o = new StringBuilder();
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var z = System.IO.Packaging.Package.Open(file, FileMode.Open, FileAccess.Read))
        {
            Func<string, System.Xml.Linq.XElement> get = delegate(string p) { var u = new Uri(p, UriKind.Relative); if (!z.PartExists(u)) return null; using (var r = z.GetPart(u).GetStream()) return System.Xml.Linq.XElement.Load(r); };
            var texts = new List<string>(); var ss = get("/xl/sharedStrings.xml"); if (ss != null) foreach (var x in ss.Elements(n + "si")) { var b = new StringBuilder(); foreach (var t in x.Descendants(n + "t")) if (t.Parent.Name != n + "rPh") b.Append(t.Value); texts.Add(b.ToString()); }
            var dates = new HashSet<int>(); var own = new HashSet<int>(); var st = get("/xl/styles.xml");
            if (st != null)
            {
                foreach (var f in st.Descendants(n + "numFmt")) if (System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace((string)f.Attribute("formatCode") ?? "", "\"[^\"]*\"|\\[[^\\]]*\\]", ""), "[dyg]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) own.Add((int)f.Attribute("numFmtId"));
                var xf = st.Element(n + "cellXfs"); int i = 0; if (xf != null) foreach (var x in xf.Elements(n + "xf")) { int id = (int?)x.Attribute("numFmtId") ?? 0; if (id >= 14 && id <= 17 || id == 22 || own.Contains(id)) dates.Add(i); i++; }
            }
            var parts = new List<Uri>(); foreach (var p in z.GetParts()) if (p.Uri.ToString().StartsWith("/xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)) parts.Add(p.Uri); parts.Sort(delegate(Uri a, Uri b) { var x = a.ToString(); var y = b.ToString(); return x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y); });
            foreach (var u in parts)
            {
                if (parts.Count > 1) o.AppendLine("[foglio " + (parts.IndexOf(u) + 1) + "]");
                foreach (var row in get(u.ToString()).Descendants(n + "row"))
                {
                    if (o.Length > max) break; int at = 0; bool any = false;
                    foreach (var c in row.Elements(n + "c"))
                    {
                        int col = 0; foreach (var ch in (string)c.Attribute("r") ?? "") if (ch >= 'A' && ch <= 'Z') col = col * 26 + ch - 'A' + 1; for (; at < col - 1 && at < 200; at++) o.Append("; "); // le colonne vuote contano
                        var kind = (string)c.Attribute("t"); var v = (string)c.Element(n + "v"); int k; double d;
                        if (kind == "s" && int.TryParse(v, out k) && k < texts.Count) v = texts[k]; else if (kind == "inlineStr") { var b = new StringBuilder(); foreach (var t in c.Descendants(n + "t")) b.Append(t.Value); v = b.ToString(); }
                        else if (kind == null && v != null && dates.Contains((int?)c.Attribute("s") ?? 0) && double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && d > 0 && d < 2900000) v = DateTime.FromOADate(d).ToString(d % 1 == 0 ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm");
                        if (!string.IsNullOrEmpty(v)) { o.Append(v.Replace("\n", " ")); any = true; }
                    }
                    if (any) o.Append("\n"); else if (at > 0) o.Length -= Math.Min(o.Length, at * 2);
                }
            }
        }
        return o.Length > max ? o.ToString(0, max) : o.ToString();
    }

    static string Filtered(string path, bool pdf, int max)
    {
        object o = null; IStream s = null;
        try
        {
            if (pdf)
            {
                o = Activator.CreateInstance(Type.GetTypeFromCLSID(Pdf));
                if (SHCreateStreamOnFileEx(path, 0x20, 0, false, IntPtr.Zero, out s) != 0 || ((IPersistStream)o).Load(s) != 0) return "";
            }
            else if (LoadIFilter(path, IntPtr.Zero, out o) != 0) return "";
            var f = (IFilter)o; int x; if (f.Init(0x3F, 0, IntPtr.Zero, out x) != 0) return "";
            var t = new StringBuilder(); var b = new char[4096]; Chunk c;
            while (t.Length < max && f.GetChunk(out c) == 0)
            {
                if ((c.Flags & 1) == 0) continue;
                while (t.Length < max) { int n = b.Length, hr = f.GetText(ref n, b); if (hr != 0 && hr != 0x41709) break; t.Append(b, 0, Math.Min(n, b.Length)); if (hr == 0x41709) break; }
                t.Append(c.Break >= 2 ? "\n" : " ");
            }
            return t.Length > max ? t.ToString(0, max) : t.ToString();
        }
        finally { if (o != null) Marshal.FinalReleaseComObject(o); if (s != null) Marshal.ReleaseComObject(s); }
    }

    // Le pagine di un PDF come immagini. size: la misura vera della pagina, in punti
    public static async Task<List<KeyValuePair<BitmapSource, Size>>> Pages(string path, int max, double dpi)
    {
        var l = new List<KeyValuePair<BitmapSource, Size>>();
        var f = await NotchWindow.Await(Windows.Storage.StorageFile.GetFileFromPathAsync(path)).ConfigureAwait(false);
        var d = await NotchWindow.Await(Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(f)).ConfigureAwait(false);
        for (uint i = 0; i < d.PageCount && l.Count < max; i++)
            using (var p = d.GetPage(i))
            using (var m = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                double k = Math.Min(dpi / 96, 4000 / Math.Max(p.Size.Width, p.Size.Height));
                await Finish(p.RenderToStreamAsync(m, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)Math.Max(1, p.Size.Width * k), DestinationHeight = (uint)Math.Max(1, p.Size.Height * k) })).ConfigureAwait(false);
                var r = new Windows.Storage.Streams.DataReader(m.GetInputStreamAt(0)); var t = new TaskCompletionSource<uint>();
                r.LoadAsync((uint)m.Size).Completed = delegate(Windows.Foundation.IAsyncOperation<uint> o, Windows.Foundation.AsyncStatus s) { try { t.TrySetResult(o.GetResults()); } catch (Exception e) { t.TrySetException(e); } };
                var b = new byte[await t.Task.ConfigureAwait(false)]; r.ReadBytes(b);
                var img = new WriteableBitmap(new FormatConvertedBitmap(BitmapFrame.Create(new MemoryStream(b), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr24, null, 0)); img.Freeze();
                l.Add(new KeyValuePair<BitmapSource, Size>(img, new Size(p.Size.Width * .75, p.Size.Height * .75)));
            }
        return l;
    }
    static Task Finish(Windows.Foundation.IAsyncAction a)
    {
        var t = new TaskCompletionSource<bool>();
        a.Completed = delegate(Windows.Foundation.IAsyncAction o, Windows.Foundation.AsyncStatus s) { try { o.GetResults(); t.TrySetResult(true); } catch (Exception e) { t.TrySetException(e); } };
        return t.Task;
    }
}
