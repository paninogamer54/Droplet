// Appunti, testo dallo schermo, download e scelta dell'uscita audio.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

// Una scorciatoia da tastiera: prende la prima combinazione che nessun altro programma sta usando
class Shortcut
{
    readonly int id; readonly string[] names; readonly int[] codes;
    public IntPtr Window; public string Name; // null = nessuna
    readonly int[] mods;
    public Shortcut(int id, string[] names, int[] mods, int[] codes) { this.id = id; this.names = names; this.mods = mods; this.codes = codes; }
    public Shortcut(int id, string letters)
    {
        this.id = id; names = new string[letters.Length]; mods = new int[letters.Length]; codes = new int[letters.Length];
        for (int i = 0; i < letters.Length; i++) { names[i] = "Ctrl+Alt+" + letters[i]; codes[i] = letters[i]; mods[i] = 0x4003; }
    }
    public void Set(int from)
    {
        if (Window == IntPtr.Zero) return;
        if (Name != null) Native.UnregisterHotKey(Window, id);
        Name = null;
        for (int i = from; i < names.Length; i++)
            if (Native.RegisterHotKey(Window, id, mods[i], codes[i])) { Name = names[i]; return; }
    }
    public void Load(string saved) { if (saved != "no") Set(Math.Max(0, Array.IndexOf(names, saved))); }
    // Proprio quella: se e' di un altro programma si tiene quella di prima
    public string[] Names { get { return names; } }
    public bool Only(int i)
    {
        int was = Array.IndexOf(names, Name); if (i == was && i >= 0) return true;
        if (Window == IntPtr.Zero) { Name = i < 0 ? null : names[i]; return true; }
        if (was >= 0) Native.UnregisterHotKey(Window, id); Name = null; if (i < 0) return true;
        if (Native.RegisterHotKey(Window, id, mods[i], codes[i])) { Name = names[i]; return true; }
        if (was >= 0 && Native.RegisterHotKey(Window, id, mods[was], codes[was])) Name = names[was];
        return false;
    }
}

