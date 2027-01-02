// Avanzamento dei download e riconoscimento dell'app che sta suonando.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Path = System.IO.Path;
using Point = System.Windows.Point;

// Un download in corso
class Transfer
{
    public string File, Name; public long Done, Total; public double Rate; // Total 0 = non si sa
    public DateTime Born = DateTime.UtcNow, Grown = DateTime.UtcNow; public long First = -1; public int Tries;
    public bool Paused { get { return (DateTime.UtcNow - Grown).TotalSeconds > 4; } }
    // I download di un attimo non si annunciano nemmeno; quelli fermi da un po' si tolgono di mezzo
    public bool Visible { get { return First >= 0 && Done > First && (DateTime.UtcNow - Born).TotalSeconds > 1.2 && (DateTime.UtcNow - Grown).TotalSeconds < 60; } }
    public double Part { get { return Total > 0 ? Math.Min(1, (double)Done / Total) : 0; } }
    public Transfer Copy() { return (Transfer)MemberwiseClone(); }

    public static string Size(long b)
    {
        double v = b; string[] u = { "B", "KB", "MB", "GB", "TB" }; int i = 0;
        while (v >= 1000 && i < 4) { v /= 1024; i++; }
        return v.ToString(i >= 3 && v < 100 ? "0.0" : "0") + " " + u[i];
    }
    public string Detail()
    {
        return Total > 0 ? Size(Done) + Lang.T(" di ", " of ") + Size(Total) : Size(Done);
    }
    public string Left()
    {
        if (Total > 0 && Done >= Total) return Lang.T("Conferma nel browser", "Confirm in the browser"); // Chrome lo chiede per i programmi
        if (Paused) return Lang.T("In pausa", "Paused");
        if (Total <= 0 || Rate < 1) return Rate < 1 ? "" : Size((long)Rate) + "/s";
        double s = (Total - Done) / Rate;
        return s < 60 ? Lang.T("Quasi fatto", "Almost done") : s < 3600 ? Math.Ceiling(s / 60) + " min" : (s / 3600).ToString("0.0") + Lang.T(" ore", " hours");
    }
}

// Chrome, Edge, Brave e simili annotano i download in corso in un piccolo archivio separato dalla cronologia.
// Da li' si leggono solo tre cose: file, nome finale e dimensione totale.
static class Totals
{
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    public static string[] Roots =
    {
        Path.Combine(Local, @"Google\Chrome\User Data"), Path.Combine(Local, @"Microsoft\Edge\User Data"), Path.Combine(Local, @"BraveSoftware\Brave-Browser\User Data"),
        Path.Combine(Local, @"Vivaldi\User Data"), Path.Combine(Local, @"Chromium\User Data"), Path.Combine(Roaming, @"Opera Software\Opera Stable"), Path.Combine(Roaming, @"Opera Software\Opera GX Stable")
    };

    public static bool Find(string file, out string name, out long total)
    {
        name = null; total = 0;
        foreach (var root in Roots)
        {
            if (!Directory.Exists(root)) continue;
            var dirs = new List<string>(Directory.GetDirectories(root)) { root };
            foreach (var d in dirs)
            {
                var db = Path.Combine(d, "shared_proto_db");
                if (!Directory.Exists(db)) continue;
                foreach (var log in Directory.GetFiles(db, "*.log"))
                    try { if (Read(log, file, ref name, ref total)) return true; } catch { }
            }
        }
        return false;
    }

    // Registro LevelDB: blocchi da 32 KB con dentro record, anche spezzati. Vale l'ultima annotazione.
    static bool Read(string log, string file, ref string name, ref long total)
    {
        byte[] b;
        using (var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            if (f.Length > 16 << 20) return false;
            b = new byte[f.Length]; int n = 0, r;
            while (n < b.Length && (r = f.Read(b, n, b.Length - n)) > 0) n += r;
        }
        bool found = false; MemoryStream part = null;
        for (int start = 0; start < b.Length; start += 32768)
            for (int o = start, end = Math.Min(b.Length, start + 32768); o + 7 <= end; )
            {
                int len = b[o + 4] | b[o + 5] << 8, kind = b[o + 6], at = o + 7;
                if (kind == 0 || at + len > end) break;
                o = at + len;
                if (kind == 1) found |= Batch(b, at, len, file, ref name, ref total);
                else
                {
                    if (kind == 2) part = new MemoryStream();
                    if (part == null) continue;
                    part.Write(b, at, len);
                    if (kind == 4) { var all = part.ToArray(); part = null; found |= Batch(all, 0, all.Length, file, ref name, ref total); }
                }
            }
        return found;
    }

    static long Var(byte[] b, ref int i)
    {
        ulong r = 0; int s = 0; byte x;
        do { x = b[i++]; r |= (ulong)(x & 127) << s; s += 7; } while ((x & 128) != 0);
        return (long)r;
    }

