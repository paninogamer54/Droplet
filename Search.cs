// La ricerca dentro la notch: si scrive e i file compaiono a ogni lettera.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.IO.Path;
using Point = System.Windows.Point;

partial class NotchWindow
{
    public const string Version = "0.5.2";
    const int MaxHits = 6; const double RowH = 46, BarH = 62;
    readonly FileIndex index = new FileIndex();
    readonly Shortcut searchKey = new Shortcut(4, new[] { Lang.T("Alt+Spazio", "Alt+Space"), Lang.T("Ctrl+Spazio", "Ctrl+Space"), Lang.T("Ctrl+Alt+Spazio", "Ctrl+Alt+Space") }, new[] { 0x4001, 0x4002, 0x4003 }, new[] { 0x20, 0x20, 0x20 });
    readonly List<HitRow> rows = new List<HitRow>();
    List<Hit> hits = new List<Hit>();
    bool searching; int searchTurn, chosen; string answered = "";
    IntPtr searchedFrom;
    Action<string, string> launch = delegate(string file, string args) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file, args) { UseShellExecute = true }); };

    double SearchHeight { get { return BarH + (hits.Count > 0 ? hits.Count * RowH + 14 : answered.Length > 0 ? 40 : 0); } }

    void BuildSearch()
    {
        var box = F<TextBox>("SearchBox");
        box.TextChanged += delegate { Ask(); };
        box.PreviewKeyDown += SearchKeys;
        for (int i = 0; i < MaxHits; i++)
        {
            int n = i; var r = new HitRow(host); rows.Add(r);
            F<StackPanel>("Hits").Children.Add(r.View);
            r.View.MouseMove += delegate(object s, MouseEventArgs e) { if (chosen != n) Choose_(n); DragHit(n, e); };
            r.View.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { armedHit = n; hitDown = e.GetPosition(this); };
            r.View.MouseLeftButtonUp += delegate { if (armedHit == n) OpenHit(n, false); armedHit = -1; };
            r.Reveal.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; armedHit = -1; OpenHit(n, true); };
        }
        F<Grid>("Search").MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; Choose_(chosen + (e.Delta < 0 ? 1 : -1)); };
        F<Button>("SearchPill").Click += delegate { StartSearch(); };
        Deactivated += delegate { if (searching && !draggingOut) StopSearch(false); };
        index.Updated = delegate { Dispatcher.BeginInvoke(new Action(delegate { SearchHint(); if (searching) Ask(); })); };
        SearchHint();
    }

    void SearchHint()
    {
        F<TextBlock>("SearchHintText").Text = (searchKey.Name != null ? searchKey.Name + Lang.T(" da qualsiasi finestra", " from any window") : Lang.T("Clicca e scrivi", "Click and type"));
    }

    void StartSearch()
    {
        if (TourKey("cerca")) return;
        if (capturing || countdown > 0) return;
        if (searching) { StopSearch(true); return; }
        if (chatting) StopChat(false);
        searching = true;
        if (testDir == null) { index.Refresh(20); LoadRecent(); } // cio' che hai appena creato si trova comunque: l'indice si rifa' mentre scrivi
        hits = new List<Hit>(); answered = ""; foreach (var r in rows) r.Hide(); ShowHits();
        F<TextBox>("SearchBox").Text = "";
        host.Height = TallH; F<Grid>("Chat").Visibility = Visibility.Collapsed;
        var g = F<Grid>("Search"); g.Visibility = Visibility.Visible; g.IsHitTestVisible = true; Fade(g, 1, 180, 10);
        if (open) Retarget(); else SetOpen(true);
        var o = F<Grid>("Open"); o.IsHitTestVisible = false; Fade(o, 0, 80, 0);
        // Solo per scrivere la notch prende la tastiera; alla chiusura la restituisce a chi l'aveva
        TakeKeyboard(F<TextBox>("SearchBox"));
    }

    // I file che hai aperto di recente, da qualsiasi programma: li tiene gia' Windows, come collegamenti in una cartella
    void LoadRecent()
    {
        Task.Run(delegate
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); var now = DateTime.UtcNow;
            try { foreach (var f in new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.lnk")) { double days = (now - f.LastWriteTimeUtc).TotalDays; d[Path.GetFileNameWithoutExtension(f.Name)] = days < 3 ? 14 : days < 14 ? 10 : 6; } } catch { }
            index.Recent = d;
        });
    }

    void StopSearch(bool giveBack)
    {
        if (!searching) return;
        searching = false; searchTurn++;
        var g = F<Grid>("Search"); g.IsHitTestVisible = false; Sink(g, 170);
        StepAside(.7); Retarget();
        LeaveKeyboard(giveBack);
        Settle(g);
    }

    // A ogni lettera: la ricerca precedente si ferma e parte quella nuova
    async void Ask()
    {
        var q = F<TextBox>("SearchBox").Text.Trim(); int turn = ++searchTurn;
        F<TextBlock>("SearchGhost").Visibility = F<TextBox>("SearchBox").Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (q.Length == 0) { hits = new List<Hit>(); answered = ""; ShowHits(); return; }
        var found = await Task.Run(delegate { return index.Search(q, MaxHits, delegate { return turn != searchTurn; }); });
        if (turn != searchTurn || !searching) return;
        var own = OwnHits(q);
        if (own.Count > 0) { found.InsertRange(found.Count > 0 && found[0].App && own[0].Score < 60 ? 1 : 0, own); if (found.Count > MaxHits) found.RemoveRange(MaxHits, found.Count - MaxHits); }
        AddQuick(found, q); if (found.Count > MaxHits) found.RemoveRange(MaxHits, found.Count - MaxHits);
        bool same = found.Count == hits.Count && answered.Length > 0 && found.TrueForAll(delegate(Hit h) { return hits.Exists(delegate(Hit o) { return o.Path == h.Path; }); });
        hits = found; answered = q;
        if (!same) chosen = 0;
        ShowHits();
    }

    void ShowHits()
    {
        for (int i = 0; i < rows.Count; i++) if (i < hits.Count) rows[i].Show(hits[i], answered, Dispatcher); else rows[i].Leave();
        var none = F<TextBlock>("SearchNone");
        bool nothing = answered.Length > 0 && hits.Count == 0; if (nothing && none.Visibility != Visibility.Visible) Arrive(none, 160, 110);
        none.Visibility = nothing ? Visibility.Visible : Visibility.Collapsed;
        none.Text = index.Building && !index.Ready ? Lang.T("Sto guardando i dischi per la prima volta, un attimo…", "Looking at your drives for the first time, one moment…") : Lang.T("Nessun file con questo nome", "No file with this name");
        Choose_(chosen);
        if (searching) Retarget();
    }

    void Choose_(int n)
    {
        chosen = hits.Count == 0 ? 0 : Math.Max(0, Math.Min(hits.Count - 1, n));
        for (int i = 0; i < rows.Count; i++) rows[i].Chosen(i == chosen && i < hits.Count);
    }

    void SearchKeys(object s, KeyEventArgs e)
    {
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        if (e.Key == Key.Down) Choose_(chosen + 1);
        else if (e.Key == Key.Up) Choose_(chosen - 1);
        else if (e.Key == Key.Enter) OpenHit(chosen, ctrl);
        else if (e.Key == Key.Escape) StopSearch(true);
        else if (e.Key == Key.C && ctrl && F<TextBox>("SearchBox").SelectionLength == 0 && chosen < hits.Count && !hits[chosen].App && hits[chosen].Go == null) { PutClip(new Clip { Files = new[] { hits[chosen].Path } }); StopSearch(true); Notice(null, Lang.T("File copiato", "File copied"), "ClipIcon"); }
        else return;
        e.Handled = true;
    }

    void OpenHit(int n, bool reveal)
    {
        if (n < 0 || n >= hits.Count) return;
        var h = hits[n];
        if (h.Go != null) { StopSearch(true); h.Go(); return; }
        try
        {
            if (h.App) launch("explorer.exe", h.Path);
            else if (reveal) launch("explorer.exe", "/select,\"" + h.Path + "\"");
            else if (h.Folder) launch("explorer.exe", "\"" + h.Path + "\"");
            else launch(h.Path, "");
            StopSearch(false);
        }
        catch { StopSearch(true); Fail(File.Exists(h.Path) ? Lang.T("Non si apre", "Can't open it") : Lang.T("Il file non c'è più", "The file is gone")); }
    }

    int armedHit = -1; Point hitDown;
    void DragHit(int n, MouseEventArgs e)
    {
        if (armedHit != n || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(this) - hitDown).Length < 6 || n >= hits.Count || hits[n].App || hits[n].Go != null) return;
        armedHit = -1; draggingOut = true;
        try { DragDrop.DoDragDrop(rows[n].View, new DataObject(DataFormats.FileDrop, new[] { hits[n].Path }), DragDropEffects.Copy | DragDropEffects.Link); }
        catch { }
        finally { draggingOut = false; StopSearch(false); }
    }
}