// Avvisa quando un download e' davvero finito, da qualsiasi programma
sealed class Downloads : IDisposable
{
    static readonly HashSet<string> Partial = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".crdownload", ".part", ".partial", ".tmp", ".temp", ".download", ".opdownload", ".aria2", ".ytdl", ".!ut", ".!qb", ".ini", ".lnk" };
    readonly string main; readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
    readonly Dictionary<string, long> waiting = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, DateTime> since = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    readonly System.Threading.Timer timer; bool busy;
    readonly Action<string[]> ready; readonly Action<Transfer[]> progress; // chiamate da un altro thread
    static readonly HashSet<string> Growing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".crdownload", ".part", ".partial", ".download", ".opdownload", ".!ut", ".!qb" };
    readonly Dictionary<string, Transfer> active = new Dictionary<string, Transfer>(StringComparer.OrdinalIgnoreCase); int shown;

    public static string Folder
    {
        get
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
            {
                var v = k == null ? null : k.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") as string;
                return v != null ? Environment.ExpandEnvironmentVariables(v) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }
    }

    public Downloads(string main, string[] others, Action<string[]> ready, Action<Transfer[]> progress = null)
    {
        this.main = main.TrimEnd('\\'); this.ready = ready; this.progress = progress;
        timer = new System.Threading.Timer(delegate { Tick(); }, null, -1, -1);
        Watch(this.main, true); // comprese le sottocartelle dirette, come "Telegram Desktop"
        foreach (var o in others) if (!string.Equals(o.TrimEnd('\\'), this.main, StringComparison.OrdinalIgnoreCase)) Watch(o, false);
        // Download gia' in corso quando Droplet si apre
        try { foreach (var f in Directory.GetFiles(this.main)) if (Growing.Contains(Path.GetExtension(f)) && (DateTime.UtcNow - File.GetCreationTimeUtc(f)).TotalHours < 24) Follow(f); } catch { }
    }

    void Watch(string dir, bool deep)
    {
        try
        {
            var w = new FileSystemWatcher(dir) { IncludeSubdirectories = deep, NotifyFilter = NotifyFilters.FileName, InternalBufferSize = 32768 };
            w.Created += delegate(object s, FileSystemEventArgs e) { Seen(e.FullPath); };
            w.Renamed += delegate(object s, RenamedEventArgs e) { if (Partial.Contains(Path.GetExtension(e.OldFullPath)) || !Known(e.OldFullPath)) Seen(e.FullPath); };
            w.EnableRaisingEvents = true;
            watchers.Add(w);
        }
        catch { } // cartella assente o non leggibile
    }
    // Rinominare a mano un file gia' scaricato non e' un download
    bool Known(string old) { lock (waiting) return !waiting.ContainsKey(old); }

    void Seen(string path)
    {
        string ext, dir;
        try { ext = Path.GetExtension(path); dir = Path.GetDirectoryName(path); } catch { return; }
        if (Growing.Contains(ext)) { Follow(path); return; }
        if (Partial.Contains(ext) || Path.GetFileName(path).StartsWith("~$")) return;
        bool inside = dir.StartsWith(main, StringComparison.OrdinalIgnoreCase);
        if (inside && dir.Length > main.Length && dir.IndexOf('\\', main.Length + 1) >= 0) return; // troppo in fondo: e' un archivio estratto
        lock (waiting) { waiting[path] = -1; since[path] = DateTime.UtcNow; timer.Change(400, 400); }
    }

    void Follow(string path)
    {
        lock (waiting)
        {
            if (!active.ContainsKey(path)) active[path] = new Transfer { File = path, Name = Path.GetFileNameWithoutExtension(path) };
            timer.Change(300, 400);
        }
    }

    static long Length(string p)
    {
        // La dimensione nella cartella si aggiorna in ritardo: si chiede al file aperto
        using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return f.Length;
    }

    void Advance()
    {
        Transfer[] all; lock (waiting) { all = new Transfer[active.Count]; active.Values.CopyTo(all, 0); }
        var now = new List<Transfer>();
        foreach (var t in all)
        {
            if (!File.Exists(t.File)) { lock (waiting) active.Remove(t.File); continue; } // finito o annullato
            long n = t.Done;
            try { n = Length(t.File); } catch { }
            var at = DateTime.UtcNow;
            if (t.First < 0) { t.First = n; t.Done = n; t.Grown = at; }
            else if (n != t.Done)
            {
                double s = Math.Max(.05, (at - t.Grown).TotalSeconds), r = Math.Max(0, n - t.Done) / s;
                t.Rate = t.Rate == 0 ? r : t.Rate * .85 + r * .15;
                t.Done = n; t.Grown = at;
            }
            if (t.Total == 0 && t.Tries < 25 && n > t.First)
            {
                t.Tries++; string name; long total;
                if (Totals.Find(t.File, out name, out total)) { if (total >= n) t.Total = total; if (name != null) t.Name = name; }
                if (t.Name.StartsWith("Non confermato") || t.Name.StartsWith("Unconfirmed")) t.Name = Lang.T("Download in corso", "Downloading");
            }
            if (t.Visible) now.Add(t.Copy());
        }
        if (progress != null && (now.Count > 0 || shown > 0)) progress(now.ToArray());
        shown = now.Count;
    }

    void Tick()
    {
        lock (waiting) { if (busy) return; busy = true; }
        var done = new List<string>();
        try
        {
            Advance();
            string[] paths; lock (waiting) { paths = new string[waiting.Count]; waiting.Keys.CopyTo(paths, 0); }
            foreach (var p in paths)
            {
                bool drop = false;
                try
                {
                    var f = new FileInfo(p);
                    long before; lock (waiting) before = waiting[p];
                    if (!f.Exists || (DateTime.UtcNow - since[p]).TotalHours > 3) drop = true;
                    else if (f.Length > 0 && f.Length == before && !File.Exists(p + ".part") && !File.Exists(p + ".crdownload"))
                    {
                        using (File.Open(p, FileMode.Open, FileAccess.Read, FileShare.Read)) { } // fallisce se qualcuno ci sta ancora scrivendo
                        drop = true;
                        if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && (p.StartsWith(main + "\\", StringComparison.OrdinalIgnoreCase) || FromInternet(p) && !File.Exists(Path.Combine(main, f.Name)))) done.Add(p);
                    }
                    else lock (waiting) waiting[p] = f.Length;
                }
                catch (IOException) { }
                catch { drop = true; }
                if (drop) lock (waiting) { waiting.Remove(p); since.Remove(p); }
            }
            lock (waiting) if (waiting.Count == 0)
            {
                // Tutto fermo da un po': si guarda di rado. Niente in corso: non si guarda affatto.
                bool idle = true;
                foreach (var t in active.Values) if ((DateTime.UtcNow - t.Grown).TotalSeconds < 60) idle = false;
                timer.Change(active.Count == 0 ? -1 : idle ? 5000 : 400, active.Count == 0 ? -1 : idle ? 5000 : 400);
            }
        }
        finally { lock (waiting) busy = false; }
        // Tanti file insieme sono un archivio estratto o una copia, non dei download
        if (done.Count > 0 && done.Count <= 4) ready(done.ToArray());
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string n, int access, int share, IntPtr sec, int mode, int flags, IntPtr t);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    // Windows marca cosi' i file arrivati da internet
    static bool FromInternet(string p)
    {
        var h = CreateFile(p + ":Zone.Identifier", unchecked((int)0x80000000), 7, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h == new IntPtr(-1)) return false;
        CloseHandle(h);
        return true;
    }
    public void Dispose() { foreach (var w in watchers) w.Dispose(); timer.Dispose(); }
}

