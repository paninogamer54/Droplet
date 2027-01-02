// Il file pronto: quando un programma apre la finestra "Apri" di Windows, la goccia ci porta accanto gli ultimi tre file adatti. Un clic ed e' scelto.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.IO.Path;

partial class NotchWindow
{
    delegate void Winds(IntPtr hook, int what, IntPtr h, int obj, int child, int thread, int time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(int a, int b, IntPtr mod, Winds f, int pid, int thread, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string c, string n);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr h, int id);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, string l, int flags, int ms, out IntPtr r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr ReadMessage(IntPtr h, int m, IntPtr w, StringBuilder l, int flags, int ms, out IntPtr r);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    Winds winds; IntPtr wind; Goccia ready_; IntPtr dialog; readonly HashSet<IntPtr> refused = new HashSet<IntPtr>(); string[] readyFrom; // readyFrom: le cartelle, nelle prove
    bool given; // scelto da qui, o chiusa con la X
    bool ReadyOn { get { return prefs.On("file.pronto"); } }

    void WatchDialogs()
    {
        if (wind != IntPtr.Zero || hwnd == IntPtr.Zero) return; winds = delegate(IntPtr k, int what, IntPtr h_, int obj, int child, int th, int time) { if (ReadyOn && h_ != dialog && ClassOf(h_) == "#32770") DialogSeen(h_); };
        wind = SetWinEventHook(3, 3, IntPtr.Zero, winds, 0, 0, 2); // solo "e' cambiata la finestra davanti"
    }
    static string ClassOf(IntPtr h) { var s = new StringBuilder(64); Native.GetClassName(h, s, 64); return s.ToString(); }
    static string TextOf(IntPtr h) { var s = new StringBuilder(600); IntPtr r; ReadMessage(h, 0x0D, new IntPtr(600), s, 2, 200, out r); return s.ToString(); }

    // La casella "Nome file" c'e' solo nelle finestre per aprire: quelle per salvare ne hanno una diversa
    static IntPtr NameBox(IntPtr d)
    {
        var c = FindWindowEx(d, IntPtr.Zero, "ComboBoxEx32", null); if (c == IntPtr.Zero || GetDlgCtrlID(c) != 1148) return IntPtr.Zero;
        var b = FindWindowEx(c, IntPtr.Zero, "ComboBox", null); return b == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(b, IntPtr.Zero, "Edit", null);
    }

    async void DialogSeen(IntPtr d)
    {
        if (refused.Contains(d) || fullscreen || capturing || Recording) return; IntPtr box = IntPtr.Zero;
        for (int i = 0; i < 25 && box == IntPtr.Zero; i++) { await Task.Delay(60); if (!IsWindowVisible(d)) continue; box = NameBox(d); } // i suoi pezzi arrivano un attimo dopo
        if (box == IntPtr.Zero || dialog == d || !ReadyOn) return; var ok = GetDlgItem(d, 1); if (ok == IntPtr.Zero || Regex.IsMatch(TextOf(ok), @"^&?(salva|save)", RegexOptions.IgnoreCase)) return;
        var app = AppOf(d); if (Ignored(app) >= IgnoredMax) return; // li' non serve: smette di proporsi
        dialog = d; var usual = UsualKind(app); var kinds = Wanted(TextOf(GetDlgItem(d, 1136))); var mine = files.FindAll(delegate(string p) { return !visiting.ContainsKey(p); }); var list = await Task.Run(delegate { return Latest(kinds, mine, 3, usual); });
        if (dialog != d) return; if (list.Count == 0 || !IsWindowVisible(d)) { dialog = IntPtr.Zero; return; }
        ShowReady(d, list, app);
    }

