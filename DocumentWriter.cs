// I documenti che Droplet crea da se': PDF (testo vero o immagini) e tabelle per Excel. Nessun programma da installare.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class Carta
{
    const double W = 595, H = 842, M = 56; // A4 in punti
    class Piece { public double X, Y, Size, Wide; public string Text; public bool Bold, Rule; }
    class Page { public double W = Carta.W, H = Carta.H; public List<Piece> All = new List<Piece>(); public BitmapSource Image; }
    readonly List<Page> pages = new List<Page>(); double y;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Encoding Latin = Encoding.GetEncoding(1252, new EncoderExceptionFallback(), new DecoderReplacementFallback());
    static GlyphTypeface Face(bool bold) { GlyphTypeface g; new Typeface(new FontFamily("Arial"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out g); return g; }
    readonly GlyphTypeface thin = Face(false), thick = Face(true); // Arial ha le stesse larghezze di Helvetica, che ogni lettore PDF possiede

    double Width(string t, double size, bool bold)
    {
        var g = bold ? thick : thin; double w = 0; ushort i;
        foreach (var c in t) w += g.CharacterToGlyphMap.TryGetValue(c, out i) ? g.AdvanceWidths[i] : .6;
        return w * size;
    }

    public int Count { get { return pages.Count; } }
    public void AddImage(BitmapSource b, Size size) { pages.Add(new Page { W = size.Width, H = size.Height, Image = b }); }
    // Una foto riempie un A4 in larghezza, tenendo le sue proporzioni
    public void AddPhoto(BitmapSource b) { bool wide = b.PixelWidth > b.PixelHeight; double w = wide ? H : W; AddImage(b, new Size(w, w * b.PixelHeight / b.PixelWidth)); }

    void Room(double need) { if (pages.Count == 0 || pages[pages.Count - 1].Image != null || y + need > H - M) { pages.Add(new Page()); y = M; } }

    // Testo semplice con titoli, elenchi, grassetti e tabelle
    public void AddText(string text)
    {
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var t = lines[i].Trim();
            if (t.Length == 0) { y += 5; continue; }
            if (t == "---" || t.StartsWith("```")) continue;
            if (t[0] == '|')
            {
                var rows = new List<string[]>();
                for (; i < lines.Length && lines[i].Trim().StartsWith("|"); i++) { var r = lines[i].Trim().Trim('|').Split('|'); if (!Regex.IsMatch(lines[i], @"^[\s|:\-]+$")) rows.Add(Array.ConvertAll(r, delegate(string c) { return c.Trim().Replace("**", ""); })); }
                i--; Table(rows); continue;
            }
            int level = 0; while (level < t.Length && t[level] == '#') level++;
            if (level > 0) { t = t.Substring(level).Trim(); double s = level == 1 ? 20 : level == 2 ? 15 : 12.5; y += level == 1 ? 2 : 9; Flow("**" + t.Replace("**", "") + "**", M, s, s * 1.3); y += level == 1 ? 8 : 4; continue; }
            var b = Regex.Match(t, @"^([-*•]|\d{1,3}[.)])\s+(.*)$");
            if (b.Success) { Room(16); pages[pages.Count - 1].All.Add(new Piece { X = M + 4, Y = y + 11, Size = 11, Text = char.IsDigit(t[0]) ? b.Groups[1].Value : "•" }); Flow(b.Groups[2].Value, M + 22, 11, 16); y += 2; continue; }
            Flow(t, M, 11, 16); y += 5;
        }
    }
    void Flow(string t, double left, double size, double step)
    {
        double x = left, space = Width(" ", size, false); bool bold = false, glue = true; Room(step);
        foreach (Match m in Regex.Matches(t, @"\*\*|\s+|[^\s*]+|\*"))
        {
            if (m.Value == "**") { bold = !bold; continue; }
            if (m.Value.Trim().Length == 0) { x += space; glue = false; continue; }
            var word = m.Value; double w = Width(word, size, bold);
            if (x + w > W - M && x > left && !glue) { y += step; Room(step); x = left; }
            while (w > W - M - left) { int n = word.Length - 1; while (n > 1 && Width(word.Substring(0, n), size, bold) > W - M - left) n--; Put(x, size, word.Substring(0, n), bold); word = word.Substring(n); w = Width(word, size, bold); y += step; Room(step); x = left; }
            Put(x, size, word, bold); x += w; glue = true;
        }
        y += step;
    }
    void Put(double x, double size, string t, bool bold) { pages[pages.Count - 1].All.Add(new Piece { X = x, Y = y + size, Size = size, Text = t, Bold = bold }); }
    void Table(List<string[]> rows)
    {
        if (rows.Count == 0) return;
        int n = 0; foreach (var r in rows) n = Math.Max(n, r.Length); var w = new double[n]; double sum = 0;
        foreach (var r in rows) for (int c = 0; c < r.Length; c++) w[c] = Math.Max(w[c], Math.Min(260, Width(r[c], 10, true) + 14));
        foreach (var x in w) sum += x; double k = Math.Min(1.6, (W - 2 * M) / Math.Max(1, sum)); y += 4;
        for (int i = 0; i < rows.Count; i++)
        {
            var cells = new List<string>[rows[i].Length]; int tall = 1;
            for (int c = 0; c < cells.Length; c++) { cells[c] = Wrap(rows[i][c], w[c] * k - 10, i == 0); tall = Math.Max(tall, cells[c].Count); }
            double high = tall * 13 + 8; Room(high); double at = M, top = y;
            for (int c = 0; c < cells.Length; c++) { y = top + 3; foreach (var l in cells[c]) { Put(at + 3, 10, l, i == 0); y += 13; } at += w[c] * k; }
            y = top + high; pages[pages.Count - 1].All.Add(new Piece { X = M, Y = y - 2, Wide = Math.Min(W - 2 * M, sum * k), Rule = true });
        }
        y += 8;
    }
    List<string> Wrap(string t, double max, bool bold)
    {
        var l = new List<string>(); var now = "";
        foreach (var p in t.Split(' '))
        {
            var word = p; if (now.Length > 0 && Width(now + " " + word, 10, bold) > max) { l.Add(now); now = ""; }
            while (Width(word, 10, bold) > max && word.Length > 1) { int n = word.Length - 1; while (n > 1 && Width(word.Substring(0, n), 10, bold) > max) n--; l.Add(word.Substring(0, n)); word = word.Substring(n); }
            now = now.Length > 0 ? now + " " + word : word;
        }
        l.Add(now); return l;
    }

    static bool Simple(Page p) { try { foreach (var x in p.All) if (x.Text != null) Latin.GetBytes(x.Text); return true; } catch (EncoderFallbackException) { return false; } }
    // Cirillico, cinese e simili: Helvetica non li ha, la pagina diventa un'immagine nitida
    static BitmapSource Draw(Page p)
    {
        const double k = 200 / 72.0; var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.White, null, new Rect(0, 0, p.W * k, p.H * k)); c.PushTransform(new ScaleTransform(k, k));
            foreach (var x in p.All)
                if (x.Rule) c.DrawRectangle(Brushes.LightGray, null, new Rect(x.X, x.Y, x.Wide, .6));
                else
#pragma warning disable 618
                    c.DrawText(new FormattedText(x.Text, Inv, FlowDirection.LeftToRight, new Typeface(new FontFamily("Arial"), FontStyles.Normal, x.Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), x.Size, Brushes.Black), new Point(x.X, x.Y - x.Size * .905));
#pragma warning restore 618
        }
        var r = new RenderTargetBitmap((int)(p.W * k), (int)(p.H * k), 96, 96, PixelFormats.Pbgra32); r.Render(v); return r;
    }
    static byte[] Jpeg(BitmapSource b)
    {
        double k = Math.Min(1, 2600.0 / Math.Max(b.PixelWidth, b.PixelHeight)); if (k < 1) b = new TransformedBitmap(b, new ScaleTransform(k, k));
        var e = new JpegBitmapEncoder { QualityLevel = 88 }; e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0)));
        using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }

    public byte[] Save()
    {
        var o = new MemoryStream(); var at = new List<long>(); Action<string> say = delegate(string s) { var b = Latin.GetBytes(s); o.Write(b, 0, b.Length); };
        Action<string, byte[]> obj = delegate(string head, byte[] data) { at.Add(o.Position); say(at.Count + " 0 obj\n" + head + "\n"); if (data != null) { say("stream\n"); o.Write(data, 0, data.Length); say("\nendstream\n"); } say("endobj\n"); };
        say("%PDF-1.4\n%âãÏÓ\n"); var kids = new StringBuilder(); for (int i = 0; i < pages.Count; i++) kids.Append(5 + i * 3).Append(" 0 R ");
        obj("<</Type/Catalog/Pages 2 0 R>>", null); obj("<</Type/Pages/Count " + pages.Count + "/Kids[" + kids + "]>>", null);
        foreach (var f in new[] { "Helvetica", "Helvetica-Bold" }) obj("<</Type/Font/Subtype/Type1/Encoding/WinAnsiEncoding/BaseFont/" + f + ">>", null);
        foreach (var p in pages)
        {
            var img = p.Image ?? (Simple(p) ? null : Draw(p)); int n = at.Count + 1; string w = p.W.ToString("0.##", Inv), h = p.H.ToString("0.##", Inv); var c = new StringBuilder();
            obj("<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + w + " " + h + "]/Contents " + (n + 1) + " 0 R/Resources<</Font<</F1 3 0 R/F2 4 0 R>>" + (img != null ? "/XObject<</I " + (n + 2) + " 0 R>>" : "") + ">>>>", null);
            if (img != null) c.Append("q " + w + " 0 0 " + h + " 0 0 cm /I Do Q");
            else foreach (var x in p.All)
                if (x.Rule) c.AppendFormat(Inv, "q .8 .8 .8 rg {0:0.##} {1:0.##} {2:0.##} .6 re f Q\n", x.X, p.H - x.Y, x.Wide);
                else c.AppendFormat(Inv, "BT /F{0} {1:0.##} Tf {2:0.##} {3:0.##} Td <{4}> Tj ET\n", x.Bold ? 2 : 1, x.Size, x.X, p.H - x.Y, BitConverter.ToString(Latin.GetBytes(x.Text)).Replace("-", ""));
            var body = Latin.GetBytes(c.ToString()); obj("<</Length " + body.Length + ">>", body);
            if (img == null) { obj("<<>>", null); continue; }
            var j = Jpeg(img); var fr = BitmapFrame.Create(new MemoryStream(j), BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            obj("<</Type/XObject/Subtype/Image/Width " + fr.PixelWidth + "/Height " + fr.PixelHeight + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + j.Length + ">>", j);
        }
        long start = o.Position; say("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n"); foreach (var a in at) say(a.ToString("0000000000") + " 00000 n \n");
        say("trailer\n<</Size " + (at.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + start + "\n%%EOF\n"); return o.ToArray();
    }

    // ---------- Tabella per Excel ----------

    static string X(string s) { return System.Security.SecurityElement.Escape(Regex.Replace(s, @"[\x00-\x08\x0B\x0C\x0E-\x1F]", "")); }
    static string Col(int c) { return (c >= 26 ? ((char)('A' + c / 26 - 1)).ToString() : "") + (char)('A' + c % 26); }
    public static byte[] Sheet(string[] head, List<object[]> rows)
    {
        const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", T = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        var wide = new double[head.Length]; var b = new StringBuilder(); int n = 1; var texts = new List<string>();
        Action<object[], int> row = delegate(object[] r, int style)
        {
            b.Append("<row r=\"" + n + "\">");
            for (int c = 0; c < r.Length && c < head.Length; c++)
            {
                var v = r[c]; if (v == null) continue; var t = Convert.ToString(v, CultureInfo.CurrentCulture); wide[c] = Math.Max(wide[c], Math.Min(60, t.Length + 3));
                if (v is int || v is long || v is decimal || v is double) b.Append("<c r=\"" + Col(c) + n + "\" s=\"" + (v is int || v is long ? 0 : 2) + "\"><v>" + Convert.ToString(v, Inv) + "</v></c>");
                else { b.Append("<c r=\"" + Col(c) + n + "\" s=\"" + style + "\" t=\"s\"><v>" + texts.Count + "</v></c>"); texts.Add(t); } // sempre testo: mai una formula
            }
            b.Append("</row>"); n++;
        };
        row(head, 1); foreach (var r in rows) row(r, 0);
        var cols = new StringBuilder(); for (int c = 0; c < wide.Length; c++) cols.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + Math.Max(9, wide[c]).ToString(Inv) + "\" customWidth=\"1\"/>");
        using (var m = new MemoryStream())
        {
            using (var z = Package.Open(m, FileMode.Create))
            {
                Action<string, string, string> part = delegate(string name, string type, string xml) { using (var w = new StreamWriter(z.CreatePart(new Uri(name, UriKind.Relative), T + type + "+xml", CompressionOption.Normal).GetStream(), new UTF8Encoding(false))) w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + xml); };
                part("/xl/workbook.xml", "sheet.main", "<workbook xmlns=\"" + S + "\" xmlns:r=\"" + R + "\"><sheets><sheet name=\"Foglio1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                part("/xl/worksheets/sheet1.xml", "worksheet", "<worksheet xmlns=\"" + S + "\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>" + cols + "</cols><sheetData>" + b + "</sheetData></worksheet>");
                var all = new StringBuilder(); foreach (var t in texts) all.Append("<si><t xml:space=\"preserve\">" + X(t) + "</t></si>");
                part("/xl/sharedStrings.xml", "sharedStrings", "<sst xmlns=\"" + S + "\" count=\"" + texts.Count + "\" uniqueCount=\"" + texts.Count + "\">" + all + "</sst>");
                part("/xl/styles.xml", "styles", "<styleSheet xmlns=\"" + S + "\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"3\"><xf/><xf fontId=\"1\" applyFont=\"1\"/><xf numFmtId=\"4\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");
                z.CreateRelationship(new Uri("/xl/workbook.xml", UriKind.Relative), TargetMode.Internal, R + "/officeDocument", "rId1");
                var book = z.GetPart(new Uri("/xl/workbook.xml", UriKind.Relative)); book.CreateRelationship(new Uri("/xl/worksheets/sheet1.xml", UriKind.Relative), TargetMode.Internal, R + "/worksheet", "rId1"); book.CreateRelationship(new Uri("/xl/styles.xml", UriKind.Relative), TargetMode.Internal, R + "/styles", "rId2"); book.CreateRelationship(new Uri("/xl/sharedStrings.xml", UriKind.Relative), TargetMode.Internal, R + "/sharedStrings", "rId3");
            }
            return m.ToArray();
        }
    }
}
