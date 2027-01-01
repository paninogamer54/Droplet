// L'indice dei nomi di tutti i file: sta solo in memoria e si rifa' in pochi secondi. Non usa la ricerca di Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class Hit
{
    public string Path, Name, Where; public bool Folder, App, Cloud; public DateTime Changed; public double Score;
    public System.Windows.Media.Geometry Own; public Action Go; // le voci di Droplet: sezioni e impostazioni
}

sealed class FileIndex
{
    // ---------- Contenuto ----------

    struct Entry { public int At, Parent, Stamp; public ushort Len; public sbyte Rank; public byte Kind; } // Kind: 1 cartella, 2 solo online
    sealed class Data
    {
        public char[] Text = new char[1 << 20]; public int Used;
        public Entry[] All = new Entry[1 << 16]; public int Count;
        public int Add(string name, int parent, int stamp, sbyte rank, byte kind)
        {
            if (Used + name.Length > Text.Length) Array.Resize(ref Text, Text.Length * 2);
            if (Count == All.Length) Array.Resize(ref All, All.Length * 2);
            name.CopyTo(0, Text, Used, name.Length);
            All[Count] = new Entry { At = Used, Len = (ushort)name.Length, Parent = parent, Stamp = stamp, Rank = rank, Kind = kind };
            Used += name.Length;
            return Count++;
        }
        public string Name(int i) { return new string(Text, All[i].At, All[i].Len); }
        public string Path(int i)
        {
            var parts = new List<string>();
            for (; i >= 0; i = All[i].Parent) parts.Add(Name(i));
            parts.Reverse();
            return string.Join("\\", parts);
        }
    }
    volatile Data data = new Data();
    volatile List<Hit> apps = new List<Hit>();
    volatile bool building; bool ever;
    DateTime built = DateTime.MinValue;
    public int Count { get { return data.Count; } }
    public bool Building { get { return building; } }
    public bool Ready { get { return ever; } }
    public double Seconds; public bool Gentle; public int AppCount { get { return apps.Count; } }
    public string[] Roots; // per le prove; altrimenti tutti i dischi fissi
    public Action Updated; public volatile Dictionary<string, int> Recent; // nomi aperti di recente, e quanto pesano

    // Maiuscole e accenti non contano
    static readonly char[] Fold = MakeFold();
    static char[] MakeFold()
    {
        var f = new char[65536];
        for (int i = 0; i < 65536; i++)
        {
            char c = (char)i;
            if (c >= 0xC0 && c < 0x250) { var s = c.ToString().Normalize(NormalizationForm.FormD); c = s[0]; }
            f[i] = char.ToLowerInvariant(c);
        }
        return f;
    }

    struct Job { public string Path; public int Index, Left; }