    // "Immagini (*.jpg;*.png)": si propongono solo file che quella finestra accetta. null = vanno bene tutti
    static HashSet<string> Wanted(string filter)
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase); if (filter.Contains("*.*")) return null; foreach (Match m in Regex.Matches(filter, @"\*(\.[\w]+)")) l.Add(m.Groups[1].Value); if (l.Count > 0) return l;
        if (Regex.IsMatch(filter, @"\b(immagin|image|foto|photo|picture)", RegexOptions.IgnoreCase)) return new HashSet<string>(KindExt[2], StringComparer.OrdinalIgnoreCase);
        return Regex.IsMatch(filter, @"\bpdf\b", RegexOptions.IgnoreCase) ? new HashSet<string>(KindExt[1], StringComparer.OrdinalIgnoreCase) : null;
    }

    // Gli ultimi arrivati nelle cartelle di tutti i giorni; prima di tutti quelli che hai messo tu nel ripiano
    List<KeyValuePair<string, DateTime>> Latest(HashSet<string> kinds, List<string> mine, int max, string usual = null)
    {
        var dirs = readyFrom; if (dirs == null)
        {
            string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), vids = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            dirs = new[] { Downloads.Folder, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), docs, pics, vids, Path_(pics, "Screenshots"), Path_(pics, "Schermate"), Path_(pics, "Droplet"), Path_(vids, "Droplet"), Path_(docs, "Droplet") };
        }
        var l = new List<KeyValuePair<string, DateTime>>();
        Func<FileInfo, bool> good = delegate(FileInfo f) { return (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && f.Length > 0 && (kinds != null ? kinds.Contains(f.Extension) : !Runs.IsMatch(f.Name) && !Regex.IsMatch(f.Name, @"^~\$|\.(ini|tmp|part|partial|crdownload|log|dll)$", RegexOptions.IgnoreCase)); };
        foreach (var d in dirs) try { foreach (var f in new DirectoryInfo(d).EnumerateFiles()) if (good(f)) l.Add(new KeyValuePair<string, DateTime>(f.FullName, f.CreationTime > f.LastWriteTime ? f.CreationTime : f.LastWriteTime)); } catch { } // cartella che non c'e'
        l.Sort(delegate(KeyValuePair<string, DateTime> a, KeyValuePair<string, DateTime> b) { return b.Value.CompareTo(a.Value); });
        // In quel programma alleghi quasi sempre PDF: i due piu' recenti passano davanti, il terzo posto resta all'ultimo file arrivato
        if (usual != null && kinds == null) { var same = l.FindAll(delegate(KeyValuePair<string, DateTime> x) { return Path.GetExtension(x.Key).Equals(usual, StringComparison.OrdinalIgnoreCase); }); for (int i = Math.Min(2, same.Count) - 1; i >= 0; i--) { l.Remove(same[i]); l.Insert(0, same[i]); } }
        int at = 0; foreach (var p in mine) try { var f = new FileInfo(p); if (!f.Exists || !good(f)) continue; l.RemoveAll(delegate(KeyValuePair<string, DateTime> x) { return x.Key.Equals(p, StringComparison.OrdinalIgnoreCase); }); l.Insert(Math.Min(at++, l.Count), new KeyValuePair<string, DateTime>(p, DateTime.MinValue)); } catch { }
        return l.Count > max ? l.GetRange(0, max) : l;
    }
    static string Ago(DateTime t)
    {
        if (t == DateTime.MinValue) return Lang.T("nel ripiano", "on the shelf"); var n = DateTime.Now; double m = (n - t).TotalMinutes; if (m < 1.5) return Lang.T("adesso", "just now"); if (m < 60) return Math.Round(m) + Lang.T(" minuti fa", " min ago");
        if (t.Date == n.Date) return Lang.T("oggi alle ", "today at ") + t.ToString("H:mm"); if (t.Date == n.Date.AddDays(-1)) return Lang.T("ieri", "yesterday"); return t.ToString(t.Year == n.Year ? "d MMMM" : "d MMM yyyy", Lang.Culture);
    }

    void ShowReady(IntPtr d, List<KeyValuePair<string, DateTime>> list, string app = null)
    {
        given = false; if (ready_ != null) ready_.Return(); Goccia g = null; g = Born(delegate { if (ready_ == g) ready_ = null; }); ready_ = g; g.Shade = .06; g.Veil = .5; const double W_ = 236; double H_ = 42 + list.Count * 58;
        var face = new Grid { Background = Brushes.Transparent, Width = W_, Height = H_ }; var rows = new StackPanel { Margin = new Thickness(8, 11, 8, 0) }; face.Children.Add(rows);
        rows.Children.Add(new TextBlock { Text = list[0].Value == DateTime.MinValue ? Lang.T("I tuoi file", "Your files") : Lang.T("Ultimi file", "Latest files"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD6)), Margin = new Thickness(12, 0, 0, 6) });
        foreach (var f in list)
        {
            var path = f.Key; var r = new Border { Height = 54, CornerRadius = new CornerRadius(16), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 4), ToolTip = path };
            var line = new Grid(); var pic = Native.Thumbnail(path, 96); line.Children.Add(new Border { Width = 50, Height = 38, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(9, 0, 0, 0), Background = pic == null ? null : new ImageBrush(pic) { Stretch = AllPhotos(new List<string> { path }) ? Stretch.UniformToFill : Stretch.Uniform } });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(69, 0, 10, 1) }; words.Children.Add(new TextBlock { Text = Path.GetFileName(path), FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); words.Children.Add(new TextBlock { Text = Ago(f.Value), FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)) }); line.Children.Add(words); r.Child = line;
            r.MouseEnter += delegate { r.Background = new SolidColorBrush(Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF)); }; r.MouseLeave += delegate { r.Background = Brushes.Transparent; };
            r.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; r.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; GiveFile(d, path); }; rows.Children.Add(r);
        }
        var x = Cross(delegate { refused.Add(d); given = true; ChoseFile(app, null, false); g.Return(); dialog = IntPtr.Zero; }); x.Margin = new Thickness(0, 9, 10, 0); face.Children.Add(x); g.Hover = delegate(bool on) { Fade(x, on ? 1 : 0, on ? 110 : 180, 0); };
        g.Put(g.Body, face, W_, H_); AimReady(g, d, W_, H_, true); g.Body.Size(W_, H_, 24); FollowDialog(g, d, W_, H_, app);
    }
    // Accanto alla finestra, dal lato dove c'e' posto
    void AimReady(Goccia g, IntPtr d, double w_, double h_, bool first)
    {
        double k = PxPerDip; var r = Grab.Window(d); if (r == null) return; double l = r.Value.X / k, t = r.Value.Y / k, right = l + r.Value.Width / k, bottom_ = t + r.Value.Height / k, x = right + 14 + w_ / 2; if (x + w_ / 2 > Floor.Width - 8) x = l - 14 - w_ / 2; if (x - w_ / 2 < 8) x = right - w_ / 2 - 26;
        double y = Math.Max(h_ / 2 + 44, Math.Min(Floor.Height - h_ / 2 - 60, (t + bottom_) / 2)); if (Math.Abs(g.Body.X.Target - x) + Math.Abs(g.Body.Y.Target - y) < 1) return; g.Body.Go(x, y, first ? 80 : 150, first ? 15 : 21); Flow();
    }
    async void FollowDialog(Goccia g, IntPtr d, double w_, double h_, string app)
    {
        int hiddenFor = 0, turn = 0; string typed = null;
        while (ready_ == g && !g.Home && !g.Dead) { await Task.Delay(80); if (g.Home || g.Dead) break; if (!IsWindowVisible(d)) break; hiddenFor = IsIconic(d) ? hiddenFor + 1 : 0; if (hiddenFor > 2) break; if (++turn % 5 == 0) { var t = TextOf(NameBox(d)); if (t.Length > 0) typed = t; } AimReady(g, d, w_, h_, false); }
        // Chiusa scegliendo altro a mano: si impara il tipo di file. Annullata senza scegliere non conta
        if (!given && typed != null && !IsWindowVisible(d)) ChoseFile(app, typed, false);
        g.Return(); if (dialog == d) dialog = IntPtr.Zero;
    }

    async void GiveFile(IntPtr d, string path)
    {
        given = true; var g = ready_; if (!File.Exists(path)) { Fail(Lang.T("Quel file non c'è più", "That file is gone")); return; } var box = NameBox(d); IntPtr r;
        bool sent = box != IntPtr.Zero && SendMessageTimeout(box, 0x0C, IntPtr.Zero, path, 2, 800, out r) != IntPtr.Zero; await Task.Delay(60); sent = sent && TextOf(box) == path;
        if (!sent) { Fail(Lang.T("Questo programma non lo accetta", "This program doesn't accept it")); return; } ChoseFile(AppOf(d), path, true);
        PostMessage(GetDlgItem(d, 1), 0xF5, IntPtr.Zero, IntPtr.Zero); if (g != null) g.Return();
    }
}