// Una cosa copiata. Resta solo in memoria: chiudendo Droplet sparisce.
class Clip
{
    public string Text; public string[] Files; public byte[] Png; public BitmapSource Thumb; public string Key; public bool Pin; // Pin: resta in testa e sopravvive al riavvio
}

partial class NotchWindow
{
    // ---------- Appunti ----------

    const int MaxClips = 20, MaxImages = 8;
    readonly List<Clip> clips = new List<Clip>();
    uint ownCopy; int clipReads;
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte scan, int flags, UIntPtr extra);

    async void ClipboardChanged()
    {
        if (grabbing || !prefs.On("sezione.Clip") && !KeyWaiting || GetClipboardSequenceNumber() == ownCopy) return;
        int turn = ++clipReads;
        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(i == 0 ? 30 : 120);
            if (turn != clipReads) return; // nel frattempo e' stato copiato altro
            try { var d = Clipboard.GetDataObject(); if (d != null) await Remember(d); return; }
            catch { } // appunti occupati: si riprova
        }
    }

    // I gestori di password chiedono cosi' di non essere ricordati
    static bool Private(IDataObject d)
    {
        if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return true;
        foreach (var f in new[] { "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
        {
            if (f == "CanUploadToCloudClipboard" || !d.GetDataPresent(f)) continue;
            var s = d.GetData(f) as MemoryStream;
            if (s != null && s.Length > 0 && s.ReadByte() == 0) return true;
        }
        return false;
    }

    async Task Remember(IDataObject d)
    {
        if (KeyWaiting && d.GetDataPresent(DataFormats.UnicodeText)) { var k = d.GetData(DataFormats.UnicodeText) as string; if (k != null && Service.LooksLikeKey(k) && Service.OfKey(k) != null) { KeyArrived(k); return; } }
        if (Private(d) || !prefs.On("sezione.Clip")) return;
        var c = new Clip();
        if (d.GetDataPresent(DataFormats.FileDrop))
        {
            c.Files = d.GetData(DataFormats.FileDrop) as string[];
            if (c.Files == null || c.Files.Length == 0) return;
            c.Key = "f" + string.Join("|", c.Files);
        }
        else if (d.GetDataPresent(DataFormats.UnicodeText))
        {
            c.Text = d.GetData(DataFormats.UnicodeText) as string;
            if (string.IsNullOrWhiteSpace(c.Text) || c.Text.Length > 200000 || Service.LooksLikeKey(c.Text)) return; // le chiavi delle AI sono password
            c.Key = "t" + c.Text;
        }
        else if (d.GetDataPresent(DataFormats.Bitmap))
        {
            var src = d.GetData(DataFormats.Bitmap) as BitmapSource;
            if (src == null) return;
            var img = new WriteableBitmap(new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0)); img.Freeze();
            // Compressa: venti schermate intere occuperebbero troppa memoria
            await Task.Run(delegate
            {
                double k = Math.Min(1, 240.0 / Math.Max(img.PixelWidth, img.PixelHeight));
                var t = new WriteableBitmap(new TransformedBitmap(img, new ScaleTransform(k, k))); t.Freeze(); c.Thumb = t;
                c.Png = ToPng(img);
            });
            using (var sha = System.Security.Cryptography.SHA1.Create()) c.Key = "i" + Convert.ToBase64String(sha.ComputeHash(c.Png));
        }
        else return;
        if (clips.Exists(delegate(Clip o) { return o.Pin && o.Key == c.Key; })) return; // e' gia' in testa
        clips.RemoveAll(delegate(Clip o) { return o.Key == c.Key; });
        PlaceClip(c);
        int images = 0;
        for (int i = 0; i < clips.Count; i++) if (!clips[i].Pin && i >= MaxClips || clips[i].Png != null && ++images > MaxImages) clips.RemoveAt(i--);
        RefreshClips();
    }

    static byte[] ToPng(BitmapSource img)
    {
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(img));
        using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }

    void RefreshClips()
    {
        var list = F<StackPanel>("Clips");
        list.Children.Clear();
        foreach (var c in clips) list.Children.Add(ClipCard(c));
        F<StackPanel>("ClipEmpty").Visibility = clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (clips.FindAll(delegate(Clip c) { return !c.Pin; }).Count > 1) list.Children.Add(ClearCard());
        F<ScrollViewer>("ClipScroll").ScrollToHorizontalOffset(0);
    }

    static readonly Brush fade = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Black, .86), new GradientStop(Colors.Transparent, 1) }, new Point(0, 0), new Point(1, 0));

    // In fondo alla fila, dopo tutti gli appunti
    UIElement ClearCard()
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var icon = new System.Windows.Shapes.Path { Data = (Geometry)host.FindResource("BinIcon"), Width = 16, Height = 16, Fill = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)), HorizontalAlignment = HorizontalAlignment.Center };
        var word = new TextBlock { Text = Lang.T("Svuota", "Clear"), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = icon.Fill, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
        sp.Children.Add(icon); sp.Children.Add(word);
        var b = new Border { Child = sp, Width = 64, Height = 108, CornerRadius = new CornerRadius(16), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = Lang.T("Dimentica tutti tranne quelli fissati", "Forget all but the pinned ones") };
        b.MouseEnter += delegate { icon.Fill = word.Foreground = new SolidColorBrush(Coral); b.Background = (Brush)host.FindResource("Card"); };
        b.MouseLeave += delegate { icon.Fill = word.Foreground = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)); b.Background = Brushes.Transparent; };
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; clips.RemoveAll(delegate(Clip c) { return !c.Pin; }); RefreshClips(); };
        return b;
    }

    UIElement ClipCard(Clip c)
    {
        var card = new Border { Width = 109, Height = 108, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Background = (Brush)host.FindResource("Card"), ClipToBounds = true };
        string tip;
        if (c.Text != null)
        {
            var t = c.Text.Trim();
            if (!SpecialFace(card, t)) card.Child = new TextBlock { Text = t.Length > 160 ? t.Substring(0, 160) : t, FontSize = 12, LineHeight = 16.5, Foreground = new SolidColorBrush(Color.FromRgb(0xE5, 0xE5, 0xEA)), TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(12, 10, 10, c.Pin ? 32 : 11) };
            tip = t.Length > 300 ? t.Substring(0, 300) + "…" : t;
        }
        else if (c.Png != null)
        {
            card.Background = new ImageBrush(c.Thumb) { Stretch = Stretch.UniformToFill };
            tip = Lang.T("Immagine", "Image");
        }
        else
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new Image { Source = Native.Thumbnail(c.Files[0], 96), Width = 44, Height = 44 });
            sp.Children.Add(new TextBlock { Text = c.Files.Length > 1 ? c.Files.Length + Lang.T(" file", " files") : Path.GetFileName(c.Files[0].TrimEnd('\\')), FontSize = 11, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 7, 8, 0) });
            card.Child = sp;
            tip = string.Join("\n", c.Files);
        }
        card.ToolTip = tip + (prefs["appunti.clic"] == "copia" ? Lang.T("\n\nClic: copia", "\n\nClick: copy") : Lang.T("\n\nClic: incolla dove stavi scrivendo", "\n\nClick: paste where you were typing")) + "" + (c.Png != null ? Lang.T("   Trascina: tienila a galla", "   Drag: keep it floating") : "") + Lang.T("   Clic centrale: togli", "   Middle click: remove");
        // Contorno sopra al contenuto, solo al passaggio del mouse
        var edge = new Border { CornerRadius = new CornerRadius(16), BorderBrush = new SolidColorBrush(Lagoon), BorderThickness = new Thickness(1.6), Opacity = 0, Margin = new Thickness(0, 0, 8, 0), IsHitTestVisible = false };
        var g = new Grid(); g.Children.Add(card); g.Children.Add(edge); ClipDots(g, c);
        Point down = new Point(); bool armed = false; // un'immagine si puo' anche tirare fuori: resta a galla
        card.MouseMove += delegate { if (!armed || (Where() - down).Length < 7) return; armed = false; StepAside(1.2); Float(BitmapFrame.Create(new MemoryStream(c.Png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), Where()); };
        card.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (!armed) return; armed = false; e.Handled = true; UseClip(c); };
        card.MouseEnter += delegate { Fade(edge, 1, 90, 0); };
        card.MouseLeave += delegate { armed = false; Fade(edge, 0, 160, 0); };
        card.MouseDown += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ChangedButton == MouseButton.Middle) { clips.Remove(c); if (c.Pin) SavePins(); RefreshClips(); }
            else if (e.ChangedButton == MouseButton.Left) { if (c.Png != null) { armed = true; down = Where(); } else UseClip(c); }
        };
        return g;
    }

    void UseClip(Clip c)
    {
        if (testDir != null) return;
        if (!PutClip(c)) return;
        PlaceClip(c); RefreshClips();
        StepAside(.8);
        if (prefs["appunti.clic"] == "copia") return;
        // La notch non ruba mai il focus: il testo finisce dove stavi scrivendo
        keybd_event(0x11, 0, 0, UIntPtr.Zero); keybd_event(0x56, 0, 0, UIntPtr.Zero);
        keybd_event(0x56, 0, 2, UIntPtr.Zero); keybd_event(0x11, 0, 2, UIntPtr.Zero);
    }

    bool PutClip(Clip c)
    {
        var d = new DataObject();
        if (c.Text != null) d.SetText(c.Text);
        else if (c.Files != null) { var l = new System.Collections.Specialized.StringCollection(); l.AddRange(c.Files); d.SetFileDropList(l); }
        else using (var m = new MemoryStream(c.Png)) d.SetImage(BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
        for (int i = 0; i < 5; i++)
            try { Clipboard.SetDataObject(d, true); ownCopy = GetClipboardSequenceNumber(); return true; }
            catch { System.Threading.Thread.Sleep(30); }
        return false;
    }

    void BuildClips()
    {
        // La sfumatura dice "ce ne sono altri": c'e' solo se a destra continua davvero
        F<ScrollViewer>("ClipScroll").ScrollChanged += delegate(object s, ScrollChangedEventArgs e)
        {
            var v = (ScrollViewer)s;
            bool more = v.ScrollableWidth - v.HorizontalOffset > 2;
            if (more != (v.OpacityMask != null)) v.OpacityMask = more ? fade : null;
        };
        F<ScrollViewer>("ClipScroll").PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            var v = (ScrollViewer)s;
            bool end = e.Delta < 0 ? v.HorizontalOffset >= v.ScrollableWidth - 1 : v.HorizontalOffset <= 1;
            if (end) return; // in fondo la rotellina torna a cambiare sezione
            e.Handled = true;
            lastStep = DateTime.Now;
            v.ScrollToHorizontalOffset(v.HorizontalOffset - e.Delta);
        };
        F<Border>("OutPick").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (testDir == null) { Audio.NextOutput(); RefreshControls(); } };
        LoadPins(); RefreshClips();
    }

    // ---------- Testo dallo schermo ----------

    // Tutto sul PC, con il lettore di Windows nella lingua del sistema. L'immagine non viene salvata.
    static async Task<string> ReadText(BitmapSource img)
    {
        var engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null) throw new Exception(Lang.T("Manca il lettore di testo di Windows", "The Windows text reader is missing"));
        int w = 0, h = 0;
        var px = await Task.Run(delegate
        {
            // Ingrandito il doppio: i caratteri piccoli si leggono molto meglio
            double k = Math.Max(img.PixelWidth, img.PixelHeight) * 2 <= Windows.Media.Ocr.OcrEngine.MaxImageDimension ? 2 : 1;
            var b = new FormatConvertedBitmap(new TransformedBitmap(img, new ScaleTransform(k, k)), PixelFormats.Bgr32, null, 0);
            w = b.PixelWidth; h = b.PixelHeight;
            var d = new byte[w * h * 4]; b.CopyPixels(d, w * 4, 0);
            for (int i = 3; i < d.Length; i += 4) d[i] = 255;
            return d;
        });
        var writer = new Windows.Storage.Streams.DataWriter(); writer.WriteBytes(px);
        using (var bmp = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))
        {
            var r = await Await(engine.RecognizeAsync(bmp));
            var t = new StringBuilder();
            foreach (var l in r.Lines) t.AppendLine(l.Text);
            return t.ToString().Trim();
        }
    }

    async Task CopyText(int mode)
    {
        if (capturing || Recording) return;
        capturing = true; picked = null; captureError = null;
        try
        {
            HideFromCapture();
            var r = await Choose(mode);
            if (r == null) { StepAside(.6); return; }
            var img = await Take(r.Value);
            StepAside(2.4);
            var reading = ReadText(img);
            Drink(img, r.Value, null, true);
            var text = await reading;
            while (flight != null) await Task.Delay(10);
            if (text.Length == 0) { Fail(Lang.T("Nessun testo trovato", "No text found")); return; }
            lastText = text;
            if (testDir == null) { PutClip(new Clip { Text = text }); ownCopy = 0; ClipboardChanged(); }
            Notice(null, Lang.T("Testo copiato", "Text copied"), "TextIcon");
        }
        catch (Exception e) { Fail(e.Message.Length < 40 ? e.Message : Lang.T("Testo non letto", "Couldn't read the text")); }
        finally { capturing = false; picked = null; HideFromCapture(); }
    }
    string lastText;

    // ---------- Download ----------

    Downloads downloads;
    // Cio' che arriva da solo (download e catture) resta nel ripiano un'ora e non tiene la notch allargata
    readonly Dictionary<string, DateTime> visiting = new Dictionary<string, DateTime>();
    int Kept { get { return files.Count - visiting.Count; } }

    void WatchDownloads()
    {
        if (downloads != null) { downloads.Dispose(); downloads = null; ShowTransfers(new Transfer[0]); }
        if (testDir != null || !prefs.On("download")) return;
        var others = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic };
        downloads = new Downloads(Downloads.Folder, Array.ConvertAll(others, Environment.GetFolderPath), delegate(string[] p) { Dispatcher.BeginInvoke(new Action(delegate { Downloaded(p); })); }, delegate(Transfer[] t) { Dispatcher.BeginInvoke(new Action(delegate { ShowTransfers(t); })); });
    }

    void Downloaded(string[] paths)
    {
        paths = Array.FindAll(paths, delegate(string p) { lock (made) return !made.Contains(p); }); if (paths.Length == 0) return;
        var kept = Array.FindAll(paths, ForShelf);
        foreach (var p in kept) AddVisitor(p);
        // A schermo intero, o mentre stai facendo altro con la notch, arriva in silenzio
        if (fullscreen || open || capturing || Recording || countdown > 0 || flight != null) return;
        var name = paths.Length > 1 ? paths.Length + Lang.T(" download finiti", " downloads done") : Path.GetFileName(paths[0]);
        var icon = kept.Length == 0 ? null : Native.Thumbnail(kept[kept.Length - 1], 96) as BitmapSource;
        if (kept.Length == 0) { Notice(null, name, "DownIcon"); return; }
        if (icon == null) { Notice(null, name, "FolderIcon"); return; }
        double k = PxPerDip;
        double iw = 84.0 * Math.Min(1, (double)icon.PixelWidth / icon.PixelHeight), ih = 84.0 * Math.Min(1, (double)icon.PixelHeight / icon.PixelWidth);
        flight = new Flight(icon, new Rect(Grab.Screen.Width / k / 2 - iw / 2, 128, iw, ih), Grab.Screen.Width / k, Grab.Screen.Height / k, hwnd, testDir != null, .2);
        flight.Note = name; flight.Files = kept;
        HideFromCapture(); Retarget();
    }

    void AddVisitor(string p)
    {
        if (files.Contains(p) && !visiting.ContainsKey(p)) return; // l'avevi gia' messo tu: resta
        files.Remove(p); files.Insert(0, p);
        visiting[p] = DateTime.Now;
        RefreshShelf();
    }

    void ForgetVisitors()
    {
        var gone = new List<string>();
        foreach (var v in visiting) if ((DateTime.Now - v.Value).TotalMinutes > 60 || !files.Contains(v.Key) || !File.Exists(v.Key)) gone.Add(v.Key);
        if (gone.Count == 0 || open) return;
        foreach (var g in gone) { visiting.Remove(g); files.Remove(g); }
        RefreshShelf();
    }
}