    static bool Batch(byte[] b, int at, int len, string file, ref string name, ref long total)
    {
        bool found = false;
        try
        {
            int i = at + 12, end = at + len;
            while (i < end)
            {
                int kind = b[i++], k = (int)Var(b, ref i), key = i; i += k;
                if (kind != 1) continue;
                int v = (int)Var(b, ref i);
                if (Encoding.ASCII.GetString(b, key, k).IndexOf("download,", StringComparison.Ordinal) >= 0) found |= Entry(b, i, v, file, ref name, ref total);
                i += v;
            }
        }
        catch (IndexOutOfRangeException) { } catch (ArgumentException) { } // annotazione scritta a meta'
        return found;
    }

    // Cerca nei livelli annidati il messaggio con dimensione (10), file attuale (13) e file finale (14)
    static bool Entry(byte[] b, int at, int len, string file, ref string name, ref long total)
    {
        int i = at, end = at + len; long size = 0; string now = null, last = null; bool found = false;
        while (i < end)
        {
            long tag = Var(b, ref i); int field = (int)(tag >> 3), wire = (int)(tag & 7);
            if (wire == 0) { long v = Var(b, ref i); if (field == 10) size = v; }
            else if (wire == 1) i += 8;
            else if (wire == 5) i += 4;
            else if (wire == 2)
            {
                int n = (int)Var(b, ref i);
                if (n < 0 || i + n > end) return found;
                if (field == 13) now = Text(b, i, n);
                else if (field == 14) last = Text(b, i, n);
                else if (n > 60 && (field == 1 || field == 4)) found |= Entry(b, i, n, file, ref name, ref total);
                i += n;
            }
            else return found;
        }
        if (now == null || !string.Equals(now, file, StringComparison.OrdinalIgnoreCase) && !string.Equals(last + ".crdownload", file, StringComparison.OrdinalIgnoreCase)) return found;
        if (size > 0) total = size;
        if (last != null) name = Path.GetFileName(last);
        return true;
    }
    static string Text(byte[] b, int at, int n)
    {
        if (n < 8) return null;
        int chars = BitConverter.ToInt32(b, at + 4);
        return chars < 0 || 8 + chars * 2 > n ? null : Encoding.Unicode.GetString(b, at + 8, chars * 2);
    }
}

partial class NotchWindow
{
    // ---------- Download in corso ----------

    readonly List<Transfer> transfers = new List<Transfer>();
    readonly Dictionary<string, TransferCard> cards = new Dictionary<string, TransferCard>();

    // Nella notch chiusa solo cio' che si fa aspettare davvero: un download di pochi secondi lo dice gia' il browser
    const double LongAfter = 8;
    bool LongTransfer { get { return transfers.Exists(delegate(Transfer t) { return testDir != null || (DateTime.UtcNow - t.Born).TotalSeconds > LongAfter; }); } }

    void ShowTransfers(Transfer[] now)
    {
        bool changed = now.Length != transfers.Count;
        for (int i = 0; i < now.Length && !changed; i++) changed = now[i].File != transfers[i].File;
        transfers.Clear(); transfers.AddRange(now);
        foreach (var t in now)
        {
            TransferCard c;
            if (!cards.TryGetValue(t.File, out c)) cards[t.File] = c = new TransferCard(host);
            c.Update(t);
        }
        if (changed)
        {
            foreach (var k in new List<string>(cards.Keys)) if (!transfers.Exists(delegate(Transfer t) { return t.File == k; })) cards.Remove(k);
            RefreshShelf();
        }
        else RefreshCompact();
    }

    // Tutti i download insieme: percentuale se si conosce, altrimenti quanto e' arrivato
    double TransferPart()
    {
        long done = 0, total = 0;
        foreach (var t in transfers) { if (t.Total <= 0) return -1; done += t.Done; total += t.Total; }
        return total > 0 ? Math.Min(1, (double)done / total) : -1;
    }
    string TransferLabel()
    {
        double p = TransferPart(); long done = 0;
        foreach (var t in transfers) done += t.Done;
        return p >= 0 ? Math.Floor(p * 100) + "%" : Transfer.Size(done);
    }