// Una riga dei risultati
class HitRow
{
    public readonly Grid View = new Grid { Height = 46, Visibility = Visibility.Collapsed, Cursor = Cursors.Hand };
    public readonly Border Reveal;
    readonly Border back = new Border { CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x2F, 0x28)), Opacity = 0 };
    readonly Image icon = new Image { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0, 0, 0) };
    readonly TextBlock name = new TextBlock { FontSize = 13.5, TextTrimming = TextTrimming.CharacterEllipsis }, where = new TextBlock { FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)) };
    readonly TextBlock when = new TextBlock { FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Foreground = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)) };
    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    string path; bool app;

    public HitRow(FrameworkElement host)
    {
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(50, 0, 84, 1) };
        words.Children.Add(name); words.Children.Add(where);
        Reveal = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 8, 0), Visibility = Visibility.Collapsed, ToolTip = Lang.T("Mostra nella cartella (Ctrl+Invio)", "Show in folder (Ctrl+Enter)") };
        Reveal.Child = new System.Windows.Shapes.Path { Width = 16, Height = 16, Data = (Geometry)host.FindResource("FolderIcon"), Fill = new SolidColorBrush(Color.FromRgb(0x4D, 0xE8, 0xC2)) };
        Reveal.MouseEnter += delegate { Reveal.Background = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)); };
        Reveal.MouseLeave += delegate { Reveal.Background = Brushes.Transparent; };
        View.Background = Brushes.Transparent;
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        foreach (UIElement e in new UIElement[] { back, icon, words, when, Reveal }) View.Children.Add(e);
    }

    // Le righe di troppo svaniscono mentre la notch si accorcia: togliendole subito resterebbe una pancia nera
    bool going;
    public void Leave()
    {
        if (going || View.Visibility != Visibility.Visible) return;
        going = true; var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn } };
        a.Completed += delegate { if (going) Hide(); }; View.BeginAnimation(UIElement.OpacityProperty, a);
    }
    public void Hide() { going = false; View.Visibility = Visibility.Collapsed; }

    public void Chosen(bool on)
    {
        back.Opacity = on ? 1 : 0;
        Reveal.Visibility = on && !app ? Visibility.Visible : Visibility.Collapsed;
        when.Visibility = on && !app ? Visibility.Collapsed : Visibility.Visible;
    }

    public async void Show(Hit h, string query, System.Windows.Threading.Dispatcher ui)
    {
        if (going || View.Visibility != Visibility.Visible) { going = false; NotchWindow.Arrive(View, 120, 0); }
        View.Visibility = Visibility.Visible; app = h.App || h.Go != null;
        Mark(h.Name, query);
        where.Text = h.App ? "App" : h.Go != null ? h.Where : Friendly(h.Where); when.Text = app ? "" : Age(h.Changed);
        View.ToolTip = app ? null : h.Path;
        if (path == h.Path) return;
        path = h.Path;
        if (h.Own != null)
        {
            // Stessa icona della sezione, con il suo respiro intorno
            var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(-4, -4, 24, 24)))); d.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x4D, 0xE8, 0xC2)), null, h.Own));
            icon.Source = new DrawingImage(d); return;
        }
        ImageSource img;
        if (icons.TryGetValue(path, out img)) { icon.Source = img; return; }
        icon.Source = null;
        var p = path; bool plain = h.Cloud; // un file solo online non va scaricato per farne la miniatura
        img = await Task.Run(delegate { return Native.Thumbnail(p, 64, plain); });
        if (icons.Count > 300) icons.Clear();
        if (img != null) icons[p] = img;
        if (path == p) icon.Source = img;
    }

    // In evidenza le lettere che hai scritto
    void Mark(string s, string query)
    {
        var on = new bool[s.Length];
        foreach (var w in query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int at = System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(s, w, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);
            if (at >= 0) for (int i = at; i < Math.Min(s.Length, at + w.Length); i++) on[i] = true;
        }
        name.Inlines.Clear();
        for (int i = 0; i < s.Length; )
        {
            int j = i; while (j < s.Length && on[j] == on[i]) j++;
            name.Inlines.Add(new Run(s.Substring(i, j - i)) { FontWeight = on[i] ? FontWeights.Bold : FontWeights.Normal, Foreground = new SolidColorBrush(on[i] ? Colors.White : Color.FromRgb(0xC7, 0xC7, 0xCC)) });
            i = j;
        }
    }

    static string Friendly(string dir)
    {
        if (dir.StartsWith(Home, StringComparison.OrdinalIgnoreCase)) dir = dir.Length == Home.Length ? Lang.T("Cartella personale", "Personal folder") : dir.Substring(Home.Length + 1);
        var p = dir.Split('\\');
        return p.Length <= 4 ? string.Join(" › ", p) : p[0] + " › … › " + p[p.Length - 2] + " › " + p[p.Length - 1];
    }
    static string Age(DateTime t)
    {
        if (t == DateTime.MinValue) return "";
        int d = (int)(DateTime.Today - t.Date).TotalDays;
        return d <= 0 ? Lang.T("Oggi", "Today") : d == 1 ? Lang.T("Ieri", "Yesterday") : t.ToString(d < 300 ? "d MMM" : "MMM yyyy", Lang.Culture);
    }
}