    // ---------- Costruzione ----------

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    struct FoundPacked
    {
        public uint Attr; public long Created, Accessed, Written; public uint SizeHigh, SizeLow, Tag, Reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Short;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileEx(string p, int level, out FoundPacked f, int op, IntPtr z, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool FindNextFile(IntPtr h, out FoundPacked f);
    [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr h, int p);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();

    // Cartelle di servizio: piene di file che nessuno cerca mai per nome
    static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "node_modules", ".git", "__pycache__", "$Recycle.Bin", "System Volume Information", "$WinREAgent", "Recovery", "PerfLogs", "Config.Msi", ".gradle", ".cache", ".nuget", ".npm", "Cache", "Code Cache", "GPUCache", "CacheStorage", "WindowsApps", "$SysReset", "Windows.old", "Service Worker", "Norton sandbox", "Avast sandbox", "PackageCache", "site-packages", ".venv", "venv" };

    // Si aggiorna da solo quando apri la ricerca, se e' vecchio. A riposo non lavora mai.
    public void Refresh(int olderThanSeconds)
    {
        lock (this) { if (building || (DateTime.UtcNow - built).TotalSeconds < olderThanSeconds) return; building = true; }
        var t = new Thread(Build) { IsBackground = true, Name = "Indice" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    void Build()
    {
        if (Gentle || !ever) SetThreadPriority(GetCurrentThread(), 0x10000); else Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
        var sw = Stopwatch.StartNew();
        try
        {
            var d = new Data();
            if (!ever) { if (Roots == null || AppsToo) apps = Programs(); data = d; } // la prima volta i risultati compaiono man mano
            else if (Roots == null || AppsToo) apps = Programs();
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var good = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Downloads.Folder };
            foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic }) good.Add(Environment.GetFolderPath(f));
            var roots = new List<string>(Roots ?? new string[0]);
            if (Roots == null) foreach (var v in DriveInfo.GetDrives()) if (v.DriveType == DriveType.Fixed && v.IsReady) roots.Add(v.Name.TrimEnd('\\'));
            var todo = new Stack<Job>();
            foreach (var r in roots) todo.Push(new Job { Path = r, Index = d.Add(r, -1, 0, 0, 1), Left = 100 });
            while (todo.Count > 0)
            {
                var dir = todo.Pop(); sbyte rank = d.All[dir.Index].Rank;
                FoundPacked f;
                var h = FindFirstFileEx((dir.Path.Length > 240 ? @"\\?\" : "") + dir.Path + @"\*", 1, out f, 0, IntPtr.Zero, 2);
                if (h == new IntPtr(-1)) continue;
                do
                {
                    var n = f.Name;
                    if (n == "." || n == "..") continue;
                    bool folder = (f.Attr & 16) != 0;
                    if ((f.Attr & 6) == 6 || n.StartsWith("~$") || n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || n.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
                    if ((f.Attr & 0x400) != 0 && (f.Tag & 0x20000000) != 0) continue; // collegamenti: si finirebbe a girare in tondo
                    int stamp = f.Written <= 0 ? 0 : (int)(f.Written / 600000000 / 60); // ore
                    byte kind = (byte)((folder ? 1 : 0) | ((f.Attr & 0x441000) != 0 && (f.Attr & 0x401000) != 0 ? 2 : 0));
                    if (!folder) { d.Add(n, dir.Index, stamp, rank, kind); continue; }
                    if (Skip.Contains(n)) continue;
                    var path = dir.Path + "\\" + n;
                    sbyte mine = rank;
                    if (path.Equals(win, StringComparison.OrdinalIgnoreCase) || path.EndsWith(@"\AppData\Local", StringComparison.OrdinalIgnoreCase) || path.EndsWith(@"\AppData\LocalLow", StringComparison.OrdinalIgnoreCase) || path.EndsWith(@"\ProgramData", StringComparison.OrdinalIgnoreCase)) continue;
                    int left = dir.Left - 1;
                    if (n == "Library" && Directory.Exists(dir.Path + @"\ProjectSettings")) continue; // cache di Unity: si ricrea da sola
                    if (n[0] == '.' && n != ".minecraft") continue;
                    // Dentro i programmi si guarda poco in fondo; i giochi di Steam un po' di piu'
                    if (n.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase)) left = 2;
                    else if (n.Equals("common", StringComparison.OrdinalIgnoreCase) && dir.Path.EndsWith("steamapps", StringComparison.OrdinalIgnoreCase)) left = 3;
                    else if (n.Equals("Roaming", StringComparison.OrdinalIgnoreCase) && dir.Path.EndsWith("AppData", StringComparison.OrdinalIgnoreCase)) left = 3;
                    else if (n.Equals("steamapps", StringComparison.OrdinalIgnoreCase)) left = 2;
                    if (good.Contains(path)) mine = 14;
                    else if (Roots == null && d.All[dir.Index].Parent < 0 && !n.Equals("Users", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase)) mine = -10;
                    else if (n.Equals("AppData", StringComparison.OrdinalIgnoreCase) || n.StartsWith("Program Files", StringComparison.OrdinalIgnoreCase) || n.Equals("steamapps", StringComparison.OrdinalIgnoreCase)) mine = -26;
                    else if (n.Equals("XboxGames", StringComparison.OrdinalIgnoreCase)) mine = -26;
                    int me = d.Add(n, dir.Index, stamp, mine, kind);
                    if (left > 0) todo.Push(new Job { Path = path, Index = me, Left = left });
                } while (FindNextFile(h, out f));
                FindClose(h);
            }
            data = d; ever = true;
        }
        catch (Exception) { }
        finally { Seconds = sw.Elapsed.TotalSeconds; built = DateTime.UtcNow; building = false; if (Updated != null) Updated(); }
    }

    // L'app con quel nome: prima quello esatto, poi chi comincia cosi'
    public Hit App(string q)
    {
        Hit best = null; double top = 0; var w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return null;
        foreach (var a in apps)
        {
            if (a.Path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || a.Path.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || a.Path.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)) continue; // manuali messi nel menu Start
            var c = a.Name.ToCharArray(); for (int i = 0; i < c.Length; i++) c[i] = Fold[c[i]]; var n = new string(c); double s = n == q ? 100 : n.StartsWith(q) ? 70 : (" " + n).Contains(" " + q) ? 55 : 0;
            if (s == 0 && Array.TrueForAll(w, delegate(string x) { return (" " + n).Contains(" " + x); })) s = 45; if (s == 0) continue; s -= n.Length * .2; if (s > top) { top = s; best = a; }
        }
        if (best != null) best.Score = top; return best;
    }
    public bool AppsToo; // per le prove

    // Tutte le app installate, comprese quelle dello Store
    static List<Hit> Programs()
    {
        var l = new List<Hit>();
        try
        {
            var shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            var get = System.Reflection.BindingFlags.GetProperty; var call = System.Reflection.BindingFlags.InvokeMethod;
            var ns = shell.GetType().InvokeMember("NameSpace", call, null, shell, new object[] { "shell:AppsFolder" });
            var items = ns.GetType().InvokeMember("Items", call, null, ns, null);
            foreach (var i in (System.Collections.IEnumerable)items)
            {
                var name = (string)i.GetType().InvokeMember("Name", get, null, i, null); var id = (string)i.GetType().InvokeMember("Path", get, null, i, null);
                if (string.IsNullOrEmpty(name) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                var x = name.ToLowerInvariant();
                if (x.Contains("uninstall") || x.Contains("disinstalla") || id.EndsWith(".chm", StringComparison.OrdinalIgnoreCase) || id.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || id.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || id.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) continue;
                l.Add(new Hit { Name = name, Path = @"shell:AppsFolder\" + id, Where = "App", App = true });
            }
        }
        catch { }
        return l;
    }

    // ---------- Ricerca ----------

    // Tutti i file di certi tipi e di un periodo, dal piu' recente. Programmi e cartelle di sistema restano fuori
    public List<Hit> Pick(HashSet<string> ext, DateTime from, DateTime to)
    {
        var d = data; var l = new List<Hit>(); var found = new List<KeyValuePair<int, int>>();
        int a = from <= new DateTime(1980, 1, 1) ? 0 : (int)(from.ToFileTimeUtc() / 600000000 / 60), b = to >= new DateTime(2200, 1, 1) ? int.MaxValue : (int)(to.ToFileTimeUtc() / 600000000 / 60);
        for (int i = 0, n = d.Count; i < n; i++)
        {
            var e = d.All[i]; if ((e.Kind & 1) != 0 || e.Parent < 0 || e.Rank <= -10 || e.Stamp < a || e.Stamp > b) continue;
            if (ext != null) { int dot = -1; for (int k = e.At + e.Len - 1; k > e.At && k > e.At + e.Len - 7; k--) if (d.Text[k] == '.') { dot = k; break; } if (dot < 0 || !ext.Contains(new string(d.Text, dot, e.At + e.Len - dot))) continue; }
            found.Add(new KeyValuePair<int, int>(e.Stamp, i));
        }
        found.Sort(delegate(KeyValuePair<int, int> x, KeyValuePair<int, int> y) { return y.Key.CompareTo(x.Key); });
        foreach (var f in found) { if (l.Count >= 60000) break; var e = d.All[f.Value]; var where = d.Path(e.Parent); var name = d.Name(f.Value); l.Add(new Hit { Name = name, Where = where, Path = where + "\\" + name, Cloud = (e.Kind & 2) != 0, Changed = e.Stamp == 0 ? DateTime.MinValue : DateTime.FromFileTimeUtc((long)e.Stamp * 600000000 * 60).ToLocalTime() }); }
        return l;
    }

    static bool Letter(char c) { return char.IsLetterOrDigit(c); }

    // Quanto bene una parola sta in un nome: 0 = per niente
    static int Fit(char[] t, int at, int len, char[] w)
    {
        int best = 0, n = w.Length, end = at + len - n; char first = w[0];
        for (int i = at; i <= end; i++)
        {
            if (Fold[t[i]] != first) continue;
            int k = 1; while (k < n && Fold[t[i + k]] == w[k]) k++;
            if (k < n) continue;
            bool head = i == at, start = head || !Letter(t[i - 1]) || char.IsUpper(t[i]) && char.IsLower(t[i - 1]) || char.IsDigit(t[i]) != char.IsDigit(t[i - 1]);
            bool stop = i + n == at + len || !Letter(t[i + n]);
            int s = head && stop ? 60 : head ? 50 : start && stop ? 44 : start ? 34 : 14;
            if (s > best) { best = s; if (s == 60) break; }
        }
        return best;
    }

    // Un errore di battitura (lettera sbagliata, in piu' o in meno), con l'algoritmo Bitap
    static bool Near(char[] t, int at, int len, char[] w)
    {
        int n = w.Length; uint r0 = 1, r1 = 3, goal = 1u << n;
        for (int i = at; i < at + len; i++)
        {
            char c = Fold[t[i]]; uint m = 0;
            for (int k = 0; k < n; k++) if (w[k] == c) m |= 2u << k;
            uint was = r0;
            r0 = (r0 << 1) & m | 1;
            r1 = (r1 << 1) & m | (was | r0) << 1 | was | 1;
            if ((r1 & goal) != 0) return true;
        }
        return false;
    }

    // Due lettere scambiate: "dropelt"
    static int Swapped(char[] t, int at, int len, char[] w)
    {
        for (int i = 0; i + 1 < w.Length; i++)
        {
            if (w[i] == w[i + 1]) continue;
            char a = w[i]; var x = (char[])w.Clone(); x[i] = x[i + 1]; x[i + 1] = a;
            if (Fit(t, at, len, x) > 0) return 8;
        }
        return 0;
    }

    public List<Hit> Search(string query, int max, Func<bool> cancelled)
    {
        var words = new List<char[]>();
        foreach (var p in query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var c = p.ToCharArray(); for (int i = 0; i < c.Length; i++) c[i] = Fold[c[i]];
            words.Add(c);
        }
        var result = new List<Hit>();
        if (words.Count == 0) return result;
        Scan(words, false, max, result, cancelled);
        if (result.Count == 0 && words.TrueForAll(delegate(char[] w) { return w.Length < 31; }) && words.Exists(delegate(char[] w) { return w.Length >= 4; })) Scan(words, true, max, result, cancelled);
        return result;
    }

    void Scan(List<char[]> words, bool loose, int max, List<Hit> result, Func<bool> cancelled)
    {
        foreach (var a in apps)
        {
            var t = a.Name.ToCharArray(); double s = Score(t, 0, t.Length, words, loose);
            if (s > 0) Keep(result, max, s + 30, delegate { return new Hit { Name = a.Name, Path = a.Path, Where = a.Where, App = true }; });
        }
        var recent = Recent; var d = data; int count = d.Count, hour = (int)(DateTime.UtcNow.ToFileTimeUtc() / 600000000 / 60);
        var top = new List<KeyValuePair<double, int>>(); double floor = 0;
        for (int i = 0; i < count; i++)
        {
            if ((i & 16383) == 0 && cancelled != null && cancelled()) return;
            var e = d.All[i]; if (e.Parent < 0) continue;
            double s = Score(d.Text, e.At, e.Len, words, loose);
            if (s <= 0)
            {
                // "fattura 2025": una parola nel nome, le altre nelle cartelle che lo contengono
                if (words.Count < 2 || loose) continue;
                s = Spread(d, i, words);
                if (s <= 0) continue;
            }
            int age = hour - e.Stamp;
            s += e.Rank + (age < 24 ? 9 : age < 24 * 7 ? 7 : age < 24 * 30 ? 4 : age < 24 * 365 ? 1 : 0) - Math.Min(8, e.Len * .08) + ((e.Kind & 1) != 0 ? 3 : 0);
            if (recent != null && recent.Count > 0 && (top.Count < max || s + 14 > floor)) { int plus; if (recent.TryGetValue(d.Name(i), out plus)) s += plus; }
            if (top.Count >= max && s <= floor) continue;
            int at = top.FindIndex(delegate(KeyValuePair<double, int> x) { return s > x.Key; });
            top.Insert(at < 0 ? top.Count : at, new KeyValuePair<double, int>(s, i));
            if (top.Count > max) top.RemoveAt(max);
            floor = top[top.Count - 1].Key;
        }
        foreach (var k in top)
        {
            int i = k.Value; var e = d.All[i];
            Keep(result, max, k.Key, delegate { return new Hit { Name = d.Name(i), Path = d.Path(i), Where = d.Path(e.Parent), Folder = (e.Kind & 1) != 0, Cloud = (e.Kind & 2) != 0, Changed = e.Stamp == 0 ? DateTime.MinValue : DateTime.FromFileTimeUtc((long)e.Stamp * 36000000000).ToLocalTime() }; });
        }
    }

    static void Keep(List<Hit> l, int max, double s, Func<Hit> make)
    {
        if (l.Count >= max && s <= l[l.Count - 1].Score) return;
        var h = make(); h.Score = s;
        int at = l.FindIndex(delegate(Hit x) { return s > x.Score; });
        l.Insert(at < 0 ? l.Count : at, h);
        if (l.Count > max) l.RemoveAt(max);
    }

    static double Score(char[] t, int at, int len, List<char[]> words, bool loose)
    {
        double s = 0;
        foreach (var w in words)
        {
            int f = Fit(t, at, len, w);
            if (f == 0 && loose && w.Length >= 4) f = Near(t, at, len, w) ? 8 : Swapped(t, at, len, w);
            if (f == 0) return 0;
            s += f;
        }
        return s / words.Count;
    }

    static double Spread(Data d, int i, List<char[]> words)
    {
        double s = 0; int inName = 0;
        foreach (var w in words) { int f = Fit(d.Text, d.All[i].At, d.All[i].Len, w); if (f > 0) { inName++; s += f; } }
        if (inName == 0) return 0;
        foreach (var w in words)
        {
            if (Fit(d.Text, d.All[i].At, d.All[i].Len, w) > 0) continue;
            int f = 0;
            for (int p = d.All[i].Parent; p >= 0 && f == 0; p = d.All[p].Parent) f = Fit(d.Text, d.All[p].At, d.All[p].Len, w);
            if (f == 0) return 0;
            s += f * .4;
        }
        return s / words.Count - 4;
    }
}