    // Programmi e file enormi si usano dove sono: si avvisa e basta, senza riempire il ripiano
    static readonly HashSet<string> Programs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".iso", ".img" };
    static bool ForShelf(string p)
    {
        try { return !Programs.Contains(Path.GetExtension(p)) && new FileInfo(p).Length < 1L << 30; } catch { return false; }
    }

    // ---------- Quale sezione aprire ----------

    string leftAct, rightAct; // cio' che si vede ora a sinistra e a destra

    static string PageOf(string act)
    {
        switch (act)
        {
            case "rec": return "Capture";
            case "mute": return "Controls";
            case "timer": return "Timer";
            case "music": return "Music";
            case "down": case "files": return "Shelf";
            case "text": return "Clip";
            case "ai": case "agent": case "key": return "Ai";
        }
        return null;
    }

    // Si apre cio' che la notch sta mostrando dalla parte del mouse. Se non mostra nulla, resta l'ultima sezione usata.
    string PageHere(Point p)
    {
        var b = BubbleAt(p);
        var a = b != null ? b.Activity : p.X < HostW / 2 ? leftAct ?? rightAct : rightAct ?? leftAct;
        var target = PageOf(a);
        return target != null && Array.IndexOf(Pages, target) >= 0 ? target : null;
    }

    // ---------- Musica dell'app che hai davanti ----------

    bool musicInFront;
    bool MusicShown { get { return playing && !musicInFront; } }
    static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "chromium", "zen", "arc" };
    IntPtr frontWindow; string frontName, frontId;

    void WatchMusicApp(IntPtr fg)
    {
        bool front = false;
        if (playing && session != null && fg != IntPtr.Zero && fg != hwnd)
            try
            {
                if (fg != frontWindow) { frontWindow = fg; Front.Describe(fg, out frontName, out frontId); }
                front = InFront(session.SourceAppUserModelId, frontName, frontId, Browsers.Contains(frontName ?? "") ? Front.Title(fg) : null, title);
            }
            catch { }
        if (front == musicInFront) return;
        musicInFront = front;
        RefreshCompact();
    }

    // Nel browser conta la scheda: se ne stai guardando un'altra, la musica resta nella notch
    static bool InFront(string source, string process, string appId, string windowTitle, string track)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(process)) return false;
        var ic = StringComparison.OrdinalIgnoreCase;
        string bare = source.EndsWith(".exe", ic) ? Path.GetFileNameWithoutExtension(source) : source;
        bool same = source.Equals(appId, ic) || bare.Equals(process, ic) || bare.StartsWith(process + ".", ic) || source.EndsWith("!" + process, ic) || bare.Equals("308046B0AF4A39CB", ic) && process.Equals("firefox", ic);
        if (!same || !Browsers.Contains(process)) return same;
        if (string.IsNullOrEmpty(track) || windowTitle == null) return false;
        track = track.Trim();
        return windowTitle.IndexOf(track.Length > 40 ? track.Substring(0, 40) : track, ic) >= 0;
    }
}

static class Front
{
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref int n, StringBuilder s);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, int flags, StringBuilder s, ref int n);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);

    public static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }

    public static void Describe(IntPtr h, out string name, out string id)
    {
        int pid; name = id = null;
        GetWindowThreadProcessId(h, out pid);
        var p = OpenProcess(0x1000, false, pid);
        if (p != IntPtr.Zero)
        {
            var s = new StringBuilder(1024); int n = 1024;
            if (QueryFullProcessImageName(p, 0, s, ref n)) name = Path.GetFileNameWithoutExtension(s.ToString());
            s = new StringBuilder(512); n = 512;
            if (GetApplicationUserModelId(p, ref n, s) == 0) id = s.ToString();
            CloseHandle(p);
        }
        // Le app dello Store possono stare dentro una cornice di Windows: l'identita' e' scritta sulla finestra
        if (id == null || name == "ApplicationFrameHost") id = Audio.WindowId(h, SHGetPropertyStoreForWindow) ?? id;
    }
    public delegate int StoreOf(IntPtr h, Guid iid, out object o);
}

// Il riquadro di un download nel ripiano: si riempie di liquido
class TransferCard
{
    public readonly Grid View = new Grid { Width = 206, Height = 88, Margin = new Thickness(0, 0, 8, 0) };
    readonly Liquid liquid = new Liquid(Color.FromRgb(0x4D, 0xE8, 0xC2), 14, .42);
    readonly TextBlock name, main, left;
    public TransferCard(FrameworkElement host)
    {
        var display = (FontFamily)host.FindResource("Display");
        name = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        main = new TextBlock { FontSize = 24, FontWeight = FontWeights.SemiBold, FontFamily = display, Margin = new Thickness(0, -1, 0, -2) };
        left = new TextBlock { FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xD8, 0xD2)), TextTrimming = TextTrimming.CharacterEllipsis };
        System.Windows.Documents.Typography.SetNumeralAlignment(main, FontNumeralAlignment.Tabular);
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 12, 1) };
        sp.Children.Add(name); sp.Children.Add(main); sp.Children.Add(left);
        View.Children.Add(liquid); View.Children.Add(sp);
    }
    public void Update(Transfer t)
    {
        name.Text = t.Name; View.ToolTip = t.Name;
        main.Text = t.Total > 0 ? Math.Floor(t.Part * 100) + "%" : Transfer.Size(t.Done);
        var when = t.Left();
        left.Text = t.Total > 0 && t.Done >= t.Total ? when : t.Total > 0 ? t.Detail() + (when == "" ? "" : "  ·  " + when) : when;
        liquid.Still = t.Paused;
        liquid.Flow(t.Total > 0 ? Math.Max(.02, t.Part) : .3, 500);
    }
}
