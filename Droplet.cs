// Droplet - una notch per Windows, prototipo. Si compila con build.ps1 (nessun SDK richiesto, C# 5).
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;
using WF = System.Windows.Forms;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Path = System.Windows.Shapes.Path;

[assembly: System.Reflection.AssemblyTitle("Droplet")]
[assembly: System.Reflection.AssemblyVersion(NotchWindow.Version)]

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool test = args.Length >= 2 && args[0] == "--test"; // --test <cartella> [1-9]
        string part = args.Length > 2 ? args[2] : "";
        bool first;
        using (var mutex = new System.Threading.Mutex(true, "DropletApp" + (test ? "Test" + part : ""), out first))
        {
            if (!first) return;
            var app = new Application();
            app.Run(new NotchWindow(test ? args[1] : null, part));
        }
    }
}

class Spring
{
    public double X, V, Target;
    public Spring(double x) { X = Target = x; }
    public bool Step(double dt, double k, double c)
    {
        for (int i = 0; i < 4; i++)
        {
            V += (-k * (X - Target) - c * V) * dt / 4;
            X += V * dt / 4;
        }
        if (Math.Abs(X - Target) < .15 && Math.Abs(V) < 3) { X = Target; V = 0; return false; }
        return true;
    }
}

partial class NotchWindow : Window
{
    const double OpenW = 500, OpenH = 144, HostW = 720;
    static readonly Color Amber = Color.FromRgb(0xFF, 0xB3, 0x40);
    static readonly Color Lagoon = Color.FromRgb(0x4D, 0xE8, 0xC2);
    static readonly Color LagoonDeep = Color.FromRgb(0x0D, 0x2F, 0x28);
    static readonly Color Coral = Color.FromRgb(0xFF, 0x6B, 0x5E);
    static readonly Color CoralDeep = Color.FromRgb(0x42, 0x17, 0x13);
    static readonly Color Gray = Color.FromRgb(0x2C, 0x2C, 0x2E);
    static readonly string[] AllPages = { "Music", "Shelf", "Clip", "Capture", "Timer", "Controls", "Settings", "Search" };
    string[] Pages = AllPages; // quelle visibili
    readonly Prefs prefs;

    readonly Grid host;
    readonly string testDir, part;
    readonly Spring w = new Spring(180), h = new Spring(0), top = new Spring(6), bottom = new Spring(12);
    // La terza attivita' si stacca a destra come una goccia, un'eventuale quarta a sinistra
    readonly Bubble[] bubbles = { new Bubble(1), new Bubble(-1) };
    bool animating, open, hover, fullscreen, maximized;
    TimeSpan lastFrame;
    DateTime enteredAt, lastInside, holdUntil;
    string page = "Music";

    readonly DispatcherTimer poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
    readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
    readonly DispatcherTimer second = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
    WF.NotifyIcon tray;
    WF.ContextMenuStrip menu;
    Func<Point> cursor;

    T F<T>(string name) where T : class { return (T)host.FindName(name); }

    public NotchWindow(string testDir, string part)
    {
        this.testDir = testDir;
        this.part = part;
        prefs = new Prefs(testDir != null ? null : DataFile("impostazioni.txt"));
        Title = "Droplet";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;

        using (var s = typeof(NotchWindow).Assembly.GetManifestResourceStream("Droplet.xaml"))
            host = (Grid)XamlReader.Load(s);
        Content = host;
        Application.Current.Resources[typeof(ToolTip)] = host.FindResource("Tip");
        cursor = RealCursor;
        BuildBars();
        BuildSettings();
        BuildCapture();
        BuildClips();
        BuildSearch();
        foreach (var b in bubbles) F<Grid>("Notch").Children.Add(b.Face);
        F<Grid>("RulerHost").Children.Add(ruler);
        F<Grid>("RunLiquid").Children.Add(runLiquid);
        F<Grid>("MicLiquid").Children.Add(micLiquid);
        F<Grid>("AwakeLiquid").Children.Add(awakeLiquid);
        Wire();
        Place();
        SourceInitialized += delegate
        {
            hwnd = new WindowInteropHelper(this).Handle;
            // Non ruba il focus e non compare in Alt+Tab
            Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x08000000 | 0x00000080);
            if (this.testDir != null) return;
            // Microfono muto o attivo da qualsiasi programma
            SetHotkey(prefs["scorciatoia"]);
            shotKey.Window = textKey.Window = searchKey.Window = hwnd;
            searchKey.Load(prefs["scorciatoia.cerca"]); SearchHint();
            shotKey.Load(prefs["scorciatoia.foto"]); textKey.Load(prefs["scorciatoia.testo"]);
            AddClipboardFormatListener(hwnd);
            WatchDownloads();
            HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled)
            {
                if (msg == 0x0312) { if ((int)wp == 2) ShotKeyPressed(); else if ((int)wp == 3) TextKeyPressed(); else if ((int)wp == 4) StartSearch(); else ToggleMic(); handled = true; }
                if (msg == 0x031D) ClipboardChanged();
                return IntPtr.Zero;
            });
        };
        Loaded += async delegate { await Start(); };
        Closed += delegate
        {
            if (Recording) { recorder.Stop(); recorder.Wait(6000); } // il video in corso si chiude bene
            if (mutedByUs) Audio.MuteMics(false); // non lascia il microfono muto senza piu' un pulsante per riattivarlo
            if (tray != null) tray.Dispose();
            if (downloads != null) downloads.Dispose();
        };
    }

    void Place()
    {
        Left = testDir != null ? -4000 : (SystemParameters.PrimaryScreenWidth - HostW) / 2;
        Top = 0;
    }

    async Task Start()
    {
        LoadShelf();
        ApplySections();
        RefreshSettings();
        SetDropHighlight(false); RefreshMusic(); RefreshShelf(); RefreshTimer();
        if (testDir != null) { await RunTest(); return; }
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke(new Action(Place)); };
        BuildTray();
        watch.Tick += delegate { WatchForeground(); WatchMic(++ticks % 4 == 0); if (ticks % 40 == 0) ForgetVisitors(); };
        watch.Start();
        WatchForeground();
        index.Refresh(0);
        await StartMedia();
        // Firma iniziale: fa anche vedere dove si trova la notch
        holdUntil = DateTime.Now.AddSeconds(2.4);
        await ShowBrand(1700);
    }

    async Task ShowBrand(int ms)
    {
        var b = F<Grid>("Brand"); var tabs = F<Canvas>("Tabs");
        b.BeginAnimation(OpacityProperty, null);
        b.Opacity = 1; b.Visibility = Visibility.Visible; tabs.Visibility = Visibility.Hidden;
        SetOpen(true);
        await Task.Delay(ms);
        tabs.Visibility = Visibility.Visible;
        Fade(b, 0, 260, 0);
        await Task.Delay(280);
        b.Visibility = Visibility.Collapsed;
    }

    // ---------- Forma e animazione ----------

    bool HasActivity { get { return MusicShown || timerActive || Kept > 0 || transfers.Count > 0 || HudOn || MuteAlert || Recording || countdown > 0 || ShotOn; } }

    void Retarget()
    {
        double tw, th, tt = 6, tb = 12;
        if (fullscreen && !open && !Recording && countdown == 0 && !ShotOn && flight == null && !(MuteAlert && prefs.On("muto.schermointero"))) { tw = 150; th = 0; }
        else if (open && searching) { tw = OpenW; th = SearchHeight; tt = 14; tb = 30; }
        else if (open) { tw = OpenW; th = OpenH; tt = 14; tb = 36; }
        else if (HasActivity) { tw = 264; th = 30; }
        else if (maximized && prefs.On("assottiglia") && !hover) { tw = 150; th = 6; tt = 2; tb = 4; }
        else { tw = 180; th = 30; }
        if (hover && !open) { tw += 14; th += 4; }
        foreach (var b in bubbles) b.Aim(!open && th >= 30);
        w.Target = tw; h.Target = th; top.Target = tt; bottom.Target = tb;
        // Il ciclo di rendering gira solo durante l'animazione: a riposo non consuma CPU
        if (!animating)
        {
            animating = true;
            lastFrame = TimeSpan.Zero;
            CompositionTarget.Rendering += Frame;
        }
    }

    void Frame(object sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == lastFrame) return;
        double dt = lastFrame == TimeSpan.Zero ? 1.0 / 60 : Math.Min(.033, (now - lastFrame).TotalSeconds);
        lastFrame = now;
        double k = open ? 290 : 330, c = open ? 29 : 34;
        bool a = w.Step(dt, k, c), b = h.Step(dt, k, c), d = top.Step(dt, k, c), f = bottom.Step(dt, k, c);
        bool drops = bubbles[0].Step(dt) | bubbles[1].Step(dt) | StepDrink(dt);
        Apply();
        if (!(a || b || d || f || drops))
        {
            CompositionTarget.Rendering -= Frame;
            animating = false;
        }
    }

    void Apply()
    {
        var notch = F<Grid>("Notch");
        double H = Math.Max(0, h.X), W = w.X;
        notch.Visibility = H < .5 ? Visibility.Collapsed : Visibility.Visible;
        double t = Math.Min(Math.Max(0, top.X), H / 2), r = Math.Min(Math.Max(0, bottom.X), (H - t) / 1.35);
        // Angolo a curvatura continua: parte prima di un arco di cerchio e piega piu' dolcemente
        double p = r * 1.35, q = r * .331;
        double l = (HostW - W) / 2, R = l + W;
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(l, 0), true, true);
            x.QuadraticBezierTo(new Point(l + t, 0), new Point(l + t, t), true, true);
            x.LineTo(new Point(l + t, H - p), true, true);
            x.BezierTo(new Point(l + t, H - q), new Point(l + t + q, H), new Point(l + t + p, H), true, true);
            if (belly.X > .2)
            {
                // Si sporge al centro verso la cattura che sta arrivando
                double m = HostW / 2, b = H + belly.X;
                x.LineTo(new Point(m - 52, H), true, true);
                x.BezierTo(new Point(m - 26, H), new Point(m - 24, b), new Point(m, b), true, true);
                x.BezierTo(new Point(m + 24, b), new Point(m + 26, H), new Point(m + 52, H), true, true);
            }
            x.LineTo(new Point(R - t - p, H), true, true);
            x.BezierTo(new Point(R - t - q, H), new Point(R - t, H - q), new Point(R - t, H - p), true, true);
            x.LineTo(new Point(R - t, t), true, true);
            x.QuadraticBezierTo(new Point(R - t, 0), new Point(R, 0), true, true);
        }
        g.Freeze();
        notch.Clip = bubbles[1].Join(bubbles[0].Join(g, R - t, H, r, t), l + t, H, r, t);
        var shadow = F<Path>("Shadow");
        shadow.Data = g;
        shadow.Visibility = H > 60 ? Visibility.Visible : Visibility.Collapsed;
        shadow.Opacity = Math.Min(1, Math.Max(0, (H - 60) / 100));
        var compact = F<Grid>("Compact");
        compact.Width = Math.Max(0, W - 2 * t);
        compact.Height = open ? 30 : Math.Max(1, H);
    }

    static void Fade(UIElement e, double to, int ms, int delay)
    {
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms))
        { BeginTime = TimeSpan.FromMilliseconds(delay), EasingFunction = new QuadraticEase() });
    }

    void SetOpen(bool value)
    {
        if (open == value) return;
        open = value;
        var o = F<Grid>("Open");
        o.IsHitTestVisible = open;
        if (open)
        {
            o.Visibility = Visibility.Visible;
            lastInside = DateTime.Now;
            poll.Start();
            UpdateProgress();
            lastMini = DateTime.MinValue; RefreshMini();
        }
        else SetDropHighlight(false);
        HideFromCapture();
        Fade(F<Grid>("Compact"), open ? 0 : 1, open ? 90 : 200, open ? 0 : 130);
        if (searching) { o.Visibility = Visibility.Collapsed; o.IsHitTestVisible = false; }
        Fade(o, open ? 1 : 0, open ? 220 : 110, open ? 90 : 0);
        var blur = new System.Windows.Media.Effects.BlurEffect { Radius = open ? 14 : 0 };
        var sharpen = new DoubleAnimation(open ? 0 : 10, TimeSpan.FromMilliseconds(open ? 300 : 120)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        sharpen.Completed += delegate { if (o.Effect == blur) o.Effect = null; };
        o.Effect = blur;
        blur.BeginAnimation(System.Windows.Media.Effects.BlurEffect.RadiusProperty, sharpen);
        var scale = F<ScaleTransform>("OpenScale");
        var anim = new DoubleAnimation(open ? 1 : .86, TimeSpan.FromMilliseconds(open ? 340 : 200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        UpdateSecondTimer();
        Retarget();
    }

    // ---------- Passaggio del mouse ----------

    Point RealCursor()
    {
        Native.POINT p;
        Native.GetCursorPos(out p);
        return host.PointFromScreen(new Point(p.X, p.Y));
    }

    bool CursorInside()
    {
        var p = cursor();
        double m = open ? 10 : 2;
        if (!open && BubbleAt(p) != null) return true;
        return p.Y <= Math.Max(h.X, h.Target) + m && Math.Abs(p.X - HostW / 2) <= Math.Max(w.X, w.Target) / 2 + m;
    }

    Bubble BubbleAt(Point p)
    {
        foreach (var b in bubbles) if (b.Contains(p)) return b;
        return null;
    }

    void OpenHere()
    {
        var target = PageHere(cursor());
        if (target != null) SelectPage(target);
        SetOpen(true);
    }

    void Enter()
    {
        if (!hover) { hover = true; enteredAt = DateTime.Now; Fade(F<Path>("CDrop"), 1, 120, 0); } // a riposo la notch e' solo nera
        lastInside = DateTime.Now;
        poll.Start();
        Retarget();
    }

    void Poll()
    {
        var now = DateTime.Now;
        if (searching) { lastInside = now; return; } // si chiude con Esc o cliccando altrove
        if (CursorInside() || Mouse.Captured != null)
        {
            lastInside = now;
            // Un attimo di attesa evita aperture accidentali mentre si va verso le schede del browser
            if (hover && !open && (now - enteredAt).TotalMilliseconds > OpenDelay) OpenHere();
        }
        else if (!open || ((now - lastInside).TotalMilliseconds > 350 && now > holdUntil))
        {
            hover = false;
            Fade(F<Path>("CDrop"), 0, 120, 0);
            poll.Stop();
            SetOpen(false);
            Retarget();
        }
    }

    void Wire()
    {
        var notch = F<Grid>("Notch");
        F<Grid>("Open").IsHitTestVisible = false;
        notch.MouseEnter += delegate { Enter(); };
        notch.MouseLeftButtonDown += delegate { if (!open) { Enter(); OpenHere(); } };
        notch.MouseRightButtonUp += delegate { if (menu != null) menu.Show(WF.Cursor.Position); };
        poll.Tick += delegate { Poll(); };
        second.Tick += delegate { TickTimer(); if (Recording) TickRecording(); RefreshMini(); if (open) { UpdateProgress(); if (page == "Controls") RefreshControls(); } };

        foreach (var n in AllPages)
        {
            var name = n;
            F<Button>("Tab" + n).Click += delegate { SelectPage(name); if (name == "Search") StartSearch(); };
        }

        notch.DragEnter += OnDrag;
        notch.DragOver += OnDrag;
        notch.DragLeave += delegate { SetDropHighlight(false); };
        notch.Drop += delegate(object s, DragEventArgs e)
        {
            SetDropHighlight(false);
            e.Handled = true;
            if (draggingOut || !e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.None; return; }
            // Si salvano solo i riferimenti: chi trascina non deve spostare nulla
            e.Effects = DropEffect(e);
            AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
        };
        F<Button>("ClearShelf").Click += delegate { files.Clear(); visiting.Clear(); RefreshShelf(); };
        F<ScrollViewer>("ShelfScroll").PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            var v = (ScrollViewer)s;
            if (v.ScrollableWidth <= 0) return; // niente da scorrere qui: la rotellina cambia sezione
            e.Handled = true;
            v.ScrollToHorizontalOffset(v.HorizontalOffset - e.Delta * .6);
        };

        WireControls();
        F<Button>("Prev").Click += delegate { if (session != null) Ignore(session.TrySkipPreviousAsync()); };
        F<Button>("Next").Click += delegate { if (session != null) Ignore(session.TrySkipNextAsync()); };
        F<Button>("Play").Click += delegate { if (session != null) Ignore(session.TryTogglePlayPauseAsync()); };
        F<Grid>("Track").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (session == null || duration <= TimeSpan.Zero) return;
            double f = e.GetPosition((Grid)s).X / ((Grid)s).ActualWidth;
            Ignore(session.TryChangePlaybackPositionAsync((long)(duration.Ticks * Math.Max(0, Math.Min(1, f)))));
        };

        F<Button>("TStart").Click += delegate { StartTimer(TimeSpan.FromMinutes(Math.Round(ruler.Value))); };
        ruler.Changed = delegate { timerDone = false; RefreshTimer(); };
        F<Button>("TStop").Click += delegate { StopTimer(); };
        F<Button>("TPlus").Click += delegate { AddMinute(); };
        F<Button>("TPause").Click += delegate { TogglePause(); };
    }

    // Giostra delle sezioni: per aggiungerne una basta il pulsante "TabX", la griglia "PageX" e il nome in Pages
    static readonly DependencyProperty CarouselProperty = DependencyProperty.Register("Carousel", typeof(double), typeof(NotchWindow),
        new PropertyMetadata(0.0, delegate(DependencyObject d, DependencyPropertyChangedEventArgs e) { ((NotchWindow)d).LayoutTabs((double)e.NewValue); }));
    int carousel;
    DateTime lastStep;

    void LayoutTabs(double at)
    {
        int n = Pages.Length;
        for (int i = 0; i < n; i++)
        {
            double r = (i - at) % n;
            if (r > n / 2.0) r -= n; else if (r < -n / 2.0) r += n;
            double far = Math.Abs(r), scale = Math.Max(.6, 1 - .1 * far);
            var b = F<Button>("Tab" + Pages[i]);
            Canvas.SetTop(b, 38 + r * 38);
            b.Opacity = far <= 1 ? 1 - .35 * far : Math.Max(0, .65 - 1.6 * (far - 1));
            b.IsHitTestVisible = far < 1.3;
            b.RenderTransformOrigin = new Point(.5, .5);
            b.RenderTransform = new ScaleTransform(scale, scale);
        }
    }

    void StepPage(int by)
    {
        int n = Pages.Length;
        SelectPage(Pages[((Array.IndexOf(Pages, page) + by) % n + n) % n]);
    }

    void SelectPage(string p)
    {
        int n = Pages.Length, move = ((Array.IndexOf(Pages, p) - carousel) % n + n) % n;
        if (move > n / 2) move -= n;
        carousel += move;
        page = p;
        if (p == "Controls") RefreshControls();
        HideFromCapture();
        if (p == "Capture") { AimMini(false); lastMini = DateTime.MinValue; RefreshMini(); }
        if (p == "Settings") { ShowSettings(0); RefreshSettings(); }
        BeginAnimation(CarouselProperty, new DoubleAnimation(carousel, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        foreach (var name in AllPages)
        {
            var g = F<Grid>("Page" + name);
            var b = F<Button>("Tab" + name);
            bool on = name == p;
            if (on && g.Visibility != Visibility.Visible)
            {
                g.Opacity = 0; Fade(g, 1, 200, 0);
                var t = new TranslateTransform();
                g.RenderTransform = t;
                t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(move < 0 ? -18 : 18, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
            g.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            b.Background = on ? new SolidColorBrush(LagoonDeep) : Brushes.Transparent;
            b.Foreground = new SolidColorBrush(on ? Lagoon : Color.FromRgb(0xC7, 0xC7, 0xCC));
        }
    }

    void ApplySections()
    {
        var on = new List<string>();
        foreach (var p in AllPages) if (p == "Settings" || prefs.On("sezione." + p)) on.Add(p);
        Pages = on.ToArray();
        foreach (var p in AllPages) F<Button>("Tab" + p).Visibility = on.Contains(p) ? Visibility.Visible : Visibility.Collapsed;
        if (!on.Contains(page)) page = Pages[0];
        carousel = Array.IndexOf(Pages, page);
        BeginAnimation(CarouselProperty, null);
        SetValue(CarouselProperty, (double)carousel);
        LayoutTabs(carousel);
        SelectPage(page);
    }

    // ---------- Impostazioni ----------

    readonly List<Action> settingTiles = new List<Action>();
    DateTime lastFlip;
    IntPtr hwnd;
    int settingsPage;

    void BuildSettings()
    {
        Tile(0, 0, "StartIcon", "Avvio", delegate { return AutoStartOn; }, delegate { return AutoStartOn ? "Insieme a Windows" : "Lo apri tu"; }, delegate { AutoStart = !AutoStart; });
        Tile(0, 1, "PointerIcon", "Apertura", delegate { return true; }, OpenLabel, delegate
        {
            prefs["apertura"] = prefs["apertura"] == null ? "clic" : prefs["apertura"] == "clic" ? "rapida" : null;
        });
        Tile(0, 2, "WindowIcon", "Finestre grandi", delegate { return prefs.On("assottiglia"); }, delegate { return prefs.On("assottiglia") ? "Si assottiglia" : "Resta uguale"; }, delegate { Flip("assottiglia"); Retarget(); });
        Tile(0, 3, "KeysIcon", "Muto rapido", delegate { return hotkey != null; }, delegate { return hotkey ?? (prefs["scorciatoia"] == "no" ? "Spento" : "Tasti occupati"); }, NextHotkey);
        Tile(1, 0, "MicOffIcon", "Avviso muto", delegate { return prefs.On("muto.schermointero"); }, delegate { return prefs.On("muto.schermointero") ? "Anche nei giochi" : "Non nei giochi"; }, delegate { Flip("muto.schermointero"); Retarget(); });
        Tile(1, 1, "BellIcon", "Fine timer", delegate { return prefs.On("suono"); }, delegate { return prefs.On("suono") ? "Con suono" : "In silenzio"; }, delegate { Flip("suono"); });
        SectionsTile();
        Tile(2, 0, "CameraIcon", "Foto rapida", delegate { return shotKey.Name != null; }, delegate { return shotKey.Label(prefs["scorciatoia.foto"]); }, delegate { prefs["scorciatoia.foto"] = shotKey.Next(); });
        Tile(2, 1, "MicIcon", "Voce nei video", delegate { return prefs["video.voce"] == "si"; }, delegate { return prefs["video.voce"] == "si" ? "PC e microfono" : "Solo suoni del PC"; }, delegate { prefs["video.voce"] = prefs["video.voce"] == "si" ? null : "si"; });
        Tile(2, 2, "TimerIcon", "Prima del video", delegate { return prefs.On("video.conto"); }, delegate { return prefs.On("video.conto") ? "Conta 3, 2, 1" : "Parte subito"; }, delegate { Flip("video.conto"); });
        Tile(2, 3, "FolderIcon", "Le tue catture", delegate { return true; }, delegate { return "Apri la cartella"; }, OpenCaptures);
        Tile(3, 0, "TextIcon", "Testo rapido", delegate { return textKey.Name != null; }, delegate { return textKey.Label(prefs["scorciatoia.testo"]); }, delegate { prefs["scorciatoia.testo"] = textKey.Next(); });
        Tile(3, 1, "DownIcon", "Download", delegate { return prefs.On("download"); }, delegate { return prefs.On("download") ? "Vanno nel ripiano" : "Ignorati"; }, delegate { Flip("download"); WatchDownloads(); });
        Tile(3, 2, "ClipIcon", "Clic sugli appunti", delegate { return true; }, delegate { return prefs["appunti.clic"] == "copia" ? "Copia soltanto" : "Incolla subito"; }, delegate { prefs["appunti.clic"] = prefs["appunti.clic"] == "copia" ? null : "copia"; RefreshClips(); });
        Tile(3, 3, "CameraIcon", "Salva le foto", delegate { return prefs.On("foto.salva"); }, delegate { return prefs.On("foto.salva") ? "In Immagini" : "Solo negli appunti"; }, delegate { Flip("foto.salva"); });

        Tile(4, 0, "SearchIcon", "Cerca", delegate { return searchKey.Name != null; }, delegate { return searchKey.Label(prefs["scorciatoia.cerca"]); }, delegate { prefs["scorciatoia.cerca"] = searchKey.Next(); SearchHint(); });
        Tile(4, 1, "DropTile", "Droplet " + Version, delegate { return true; }, delegate { return "Pagina su GitHub"; }, delegate { if (testDir == null) launch("https://github.com/paninogamer54/Droplet", ""); });

        for (int i = 0; i < 5; i++) F<StackPanel>("Dots").Children.Add(new Ellipse { Width = 4, Height = 4, Margin = new Thickness(0, 3, 0, 3) });
        F<Canvas>("Tiles").RenderTransform = new TranslateTransform();
        F<Grid>("PageSettings").MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            int to = settingsPage + (e.Delta < 0 ? 1 : -1);
            bool wait = (DateTime.Now - lastFlip).TotalMilliseconds < 320;
            if (!wait && (to < 0 || to > 4)) return; // finite le schermate, la rotellina cambia sezione
            e.Handled = true;
            if (!wait) ShowSettings(to);
        };
        ShowSettings(0);
    }

    void ShowSettings(int p)
    {
        settingsPage = p;
        lastFlip = DateTime.Now;
        F<Canvas>("Tiles").RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-p * 126, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        var dots = F<StackPanel>("Dots").Children;
        for (int i = 0; i < dots.Count; i++) ((Ellipse)dots[i]).Fill = new SolidColorBrush(i == p ? Color.FromRgb(0xC7, 0xC7, 0xCC) : Color.FromRgb(0x48, 0x48, 0x4A));
    }

    void Flip(string key) { prefs.Set(key, !prefs.On(key)); }
    bool AutoStartOn { get { return testDir == null && AutoStart; } }
    string OpenLabel() { return prefs["apertura"] == "clic" ? "Solo con un clic" : prefs["apertura"] == "rapida" ? "Subito" : "Al passaggio"; }
    double OpenDelay { get { return prefs["apertura"] == "clic" ? double.MaxValue : prefs["apertura"] == "rapida" ? 90 : 260; } }

    static TextBlock Text(string s, double size, FontWeight weight)
    {
        return new TextBlock { Text = s, FontSize = size, FontWeight = weight };
    }

    void Tile(int screen, int slot, string shape, string name, Func<bool> on, Func<string> state, Action click)
    {
        var icon = new Path { Width = 16, Height = 16, Data = (Geometry)host.FindResource(shape), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(15, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var value = Text("", 12, FontWeights.Normal);
        value.Foreground = new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x9F));
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(43, 0, 6, 1) };
        words.Children.Add(Text(name, 13, FontWeights.SemiBold));
        words.Children.Add(value);
        var g = new Grid();
        g.Children.Add(icon); g.Children.Add(words);
        var b = new Button { Style = (Style)host.FindResource("Soft"), Width = 189, Height = 50, Content = g, Background = (Brush)host.FindResource("Card"), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        b.Click += delegate { click(); RefreshSettings(); };
        Canvas.SetLeft(b, slot % 2 * 197); Canvas.SetTop(b, screen * 126 + slot / 2 * 58);
        F<Canvas>("Tiles").Children.Add(b);
        settingTiles.Add(delegate
        {
            icon.Fill = new SolidColorBrush(on() ? Lagoon : Color.FromRgb(0x6A, 0x6A, 0x70));
            value.Text = state();
        });
    }

    // Un riquadro largo con le sezioni: quelle spente spariscono dalla rotella
    void SectionsTile()
    {
        var g = new Grid { Width = 386, Height = 50 };
        g.Children.Add(new Border { Background = (Brush)host.FindResource("Card"), CornerRadius = new CornerRadius(14) });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 1) };
        words.Children.Add(Text("Sezioni", 13, FontWeights.SemiBold));
        var hint = Text("Mostra o nascondi", 12, FontWeights.Normal);
        hint.Foreground = new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x9F));
        words.Children.Add(hint);
        g.Children.Add(words);
        var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 9, 0) };
        g.Children.Add(sp);
        foreach (var n in AllPages)
        {
            if (n == "Settings") continue;
            var name = n;
            var icon = new Path { Width = 16, Height = 16, Data = ((Path)F<Button>("Tab" + name).Content).Data };
            var b = new Button { Width = 32, Height = 32, Margin = new Thickness(1, 0, 0, 0), Content = icon, Style = (Style)host.FindResource(typeof(Button)) };
            b.Click += delegate { Flip("sezione." + name); ApplySections(); ShowSettings(1); RefreshSettings(); };
            sp.Children.Add(b);
            settingTiles.Add(delegate
            {
                bool on = prefs.On("sezione." + name);
                b.Background = on ? new SolidColorBrush(LagoonDeep) : Brushes.Transparent;
                icon.Fill = new SolidColorBrush(on ? Lagoon : Color.FromRgb(0x5A, 0x5A, 0x5F));
            });
        }
        Canvas.SetTop(g, 126 + 58);
        F<Canvas>("Tiles").Children.Add(g);
    }

    void RefreshSettings() { foreach (var r in settingTiles) r(); }

    // Una scorciatoia puo' essere gia' di un altro programma (Ctrl+Alt+M e' spesso di NVIDIA): si prende la prima libera
    static readonly string[] KeyNames = { "Ctrl+Alt+M", "Ctrl+Alt+N", "Ctrl+Shift+M" };
    static readonly int[] KeyMods = { 0x4003, 0x4003, 0x4006 }, KeyCodes = { 0x4D, 0x4E, 0x4D };
    string hotkey; // null = nessuna

    bool TryHotkey(int i)
    {
        if (!Native.RegisterHotKey(hwnd, 1, KeyMods[i], KeyCodes[i])) return false;
        hotkey = KeyNames[i];
        return true;
    }

    void SetHotkey(string wanted)
    {
        if (hwnd == IntPtr.Zero) return;
        if (hotkey != null) Native.UnregisterHotKey(hwnd, 1);
        hotkey = null;
        if (wanted == "no") return;
        int w = Array.IndexOf(KeyNames, wanted);
        if (w >= 0 && TryHotkey(w)) return;
        for (int i = 0; i < KeyNames.Length; i++) if (TryHotkey(i)) return;
    }

    // Dal riquadro: passa alla prossima libera, poi spenta, poi di nuovo la prima
    void NextHotkey()
    {
        if (hwnd == IntPtr.Zero) return;
        int from = Array.IndexOf(KeyNames, hotkey) + 1;
        if (hotkey != null) Native.UnregisterHotKey(hwnd, 1);
        hotkey = null;
        for (int i = from; i < KeyNames.Length; i++) if (TryHotkey(i)) break;
        prefs["scorciatoia"] = hotkey ?? "no";
    }
    // ---------- Finestre a schermo intero e massimizzate ----------

    void WatchForeground()
    {
        bool fs = false, mx = false;
        var fg = Native.GetForegroundWindow();
        if (fg != IntPtr.Zero && fg != new WindowInteropHelper(this).Handle)
        {
            var cls = new StringBuilder(64);
            Native.GetClassName(fg, cls, 64);
            var c = cls.ToString();
            Native.RECT r;
            if (c != "WorkerW" && c != "Progman" && c != "Shell_TrayWnd" && Native.GetWindowRect(fg, out r))
            {
                var s = WF.Screen.PrimaryScreen.Bounds;
                bool zoomed = Native.IsZoomed(fg);
                bool caption = (Native.GetWindowLong(fg, -16) & 0x00C00000) == 0x00C00000;
                bool here = r.Left < s.Right && r.Right > s.Left && r.Top < s.Bottom && r.Bottom > s.Top;
                bool covers = r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
                fs = covers && !(zoomed && caption);
                mx = zoomed && here && !fs;
            }
        }
        WatchMusicApp(fg);
        if (fs != fullscreen || mx != maximized) { fullscreen = fs; maximized = mx; Retarget(); }
    }

    // ---------- Vista chiusa ----------

    void BuildBars()
    {
        var p = F<StackPanel>("CBars");
        for (int i = 0; i < 4; i++)
            p.Children.Add(new Border
            {
                Width = 2.6, Height = 14, CornerRadius = new CornerRadius(1.3), Margin = new Thickness(1.1, 0, 1.1, 0),
                Background = Brushes.White, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, .3)
            });
    }

    bool barsOn;
    void AnimateBars(bool on)
    {
        if (on == barsOn) return;
        barsOn = on;
        var kids = F<StackPanel>("CBars").Children;
        for (int i = 0; i < kids.Count; i++)
        {
            var s = (ScaleTransform)((Border)kids[i]).RenderTransform;
            if (!on) { s.BeginAnimation(ScaleTransform.ScaleYProperty, null); continue; }
            var a = new DoubleAnimation(.25, i % 2 == 0 ? 1 : .8, TimeSpan.FromMilliseconds(new[] { 420, 310, 520, 370 }[i]))
            { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            Timeline.SetDesiredFrameRate(a, 24);
            s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }

    // Ordine di importanza: microfono muto, timer, musica, ripiano. Le prime due attivita' stanno nella notch, le altre nelle gocce.
    void RefreshCompact()
    {
        var acts = new List<string>();
        // La registrazione ha sempre la precedenza: nella notch resta solo il muto, il resto va nelle gocce
        bool rec = Recording || countdown > 0;
        if (rec) { acts.Add("rec"); acts.Add("mute"); }
        else if (MuteAlert) acts.Add("mute");
        if (timerActive) acts.Add("timer");
        if (transfers.Count > 0) acts.Add("down");
        if (MusicShown) acts.Add("music");
        if (Kept > 0 && transfers.Count == 0) acts.Add("files");
        for (int i = 0; i < 2; i++) FillBubble(bubbles[i], acts.Count > i + 2 ? acts[i + 2] : null);
        if (acts.Count > 2) acts.RemoveRange(2, acts.Count - 2);
        bool mute = acts.Contains("mute") && MuteAlert, timer = acts.Contains("timer"), music = acts.Contains("music"), shelf = acts.Contains("files"), down = acts.Contains("down");

        string shape = null, label = null;
        Color tint = Lagoon, textTint = Colors.White;
        bool bars = false, art = false;
        bool shot = ShotOn && !HudOn;
        // A sinistra: di cosa si tratta
        if (shot) { if (captureError == null && noteIcon != null) { shape = noteIcon; tint = Lagoon; } }
        else if (HudOn) shape = hudVolume > 0 ? "SpeakerIcon" : "SpeakerOffIcon";
        else if (mute) { shape = "MicOffIcon"; tint = Coral; }
        else if (music) art = true;
        else if (down) shape = "DownIcon";
        else if (shelf) shape = "FolderIcon";
        else if (timer) { shape = "TimerIcon"; tint = Amber; }
        // A destra: il dettaglio
        if (shot) { if (captureError != null) { label = captureError; textTint = Coral; } }
        else if (HudOn) { }
        else if (rec) label = countdown > 0 ? countdown.ToString() : Fmt(recorder.Elapsed);
        else if (timer) { label = Fmt(Remaining); textTint = Amber; }
        else if (down) label = TransferLabel();
        else if (shelf) label = Kept + " file";
        else if (music) bars = true;
        else if (mute) { label = "Sei muto"; textTint = Coral; }

        bool plain = !shot && !HudOn && !rec, bar = plain && down && !timer && TransferPart() >= 0;
        leftAct = shot ? (noteIcon == "TextIcon" ? "text" : visiting.Count > 0 ? "files" : null) : rec ? "rec" : mute ? "mute" : music ? "music" : down ? "down" : shelf ? "files" : timer ? "timer" : null;
        rightAct = shot ? leftAct : rec ? "rec" : timer ? "timer" : down ? "down" : shelf ? "files" : music ? "music" : mute ? "mute" : null;
        F<Grid>("CDown").Visibility = bar ? Visibility.Visible : Visibility.Collapsed;
        if (bar) F<Border>("CDownFill").Width = Math.Max(5, 96 * TransferPart());
        // Con il timer a destra, la percentuale sta accanto alla freccia
        F<TextBlock>("CSide").Visibility = plain && down && timer && !mute ? Visibility.Visible : Visibility.Collapsed;
        if (down) F<TextBlock>("CSide").Text = TransferLabel();
        bool dot = rec && !shot && !HudOn, done = shot && captureError == null;
        F<Ellipse>("CRec").Visibility = dot ? Visibility.Visible : Visibility.Collapsed;
        F<Ellipse>("CRec").Fill = new SolidColorBrush(Recording && recorder.Paused ? Color.FromRgb(0x8E, 0x8E, 0x93) : Coral);
        Pulse(Recording && !recorder.Paused);
        F<Grid>("CCheck").Visibility = done ? Visibility.Visible : Visibility.Collapsed;
        F<Border>("CShot").Visibility = done && noteIcon == null ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("CNote").Visibility = done && note != null ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("CNote").Text = note ?? "";
        F<TextBlock>("CNote").Margin = new Thickness(noteIcon != null ? 34 : 44, 0, 36, 0);
        F<Path>("CIcon").Margin = new Thickness(dot ? 28 : 10, 0, 0, 0);
        var icon = F<Path>("CIcon"); var text = F<TextBlock>("CText");
        F<Border>("CArt").Visibility = art ? Visibility.Visible : Visibility.Collapsed;
        icon.Visibility = shape != null ? Visibility.Visible : Visibility.Collapsed;
        if (shape != null) { icon.Data = (Geometry)host.FindResource(shape); icon.Fill = new SolidColorBrush(tint); }
        F<StackPanel>("CBars").Visibility = bars ? Visibility.Visible : Visibility.Collapsed;
        text.Visibility = label != null ? Visibility.Visible : Visibility.Collapsed;
        if (label != null) { text.Text = label; text.Foreground = new SolidColorBrush(textTint); }
        F<Grid>("CHud").Visibility = HudOn ? Visibility.Visible : Visibility.Collapsed;
        F<Border>("CHudFill").Width = 150 * Math.Max(0, Math.Min(1, hudVolume));
        F<Path>("CDrop").Visibility = HasActivity ? Visibility.Collapsed : Visibility.Visible;
        AnimateBars(bars);
        Retarget();
    }

    void FillBubble(Bubble b, string activity)
    {
        b.Activity = activity;
        if (activity == null) return; // il contenuto resta visibile mentre la goccia si riattacca
        bool music = activity == "music";
        b.Cover.Background = music ? F<Border>("CArt").Background : null;
        bool timer = activity == "timer";
        b.Icon.Data = music ? null : (Geometry)host.FindResource(timer ? "TimerIcon" : activity == "down" ? "DownIcon" : "FolderIcon");
        b.Icon.Fill = new SolidColorBrush(timer ? Amber : Lagoon);
    }

    void TickRecording()
    {
        F<TextBlock>("RecTime").Text = Fmt(recorder.Elapsed);
        if (!ShotOn && !HudOn) F<TextBlock>("CText").Text = Fmt(recorder.Elapsed);
    }

    void OpenCaptures()
    {
        if (testDir != null) return;
        var a = Folder(Environment.SpecialFolder.MyPictures); var b = Folder(Environment.SpecialFolder.MyVideos);
        DateTime ta = Directory.Exists(a) ? Directory.GetLastWriteTime(a) : DateTime.MinValue, tb = Directory.Exists(b) ? Directory.GetLastWriteTime(b) : DateTime.MinValue;
        var dir = tb > ta ? b : a; // quella usata per ultima
        try { Directory.CreateDirectory(dir); System.Diagnostics.Process.Start(dir); } catch { }
    }

    static string Fmt(TimeSpan t)
    {
        return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds)
                                 : string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
    }

    // ---------- Musica ----------

    GlobalSystemMediaTransportControlsSessionManager manager;
    GlobalSystemMediaTransportControlsSession session;
    bool playing;
    string title, artist;
    BitmapSource cover;
    TimeSpan position, duration;
    DateTimeOffset positionAt;
    int mediaVersion;

    static Task<T> Await<T>(IAsyncOperation<T> op)
    {
        var tcs = new TaskCompletionSource<T>();
        op.Completed = delegate(IAsyncOperation<T> o, AsyncStatus s)
        {
            try { tcs.TrySetResult(o.GetResults()); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        };
        return tcs.Task;
    }

    static async void Ignore(IAsyncOperation<bool> op) { try { await Await(op); } catch { } }

    void UI(Action a) { Dispatcher.BeginInvoke(a); }

    async Task StartMedia()
    {
        try
        {
            manager = await Await(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            manager.CurrentSessionChanged += delegate { UI(AttachSession); };
            AttachSession();
        }
        catch { manager = null; }
    }

    void AttachSession()
    {
        try
        {
            session = manager.GetCurrentSession();
            mediaVersion++;
            if (session == null) { playing = false; title = artist = null; cover = null; duration = TimeSpan.Zero; RefreshMusic(); return; }
            var mine = session;
            mine.MediaPropertiesChanged += delegate { UI(delegate { if (session == mine) LoadTrack(mine); }); };
            mine.PlaybackInfoChanged += delegate { UI(delegate { if (session == mine) { ReadPlayback(); RefreshMusic(); } }); };
            mine.TimelinePropertiesChanged += delegate { UI(delegate { if (session == mine) { ReadTimeline(); UpdateProgress(); } }); };
            ReadPlayback(); ReadTimeline(); LoadTrack(mine);
        }
        catch { session = null; playing = false; RefreshMusic(); }
    }

    void ReadPlayback()
    {
        try { playing = session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
        catch { playing = false; }
        ReadTimeline();
    }

    void ReadTimeline()
    {
        try
        {
            var t = session.GetTimelineProperties();
            position = t.Position - t.StartTime; duration = t.EndTime - t.StartTime; positionAt = t.LastUpdatedTime;
        }
        catch { duration = TimeSpan.Zero; }
    }

    async void LoadTrack(GlobalSystemMediaTransportControlsSession s)
    {
        int v = ++mediaVersion;
        try
        {
            var p = await Await(s.TryGetMediaPropertiesAsync());
            BitmapSource img = null;
            if (p.Thumbnail != null)
            {
                try
                {
                    var stream = await Await(p.Thumbnail.OpenReadAsync());
                    var reader = new DataReader(stream.GetInputStreamAt(0));
                    var size = (uint)stream.Size;
                    var tcs = new TaskCompletionSource<uint>();
                    reader.LoadAsync(size).Completed = delegate(IAsyncOperation<uint> o, AsyncStatus st)
                    { try { tcs.TrySetResult(o.GetResults()); } catch (Exception ex) { tcs.TrySetException(ex); } };
                    var bytes = new byte[await tcs.Task];
                    reader.ReadBytes(bytes);
                    var b = new BitmapImage();
                    b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelHeight = 240;
                    b.StreamSource = new MemoryStream(bytes); b.EndInit(); b.Freeze();
                    img = b;
                }
                catch { img = null; }
            }
            if (v != mediaVersion) return; // nel frattempo e' cambiato brano
            title = p.Title; artist = p.Artist; cover = img;
            RefreshMusic();
        }
        catch { }
    }

    void RefreshMusic()
    {
        bool any = !string.IsNullOrEmpty(title);
        F<TextBlock>("Title").Text = any ? title : "Niente in riproduzione";
        F<TextBlock>("Artist").Text = any ? artist : "Avvia un brano o un video: apparirà qui";
        F<StackPanel>("Controls").Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        F<Button>("Play").Content = playing ? "\uF8AE" : "\uF5B0";
        var tint = cover != null ? Dominant(cover) : Color.FromRgb(0xD0, 0xD0, 0xD5);
        Brush fill = cover != null ? (Brush)new ImageBrush(cover) { Stretch = Stretch.UniformToFill }
                                   : new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E));
        F<Border>("Art").Background = fill;
        F<Border>("CArt").Background = cover != null ? fill : new SolidColorBrush(Color.FromRgb(0x48, 0x48, 0x4A));
        F<Path>("ArtIcon").Visibility = cover != null ? Visibility.Collapsed : Visibility.Visible;
        var glow = F<Ellipse>("Glow");
        glow.Fill = new SolidColorBrush(tint);
        glow.Visibility = cover != null ? Visibility.Visible : Visibility.Collapsed;
        foreach (Border b in F<StackPanel>("CBars").Children) b.Background = new SolidColorBrush(tint);
        UpdateProgress();
        UpdateSecondTimer();
        RefreshCompact();
    }

    void UpdateProgress()
    {
        var seek = F<Grid>("Seek");
        if (duration <= TimeSpan.Zero || string.IsNullOrEmpty(title)) { seek.Visibility = Visibility.Collapsed; return; }
        seek.Visibility = Visibility.Visible;
        var p = position;
        if (playing) p += DateTimeOffset.Now - positionAt;
        if (p < TimeSpan.Zero) p = TimeSpan.Zero;
        if (p > duration) p = duration;
        F<TextBlock>("PosText").Text = Fmt(p);
        F<TextBlock>("DurText").Text = "-" + Fmt(duration - p);
        F<Border>("Fill").Width = Math.Max(0, F<Grid>("Track").ActualWidth * p.TotalSeconds / duration.TotalSeconds);
    }

    // Colore piu' vivo della copertina, schiarito perche' si legga sul nero
    static Color Dominant(BitmapSource src)
    {
        var small = new FormatConvertedBitmap(new TransformedBitmap(src, new ScaleTransform(12.0 / src.PixelWidth, 12.0 / src.PixelHeight)), PixelFormats.Bgra32, null, 0);
        int n = small.PixelWidth * small.PixelHeight;
        var px = new byte[n * 4];
        small.CopyPixels(px, small.PixelWidth * 4, 0);
        double r = 0, g = 0, b = 0, sum = 0;
        for (int i = 0; i < n * 4; i += 4)
        {
            double mx = Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), mn = Math.Min(px[i], Math.Min(px[i + 1], px[i + 2]));
            double k = (mx - mn) * (mx - mn) + 1;
            b += px[i] * k; g += px[i + 1] * k; r += px[i + 2] * k; sum += k;
        }
        r /= sum; g /= sum; b /= sum;
        double peak = Math.Max(1, Math.Max(r, Math.Max(g, b))), f = Math.Max(1, 215 / peak);
        return Color.FromRgb((byte)Math.Min(255, r * f), (byte)Math.Min(255, g * f), (byte)Math.Min(255, b * f));
    }

    // ---------- Ripiano file ----------

    readonly List<string> files = new List<string>();
    bool draggingOut;

    static DragDropEffects DropEffect(DragEventArgs e)
    {
        return (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : e.AllowedEffects & DragDropEffects.Copy;
    }

    void OnDrag(object s, DragEventArgs e)
    {
        e.Handled = true;
        if (draggingOut || !e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.None; return; }
        e.Effects = DropEffect(e);
        if (!open) { Enter(); SetOpen(true); }
        if (page != "Shelf") SelectPage("Shelf");
        SetDropHighlight(true);
    }

    void SetDropHighlight(bool on)
    {
        var z = F<Rectangle>("Zone");
        z.Stroke = on ? new SolidColorBrush(Lagoon) : Brushes.Transparent;
        z.Fill = new SolidColorBrush(on ? Color.FromRgb(0x0A, 0x21, 0x1C) : Color.FromRgb(0x16, 0x16, 0x18));
    }

    void AddFiles(string[] paths)
    {
        foreach (var p in paths) { visiting.Remove(p); if (!files.Contains(p)) files.Add(p); }
        RefreshShelf();
    }

    void RefreshShelf()
    {
        var items = F<StackPanel>("Items");
        items.Children.Clear();
        foreach (var t in transfers)
        {
            var v = cards[t.File].View;
            if (v.Parent != null) ((Panel)v.Parent).Children.Remove(v);
            items.Children.Add(v);
        }
        foreach (var p in files) items.Children.Add(Tile(p));
        F<StackPanel>("ShelfEmpty").Visibility = files.Count + transfers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SaveShelf();
        F<Button>("ClearShelf").Visibility = files.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        RefreshCompact();
    }

    UIElement Tile(string path)
    {
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        sp.Children.Add(new Image { Source = Native.Thumbnail(path, 96), Width = 48, Height = 48, Stretch = Stretch.Uniform });
        sp.Children.Add(new TextBlock
        {
            Text = System.IO.Path.GetFileName(path.TrimEnd('\\')), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center, Margin = new Thickness(4, 6, 4, 0)
        });
        var tile = new Border
        {
            Child = sp, Width = 80, Height = 88, CornerRadius = new CornerRadius(12), Background = Brushes.Transparent, Cursor = Cursors.Hand,
            ToolTip = path + "\nTrascina per copiarlo, doppio clic per aprirlo, clic centrale per toglierlo"
        };
        tile.MouseEnter += delegate { tile.Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2E)); };
        tile.MouseLeave += delegate { tile.Background = Brushes.Transparent; };
        Point down = new Point();
        bool armed = false;
        tile.MouseDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle) { files.Remove(path); visiting.Remove(path); RefreshShelf(); return; }
            if (e.ChangedButton != MouseButton.Left) return;
            down = e.GetPosition(this); armed = true;
            if (e.ClickCount == 2)
            {
                armed = false;
                try { System.Diagnostics.Process.Start(path); } catch { }
            }
        };
        tile.MouseUp += delegate { armed = false; };
        tile.MouseMove += delegate(object s, MouseEventArgs e)
        {
            if (!armed || e.LeftButton != MouseButtonState.Pressed) return;
            if ((e.GetPosition(this) - down).Length < 6) return;
            armed = false;
            draggingOut = true;
            // Solo copia: l'originale non viene mai spostato
            try { DragDrop.DoDragDrop(tile, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy); }
            catch { }
            finally { draggingOut = false; }
        };
        return tile;
    }

    // I percorsi restano in un file accanto al programma, cosi' il ripiano sopravvive a un riavvio
    static string DataFile(string name) { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name); }
    static string ShelfFile { get { return DataFile("ripiano.txt"); } }
    void LoadShelf()
    {
        if (testDir != null) return;
        try { foreach (var p in File.ReadAllLines(ShelfFile)) if (File.Exists(p) || Directory.Exists(p)) files.Add(p); } catch { }
        shelfLoaded = true;
    }
    void SaveShelf() { if (shelfLoaded) try { File.WriteAllLines(ShelfFile, files.FindAll(delegate(string p) { return !visiting.ContainsKey(p); })); } catch { } }
    bool shelfLoaded;

    // ---------- Volume, microfono, schermo ----------

    bool micMuted, micInUse, mutedByUs, awake;
    int ticks;
    float hudVolume;
    DateTime hudUntil;
    readonly DispatcherTimer hudTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    bool HudOn { get { return DateTime.Now < hudUntil; } }
    bool MuteAlert { get { return micMuted; } }

    void WireControls()
    {
        F<Grid>("Notch").MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            if (searching) return;
            if (open)
            {
                // Aperta: la rotellina fa scorrere le sezioni, una per volta
                if ((DateTime.Now - lastStep).TotalMilliseconds < 170) return;
                lastStep = DateTime.Now;
                StepPage(e.Delta < 0 ? 1 : -1);
                return;
            }
            enteredAt = DateTime.Now.AddMilliseconds(1200); // non si apre mentre regoli il volume
            float v = NudgeVolume(e.Delta);
            if (v >= 0) ShowHud(v);
        };
        F<Grid>("VolTrack").MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; NudgeVolume(e.Delta); RefreshControls(); };
        hudTimer.Tick += delegate { if (!HudOn) { hudTimer.Stop(); RefreshCompact(); } };

        var track = F<Grid>("VolTrack");
        Action<MouseEventArgs> set = delegate(MouseEventArgs e)
        {
            Audio.SetVolume((float)Math.Max(0, Math.Min(1, e.GetPosition(track).X / track.ActualWidth)));
            RefreshControls();
        };
        track.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { track.CaptureMouse(); set(e); };
        track.MouseMove += delegate(object s, MouseEventArgs e) { if (track.IsMouseCaptured) set(e); };
        track.MouseLeftButtonUp += delegate { track.ReleaseMouseCapture(); };
        F<Button>("MicButton").Click += delegate { ToggleMic(); };
        F<Button>("AwakeButton").Click += delegate { SetAwake(!awake); };
    }

    static float NudgeVolume(int delta)
    {
        float v = Audio.GetVolume();
        if (v < 0) return v;
        v = (float)Math.Max(0, Math.Min(1, Math.Round(v * 50 + delta / 120.0) / 50));
        Audio.SetVolume(v);
        return v;
    }

    void ShowHud(float v)
    {
        hudVolume = v;
        hudUntil = DateTime.Now.AddMilliseconds(1200);
        hudTimer.Start();
        RefreshCompact();
    }

    void ToggleMic()
    {
        bool? m = Audio.GetMute(Audio.Input);
        if (m == null) return;
        Audio.MuteMics(!m.Value);
        micMuted = mutedByUs = !m.Value;
        if (!open)
        {
            // Conferma visibile anche quando nessun programma sta usando il microfono
            SelectPage("Controls");
            holdUntil = DateTime.Now.AddSeconds(1.4);
            SetOpen(true);
        }
        RefreshControls(); RefreshCompact();
    }

    void WatchMic(bool checkUse)
    {
        bool used = checkUse ? Audio.MicInUse() : micInUse, muted = Audio.GetMute(Audio.Input) == true;
        if (used == micInUse && muted == micMuted) return;
        micInUse = used; micMuted = muted;
        if (!muted) mutedByUs = false;
        RefreshCompact();
    }

    void SetAwake(bool on)
    {
        awake = on;
        Native.SetThreadExecutionState(on ? 0x80000003 : 0x80000000);
        RefreshControls();
    }

    void RefreshControls()
    {
        float v = Audio.GetVolume();
        bool off = v <= 0 || Audio.GetMute(Audio.Output) == true;
        bool? mic = Audio.GetMute(Audio.Input);
        if (testDir == null) micMuted = mic == true;
        DrawControls(v, off, Audio.OutputName(), testDir != null || mic != null);
    }

    void DrawControls(float v, bool off, string device, bool hasMic)
    {
        F<Path>("OutSwap").Visibility = testDir != null || Audio.Outputs().Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("OutName").Text = v < 0 ? "Nessuna uscita audio" : device;
        F<TextBlock>("VolText").Text = v < 0 ? "" : off ? "Muto" : Math.Round(v * 100) + "%";
        // Mai piu' corto della sua altezza: le estremita' restano sempre tonde
        F<Border>("VolFill").Width = v <= 0 ? 0 : Math.Max(12, 386 * v);
        F<Border>("VolFill").Opacity = off ? .35 : 1;
        F<Path>("VolIcon").Data = (Geometry)host.FindResource(off ? "SpeakerOffIcon" : "SpeakerIcon");

        F<Button>("MicButton").IsEnabled = hasMic;
        F<Path>("MicGlyph").Data = (Geometry)host.FindResource(micMuted ? "MicOffIcon" : "MicIcon");
        F<Path>("MicGlyph").Fill = micMuted ? new SolidColorBrush(Coral) : Brushes.White;
        F<TextBlock>("MicState").Text = !hasMic ? "Non trovato" : (micMuted ? "Muto" : micInUse ? "In uso" : "Attivo") + (hotkey != null ? ", " + hotkey : "");
        micLiquid.Flow(micMuted ? 1 : 0, 600);
        F<Path>("AwakeGlyph").Fill = awake ? new SolidColorBrush(Lagoon) : Brushes.White;
        F<TextBlock>("AwakeState").Text = awake ? "Resta acceso" : "Si spegne da solo";
        awakeLiquid.Flow(awake ? 1 : 0, 600);
    }

    readonly Liquid micLiquid = new Liquid(Coral, 14, .42), awakeLiquid = new Liquid(Lagoon, 14, .42), runLiquid = new Liquid(Amber, 18, .62);
    readonly Ruler ruler = new Ruler();

    // ---------- Timer ----------

    bool timerActive, timerPaused, timerDone;
    DateTime timerEnd;
    TimeSpan timerLeft, timerTotal;

    TimeSpan Remaining
    {
        get
        {
            var t = timerPaused ? timerLeft : timerEnd - DateTime.Now;
            return t < TimeSpan.Zero ? TimeSpan.Zero : TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds));
        }
    }

    void StartTimer(TimeSpan t)
    {
        timerTotal = t; timerEnd = DateTime.Now + t; timerActive = true; timerPaused = timerDone = false;
        UpdateSecondTimer(); RefreshTimer();
    }
    void StopTimer() { timerActive = timerPaused = timerDone = false; UpdateSecondTimer(); RefreshTimer(); }
    void AddMinute()
    {
        var m = TimeSpan.FromMinutes(1);
        timerTotal += m; timerEnd += m; timerLeft += m; RefreshTimer();
    }
    void TogglePause()
    {
        if (timerPaused) timerEnd = DateTime.Now + timerLeft; else timerLeft = timerEnd - DateTime.Now;
        timerPaused = !timerPaused;
        UpdateSecondTimer(); RefreshTimer();
    }

    void UpdateSecondTimer() { second.IsEnabled = open || (timerActive && !timerPaused) || Recording; }

    void TickTimer()
    {
        if (!timerActive || timerPaused) return;
        if (DateTime.Now >= timerEnd)
        {
            timerActive = false; timerDone = true;
            if (testDir == null && prefs.On("suono")) System.Media.SystemSounds.Exclamation.Play();
            holdUntil = DateTime.Now.AddSeconds(6);
            SelectPage("Timer");
            RefreshTimer();
            SetOpen(true);
            return;
        }
        RefreshTimer();
    }

    void RefreshTimer()
    {
        F<TextBlock>("SetText").Text = Math.Round(ruler.Value).ToString();
        F<TextBlock>("TimerTitle").Visibility = timerDone ? Visibility.Visible : Visibility.Collapsed;
        F<StackPanel>("IdleTime").Visibility = timerDone ? Visibility.Collapsed : Visibility.Visible;
        if (!timerActive) runLiquid.Flow(0, 1); // al prossimo avvio il liquido risale dal fondo
        if (timerActive)
        {
            var left = timerPaused ? timerLeft : timerEnd - DateTime.Now;
            runLiquid.Still = timerPaused;
            runLiquid.Flow(Math.Max(0, Math.Min(1, left.TotalSeconds / timerTotal.TotalSeconds)), 300);
        }
        F<Grid>("Idle").Visibility = timerActive ? Visibility.Collapsed : Visibility.Visible;
        F<Grid>("Running").Visibility = timerActive ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("RunLabel").Text = timerPaused ? "In pausa" : "Timer";
        F<TextBlock>("RunText").Text = Fmt(timerActive ? Remaining : TimeSpan.Zero);
        F<Button>("TPause").Content = timerPaused ? "\uF5B0" : "\uF8AE";
        RefreshCompact();
    }

    // ---------- Icona nell'area di notifica ----------

    void BuildTray()
    {
        menu = new WF.ContextMenuStrip { Renderer = new WF.ToolStripProfessionalRenderer(new DarkMenu()), ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Segoe UI", 9.5f) };
        menu.Items.Add("Impostazioni", null, delegate { SelectPage("Settings"); holdUntil = DateTime.Now.AddSeconds(4); SetOpen(true); });
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Esci", null, delegate { Close(); });
        tray = new WF.NotifyIcon { Icon = new System.Drawing.Icon(typeof(NotchWindow).Assembly.GetManifestResourceStream("Droplet.ico"), WF.SystemInformation.SmallIconSize), Text = "Droplet", Visible = true, ContextMenuStrip = menu };
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool AutoStart
    {
        get { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Droplet") != null; }
        set
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                if (value) k.SetValue("Droplet", "\"" + typeof(NotchWindow).Assembly.Location + "\"");
                else k.DeleteValue("Droplet", false);
        }
    }

    // ---------- Prova automatica: Droplet.exe --test <cartella> ----------

    readonly StringBuilder log = new StringBuilder();
    void Check(string what, bool ok) { log.AppendLine((ok ? "OK    " : "FALLITO ") + what); }

    void Shot(string name, int H = 280)
    {
        host.UpdateLayout();
        var dv = new DrawingVisual();
        using (var c = dv.RenderOpen())
        {
            c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x7F, 0xA8, 0xD8), Color.FromRgb(0xE8, 0xC4, 0xD0), 30), null, new Rect(0, 0, 720, H));
            c.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 720, H) }, null, new Rect(0, 0, 720, H));
        }
        var rt = new RenderTargetBitmap(1080, H * 3 / 2, 144, 144, PixelFormats.Pbgra32);
        rt.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using (var f = File.Create(System.IO.Path.Combine(testDir, name + ".png"))) enc.Save(f);
    }

    // Fotogrammi a 60 al secondo dell'animazione in corso
    void Film(string name)
    {
        for (int i = 0; i < 90; i++)
        {
            foreach (var s in new[] { w, h, top, bottom }) s.Step(1 / 60.0, 330, 34);
            bubbles[0].Step(1 / 60.0); bubbles[1].Step(1 / 60.0);
            Apply(); host.UpdateLayout();
            var dv = new DrawingVisual();
            using (var x = dv.RenderOpen())
            {
                x.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x7F, 0xA8, 0xD8), Color.FromRgb(0xE8, 0xC4, 0xD0), 30), null, new Rect(0, 0, 340, 56));
                x.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(210, 0, 340, 56) }, null, new Rect(0, 0, 340, 56));
            }
            var rt = new RenderTargetBitmap(1020, 168, 288, 288, PixelFormats.Pbgra32); rt.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rt));
            using (var f = File.Create(System.IO.Path.Combine(testDir, "bolla", name + i.ToString("00") + ".png"))) enc.Save(f);
        }
    }

    async Task RunTest()
    {
        try
        {
            var far = new Point(0, 270); var on = new Point(360, 5);
            cursor = delegate { return far; };
            Retarget(); await Task.Delay(900);
            if (part == "2") goto second;
            if (part == "3") goto third;
            if (part == "4") goto fourth;
            if (part == "5") { await TestCapture(); goto end; }
            if (part == "9") { await TestSearch(); goto end; }
            if (part == "8") { await TestFollow(); goto end; }
            if (part == "7") { await TestExtra(); goto end; }
            if (part == "6") { await TestWindows(); goto end; }
            Shot("1-riposo"); Check("a riposo nessuna goccia", F<Path>("CDrop").Opacity == 0); Check("a riposo alta 30", h.X == 30);
            Check("ciclo di rendering fermo a riposo", !animating);

            maximized = true; Retarget(); await Task.Delay(900);
            Check("ridotta su finestra massimizzata", h.X == 6);
            maximized = false; fullscreen = true; Retarget(); await Task.Delay(900);
            Check("nascosta a schermo intero", F<Grid>("Notch").Visibility == Visibility.Collapsed);
            fullscreen = false; Retarget();

            cursor = delegate { return on; }; Enter(); await Task.Delay(120);
            Check("non si apre subito", !open); Check("la goccia compare al passaggio", F<Path>("CDrop").Opacity > .3); Shot("1b-passaggio");
            await Task.Delay(1100); Check("icone delle sezioni distanziate", Canvas.GetTop(F<Button>("TabShelf")) - Canvas.GetTop(F<Button>("TabMusic")) == 38);
            Check("si apre dopo l'attesa", open && h.X == OpenH);
            Shot("2-musica-vuota");
            cursor = delegate { return far; }; await Task.Delay(1400);
            Check("si chiude quando il mouse esce", !open && h.X == 30); Check("la goccia sparisce di nuovo", F<Path>("CDrop").Opacity == 0);

            var dv = new DrawingVisual();
            using (var c = dv.RenderOpen())
            {
                c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xFF, 0x5E, 0x3A), Color.FromRgb(0x6A, 0x1B, 0x9A), 60), null, new Rect(0, 0, 240, 240));
                c.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0xD1, 0x80)), null, new Point(120, 130), 58, 58);
            }
            var art = new RenderTargetBitmap(240, 240, 96, 96, PixelFormats.Pbgra32); art.Render(dv);
            title = "Brano di esempio"; artist = "Artista di prova"; cover = art; playing = true;
            duration = TimeSpan.FromSeconds(214); position = TimeSpan.FromSeconds(83); positionAt = DateTimeOffset.Now;
            RefreshMusic(); await Task.Delay(900); Shot("3-musica-chiusa");
            cursor = delegate { return on; }; SetOpen(true); await Task.Delay(1300); Shot("4-musica-aperta");

            AddFiles(new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows), typeof(NotchWindow).Assembly.Location, System.IO.Path.Combine(testDir, "4-musica-aperta.png") });
            SelectPage("Shelf"); await Task.Delay(500); Shot("5-ripiano"); Check("tre file nel ripiano", files.Count == 3);

            var size = w.Target; var seen = new List<string>();
            for (int i = 0; i < Pages.Length; i++) { StepPage(1); seen.Add(page); }
            Check("la rotellina passa da tutte le sezioni e torna all'inizio", page == "Shelf" && new HashSet<string>(seen).Count == Pages.Length);
            Check("la notch non cambia misura", w.Target == size && h.Target == OpenH);
            if (part == "1") goto end;
        second:
            cursor = delegate { return on; }; SetOpen(true);
            SelectPage("Timer"); await Task.Delay(900); Shot("6-timer-scelta");
            ruler.Value = 500; Check("il righello resta nei limiti", ruler.Value == Ruler.Max); ruler.Value = 25;
            StartTimer(TimeSpan.FromMinutes(5)); timerEnd = DateTime.Now.AddSeconds(192); await Task.Delay(500); Shot("7-timer-in-corso");
            TogglePause(); var before = Remaining; await Task.Delay(1300); Check("la pausa ferma il tempo", Remaining == before);
            TogglePause(); AddMinute(); Check("+1 minuto", (Remaining - before).TotalSeconds >= 59);
            cursor = delegate { return far; }; await Task.Delay(1500); Shot("8-timer-chiuso");
            timerEnd = DateTime.Now; await Task.Delay(1300); Check("a fine timer si apre da sola", open && timerDone); Shot("9-timer-scaduto");

            StopTimer(); holdUntil = DateTime.MinValue; await Task.Delay(700);
            playing = false; title = null; cover = null; files.Clear(); RefreshMusic(); RefreshShelf();
            ShowHud(.62f); await Task.Delay(700); Shot("a-volume-chiuso"); Check("indicatore del volume visibile", HudOn);
            await Task.Delay(900); Check("indicatore del volume sparisce", !HudOn && F<Grid>("CHud").Visibility == Visibility.Collapsed);
            micInUse = micMuted = true; RefreshCompact(); await Task.Delay(700); Shot("b-sei-muto");
            // Audio reale: si legge e si riscrive lo stesso valore, per non cambiare nulla
            float vol = Audio.GetVolume(); bool? outMute = Audio.GetMute(Audio.Output), inMute = Audio.GetMute(Audio.Input);
            Audio.SetVolume(vol);
            if (inMute != null) Audio.SetMute(Audio.Input, inMute.Value);
            Check("volume letto e scritto", vol >= 0 && Math.Abs(Audio.GetVolume() - vol) < .011 && Audio.GetMute(Audio.Output) == outMute);
            Check("nome dell'uscita audio letto", !string.IsNullOrEmpty(Audio.OutputName()));
            log.AppendLine("microfoni raggiunti: " + Audio.RewriteMics());
            log.AppendLine("microfono presente: " + (inMute != null) + ", in uso: " + Audio.MicInUse());
            cursor = delegate { return on; }; SelectPage("Controls"); second.Stop(); SetOpen(true); second.Stop();
            SetAwake(true); DrawControls(.62f, false, "Cuffie di esempio", true); await Task.Delay(900); Shot("c-controlli");
            SetAwake(false); micMuted = micInUse = false;
            var brand = ShowBrand(700); await Task.Delay(500); Shot("0-avvio"); await brand;

            if (part == "2") goto end;
        third:
            {
                cursor = delegate { return on; }; SetOpen(true); SelectPage("Settings"); await Task.Delay(800); Shot("d-impostazioni");
                ShowSettings(1); await Task.Delay(500); Shot("e-impostazioni-2"); ShowSettings(2); await Task.Delay(500); Shot("f-impostazioni-3"); ShowSettings(3); await Task.Delay(500); Shot("g-impostazioni-4"); ShowSettings(4); await Task.Delay(500); Shot("g2-impostazioni-5");
                string was = OpenLabel(); var seenLabels = new HashSet<string>();
                for (int i = 0; i < 3; i++) { ((Button)F<Canvas>("Tiles").Children[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); seenLabels.Add(OpenLabel()); }
                Check("il riquadro Apertura passa dalle tre scelte", seenLabels.Count == 3 && OpenLabel() == was);
                prefs.Set("sezione.Shelf", false); prefs.Set("sezione.Timer", false); prefs.Set("sezione.Capture", false); prefs.Set("sezione.Clip", false); prefs.Set("sezione.Search", false); ApplySections(); StepPage(1);
                Check("le sezioni nascoste vengono saltate", page == "Music" && Pages.Length == 3);
                prefs.Set("sezione.Music", false); prefs.Set("sezione.Controls", false); ApplySections(); StepPage(1);
                Check("resta almeno Impostazioni", page == "Settings");
                foreach (var n in AllPages) prefs.Set("sezione." + n, true); ApplySections();
                cursor = delegate { return far; }; await Task.Delay(900);

                micMuted = true; RefreshCompact(); await Task.Delay(500);
                fullscreen = true; Retarget(); await Task.Delay(600); Check("avviso muto visibile a schermo intero", h.X == 30);
                prefs.Set("muto.schermointero", false); Retarget(); await Task.Delay(600); Check("e si puo' spegnere", h.X < .5);
                fullscreen = false; StartTimer(TimeSpan.FromMinutes(9)); await Task.Delay(700); Shot("h-muto-e-timer"); StopTimer();
                micMuted = false; RefreshCompact();
            }
            await StartMedia();
            Check("collegamento ai controlli multimediali di Windows", manager != null);
            log.AppendLine("sessione multimediale presente ora: " + (session != null));
            if (part != "4" && part != "") goto end;
        fourth:
            {
                cursor = delegate { return far; }; SetOpen(false);
                var pic = new DrawingVisual();
                using (var x = pic.RenderOpen()) x.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xFF, 0x5E, 0x3A), Color.FromRgb(0x6A, 0x1B, 0x9A), 60), null, new Rect(0, 0, 64, 64));
                var cov = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); cov.Render(pic);
                title = "Brano di esempio"; cover = cov; playing = true; RefreshMusic();
                StartTimer(TimeSpan.FromMinutes(12)); await Task.Delay(900);
                Check("due attivita': nessuna goccia", bubbles[0].Position == 0 && bubbles[1].Position == 0);
                Directory.CreateDirectory(System.IO.Path.Combine(testDir, "bolla"));
                second.Stop();
                micMuted = true; RefreshCompact(); Film("a");
                Check("terza attivita': si stacca la musica a destra", bubbles[0].Activity == "music" && bubbles[0].Position > 30 && bubbles[1].Position == 0);
                Shot("i-goccia");
                AddFiles(new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows) }); await Task.Delay(1500);
                Check("quarta attivita': seconda goccia a sinistra", bubbles[1].Activity == "files" && bubbles[1].Position > 30); Shot("l-due-gocce");
                Check("a fine animazione tutto fermo", !animating);
                files.Clear(); RefreshShelf(); await Task.Delay(1500);
                Check("la quarta si riattacca", bubbles[1].Position == 0);
                // mouse sulla goccia: apre la sua sezione
                SelectPage("Timer"); cursor = delegate { return new Point(HostW / 2 + 132 - 6 + 27, 17); };
                Check("la goccia riconosce il mouse", BubbleAt(cursor()) == bubbles[0]);
                OpenHere(); second.Stop(); await Task.Delay(900);
                Check("dalla goccia si apre la musica", open && page == "Music" && bubbles[0].Position == 0);
                cursor = delegate { return far; }; holdUntil = DateTime.MinValue; await Task.Delay(1900);
                Check("alla chiusura la goccia torna", !open && bubbles[0].Position > 30);
                second.Stop(); micMuted = false; RefreshCompact(); Film("b");
                Check("tolta la terza, si riattacca", bubbles[0].Position == 0);
                playing = false; StopTimer();
            }
        end: ;
        }
        catch (Exception ex) { log.AppendLine("ERRORE " + ex); }
        File.WriteAllText(System.IO.Path.Combine(testDir, "esito" + part + ".txt"), log.ToString());
        Close();
    }
}

class DarkMenu : WF.ProfessionalColorTable
{
    static readonly System.Drawing.Color Bg = System.Drawing.Color.FromArgb(0x1C, 0x1C, 0x1E), Hi = System.Drawing.Color.FromArgb(0x3A, 0x3A, 0x3C), Accent = System.Drawing.Color.FromArgb(0x1B, 0x8A, 0x70);
    public override System.Drawing.Color ToolStripDropDownBackground { get { return Bg; } }
    public override System.Drawing.Color ImageMarginGradientBegin { get { return Bg; } }
    public override System.Drawing.Color ImageMarginGradientMiddle { get { return Bg; } }
    public override System.Drawing.Color ImageMarginGradientEnd { get { return Bg; } }
    public override System.Drawing.Color MenuBorder { get { return Hi; } }
    public override System.Drawing.Color MenuItemBorder { get { return Hi; } }
    public override System.Drawing.Color MenuItemSelected { get { return Hi; } }
    public override System.Drawing.Color SeparatorDark { get { return Hi; } }
    public override System.Drawing.Color SeparatorLight { get { return Bg; } }
    public override System.Drawing.Color CheckBackground { get { return Accent; } }
    public override System.Drawing.Color CheckSelectedBackground { get { return Accent; } }
}

// Una goccia che si stacca dal fianco della notch. Notch e goccia sono un'unica superficie liquida (due distanze fuse tra loro):
// il fianco si gonfia, il collo si assottiglia e cede, poi goccia e fianco oscillano e si calmano. A riposo non si anima e non consuma nulla.
class Bubble
{
    const double R = 12, Exit = 13, Rest = 15, Travel = 2 * R + 16, Blend = 15;
    readonly int side;
    readonly Spring move = new Spring(0), blend = new Spring(0), squash = new Spring(0), dent = new Spring(0);
    bool joined = true;
    public readonly Grid Face = new Grid { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    public readonly Border Cover = new Border { CornerRadius = new CornerRadius(9) };
    public readonly Path Icon = new Path { Width = 16, Height = 16, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(.8, .8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TranslateTransform place = new TranslateTransform();
    readonly ScaleTransform size = new ScaleTransform(1, 1, 9, 9);
    public string Activity;
    Point center;

    public Bubble(int side)
    {
        this.side = side;
        Face.Children.Add(Cover); Face.Children.Add(Icon);
        var t = new TransformGroup(); t.Children.Add(size); t.Children.Add(place);
        Face.RenderTransform = t;
    }

    public void Aim(bool allowed) { move.Target = allowed && Activity != null ? Travel : 0; }
    public bool Contains(Point p) { return move.X > R && (p - center).Length < R + 4; }
    public double Position { get { return move.X; } }

    static double Ease(double s) { s = Math.Max(0, Math.Min(1, s)); return s * s * (3 - 2 * s); }
    double Radius { get { return R * (.5 + .5 * Ease(move.X / 40)); } }
    // Esce ed entra dal tratto dritto del fianco, sopra l'angolo curvo; da libera si centra sull'altezza della notch
    double Y { get { return Exit + (Rest - Exit) * Ease((move.X - 22) / 20); } }

    public bool Step(double dt)
    {
        bool go = move.Target > 0;
        double gap = move.X - R - Radius - squash.X;
        if (joined && go && gap > blend.X / 2 && gap > 4)
        {
            // Il collo cede: la goccia scatta via e il fianco rientra di colpo
            joined = false; move.V += 45; dent.V = -95;
        }
        else if (!joined && !go && gap < 2.5)
        {
            // Si toccano: la tensione le unisce e l'urto fa gonfiare il fianco
            joined = true; blend.V = 420; dent.V = 70;
        }
        blend.Target = joined ? Blend * Ease(move.X / 14) : 0;
        squash.Target = joined && go ? 1.9 * Ease((gap + 8) / 12) : 0;
        // Finche' e' attaccata il liquido la trattiene, poi e' libera
        bool a = !go ? move.Step(dt, 75, 14.5) : joined ? move.Step(dt, 62, 12.5) : move.Step(dt, 150, 15);
        bool b = blend.Step(dt, joined ? 520 : 900, joined ? 40 : 60), c = squash.Step(dt, 620, 11), d = dent.Step(dt, 560, 15);
        if (!go && move.X < 0) { move.X = 0; move.V = 0; }
        if (!go && move.X == 0) joined = true;
        return a | b | c | d;
    }

    // wall: il fianco della notch da cui si stacca; H, corner e flare descrivono la sua sagoma
    public Geometry Join(Geometry notch, double wall, double H, double corner, double flare)
    {
        double x = move.X, r = Radius, cu = x - R, rx = r + squash.X, ry = r - squash.X * .75;
        center = new Point(wall + side * cu, Y);
        Face.Visibility = x > R ? Visibility.Visible : Visibility.Collapsed;
        if (x <= .3 && dent.X == 0) return notch;
        double show = Ease((x - R - 3) / 14);
        Face.Opacity = show;
        size.ScaleX = r / R * (.55 + .45 * show) * (1 + (rx / r - 1) * .5); size.ScaleY = r / R * (.55 + .45 * show) * (1 + (ry / r - 1) * .5);
        place.X = center.X - 9; place.Y = center.Y - 9;

        Geometry all;
        if (!joined && blend.X == 0 && dent.X == 0)
            all = Geometry.Combine(notch, new EllipseGeometry(center, rx, ry), GeometryCombineMode.Union, null);
        else
        {
            wallAt = wall;
            var liquid = Surface(cu, center.Y, rx, ry, H, corner, flare);
            // Se il fianco rientra, il pezzo di notch originale lascia il posto a quello liquido
            if (dent.X < 0 && H < 40)
                notch = Geometry.Combine(notch, new RectangleGeometry(new Rect(new Point(wall - side * 14, -1), new Point(wall + side * 12, H + 2))), GeometryCombineMode.Exclude, null);
            all = Geometry.Combine(notch, liquid, GeometryCombineMode.Union, null);
        }
        all.Freeze();
        return all;
    }

    const int Left = -36, Top = -4, Cols = 104, Rows = 52;
    readonly double[,] field = new double[Cols + 1, Rows + 1];

    // Contorno della superficie fusa, in coordinate (distanza dal fianco, altezza)
    Geometry Surface(double cu, double cy, double rx, double ry, double H, double corner, double flare)
    {
        // Profilo del fianco: raccordo in alto, tratto dritto, angolo in basso
        double p = corner * 1.35, q = corner * .331;
        var side0 = new List<Point>();
        for (int i = 0; i <= 6; i++) { double s = i / 6.0; side0.Add(new Point(flare * (1 - s) * (1 - s), flare * s * s)); }
        for (int i = 0; i <= 12; i++)
        {
            double s = i / 12.0, n = 1 - s;
            side0.Add(new Point(-(3 * n * s * s * q + s * s * s * p), H - (n * n * n * p + 3 * n * n * s * q)));
        }
        side0.Add(new Point(Left - 30, H));

        for (int j = 0; j <= Rows; j++)
        {
            double y = Top + j, push = dent.X * Math.Exp(-Math.Pow((y - Exit) / 8, 2));
            double edge = Edge(side0, y), k = blend.X * (.12 + .88 * Ease((y - 1) / 9)) * (1 - .7 * Ease((y - 17) / 11)); // in alto si fonde poco: niente ganci col bordo dello schermo; in basso idem, l'angolo resta fermo
            for (int i = 0; i <= Cols; i++)
            {
                if (i == 0 || j == 0 || i == Cols || j == Rows) { field[i, j] = 1; continue; }
                double u = Left + i, v = u - push, best = double.MaxValue;
                for (int m = 1; m < side0.Count; m++) best = Math.Min(best, Distance(v, y, side0[m - 1], side0[m]));
                double a = Math.Sqrt(best); if (y < H && v < edge) a = -a;
                // Distanza (approssimata) dalla goccia
                double ex = (u - cu) / rx, ey = (y - cy) / ry, len = Math.Sqrt(ex * ex + ey * ey);
                double b = len < 1e-3 ? -ry : len * (len - 1) / Math.Sqrt(ex * ex / rx / rx + ey * ey / ry / ry);
                double near = k > .01 ? Math.Max(0, k - Math.Abs(a - b)) / k : 0;
                field[i, j] = Math.Min(a, b) - near * near * k / 4;
            }
        }
        return Outline();
    }

    static double Edge(List<Point> s, double y)
    {
        if (y <= s[0].Y) return s[0].X;
        for (int m = 1; m < s.Count; m++) if (y <= s[m].Y && s[m].Y > s[m - 1].Y) return s[m - 1].X + (s[m].X - s[m - 1].X) * (y - s[m - 1].Y) / (s[m].Y - s[m - 1].Y);
        return s[s.Count - 1].X;
    }

    static double Distance(double x, double y, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, l = dx * dx + dy * dy;
        double s = l < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((x - a.X) * dx + (y - a.Y) * dy) / l));
        double ex = x - a.X - s * dx, ey = y - a.Y - s * dy;
        return ex * ex + ey * ey;
    }

    // Marching squares: segue la linea dove il campo vale zero
    Geometry Outline()
    {
        var next = new Dictionary<int, int>(); var at = new Dictionary<int, Point>();
        int[] cx = { 0, 1, 1, 0 }, cy = { 0, 0, 1, 1 };
        for (int j = 0; j < Rows; j++) for (int i = 0; i < Cols; i++)
        {
            int start = -1, first = -1;
            for (int e = 0; e < 8; e++)
            {
                int m = e % 4, n = (m + 1) % 4;
                double a = field[i + cx[m], j + cy[m]], b = field[i + cx[n], j + cy[n]];
                if ((a < 0) == (b < 0)) continue;
                int id = m == 0 ? Id(i, j, 0) : m == 1 ? Id(i + 1, j, 1) : m == 2 ? Id(i, j + 1, 0) : Id(i, j, 1);
                if (a < 0) { if (e < 4 || start < 0 && first < 0) start = id; }
                else if (start >= 0)
                {
                    next[start] = id; start = -1; first = id;
                }
                double s = a / (a - b);
                at[id] = new Point(Left + i + cx[m] + s * (cx[n] - cx[m]), Top + j + cy[m] + s * (cy[n] - cy[m]));
                if (e >= 4 && start < 0) break;
            }
        }
        var g = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var c = g.Open())
            while (next.Count > 0)
            {
                int k = 0; foreach (var key in next.Keys) { k = key; break; }
                var line = new List<Point>(); int to;
                while (next.TryGetValue(k, out to)) { next.Remove(k); line.Add(Place(at[k])); k = to; }
                c.BeginFigure(line[0], true, true); c.PolyLineTo(line, true, true);
            }
        return g;
    }

    static int Id(int i, int j, int kind) { return (j * (Cols + 1) + i) * 2 + kind; }
    double wallAt;
    Point Place(Point p) { return new Point(wallAt + side * p.X, p.Y); }
}

// Superficie che si riempie di liquido. L'onda si muove solo se e' visibile e riempita a meta': altrimenti non consuma nulla.
class Liquid : FrameworkElement
{
    static readonly DependencyProperty LevelProperty = DependencyProperty.Register("Level", typeof(double), typeof(Liquid), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty PhaseProperty = DependencyProperty.Register("Phase", typeof(double), typeof(Liquid), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly Brush Card = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E));
    readonly Brush front, back;
    readonly double radius;
    double target;
    bool waving, still, rising;
    public bool Still { set { still = value; UpdateWave(); } }

    public Liquid(Color c, double radius, double light)
    {
        this.radius = radius;
        front = Deep(c, light);
        back = Deep(c, light * .6);
        IsVisibleChanged += delegate { UpdateWave(); };
    }

    // Scurisce tenendo il colore saturo: con la trasparenza sul grigio diventerebbe fangoso
    static Brush Deep(Color c, double light)
    {
        Func<byte, byte> f = delegate(byte v) { return (byte)(255 * light * Math.Pow(v / 255.0, 1.6)); };
        return new SolidColorBrush(Color.FromRgb(f(c.R), f(c.G), f(c.B)));
    }

    public void Flow(double level, int ms)
    {
        if (Math.Abs(level - target) < 1e-6) return;
        target = level; rising = true;
        var a = new DoubleAnimation(level, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        a.Completed += delegate { if (target == level) { rising = false; UpdateWave(); } };
        BeginAnimation(LevelProperty, a);
        UpdateWave();
    }

    void UpdateWave()
    {
        bool on = IsVisible && !still && (rising || (target > 0 && target < 1));
        if (on == waving) return;
        waving = on;
        double now = (double)GetValue(PhaseProperty);
        if (!on) { BeginAnimation(PhaseProperty, null); SetValue(PhaseProperty, now); return; }
        var a = new DoubleAnimation(now, now + 2 * Math.PI, TimeSpan.FromSeconds(3.2)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(a, 30);
        BeginAnimation(PhaseProperty, a);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double W = ActualWidth, H = ActualHeight, level = (double)GetValue(LevelProperty), phase = (double)GetValue(PhaseProperty);
        var shape = new RectangleGeometry(new Rect(0, 0, W, H), radius, radius);
        dc.DrawGeometry(Card, null, shape);
        if (level <= 0) return;
        dc.PushClip(shape);
        double amp = Math.Min(4, Math.Min(level, 1 - level) * H * .5);
        Wave(dc, back, W, H, level, amp, phase + 2);
        Wave(dc, front, W, H, level, amp, -phase);
        dc.Pop();
    }

    static void Wave(DrawingContext dc, Brush b, double W, double H, double level, double amp, double phase)
    {
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(0, H), true, true);
            for (double i = 0; i <= W; i += 6) x.LineTo(new Point(i, H * (1 - level) + amp * Math.Sin(i / W * 4 * Math.PI + phase)), true, true);
            x.LineTo(new Point(W, H * (1 - level)), true, true);
            x.LineTo(new Point(W, H), true, true);
        }
        dc.DrawGeometry(b, null, g);
    }
}

// Righello dei minuti: si trascina o si scorre con la rotellina
class Ruler : FrameworkElement
{
    public const int Max = 180;
    const double Pitch = 9;
    static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Ruler), new FrameworkPropertyMetadata(25.0, FrameworkPropertyMetadataOptions.AffectsRender,
        delegate(DependencyObject d, DependencyPropertyChangedEventArgs e) { var r = (Ruler)d; if (r.Changed != null) r.Changed(); }, delegate(DependencyObject d, object v) { return Math.Max(1.0, Math.Min(Max, (double)v)); }));
    public Action Changed;
    double grabX, grabValue, goal = 25;

    public double Value
    {
        get { return (double)GetValue(ValueProperty); }
        set { BeginAnimation(ValueProperty, null); SetValue(ValueProperty, value); goal = Value; }
    }

    void Glide(double to)
    {
        goal = Math.Max(1, Math.Min(Max, Math.Round(to)));
        BeginAnimation(ValueProperty, new DoubleAnimation(goal, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e) { e.Handled = true; Glide(goal + (e.Delta > 0 ? 1 : -1)); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { grabX = e.GetPosition(this).X; grabValue = Value; CaptureMouse(); }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Value = grabValue - (e.GetPosition(this).X - grabX) / Pitch; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        double x = e.GetPosition(this).X;
        Glide(Math.Abs(x - grabX) < 3 ? Value + (x - ActualWidth / 2) / Pitch : Value); // un clic porta li' il righello
    }

    protected override void OnRender(DrawingContext dc)
    {
        double W = ActualWidth, mid = W / 2, v = Value;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, W, ActualHeight));
        var face = new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        for (int i = Math.Max(0, (int)(v - mid / Pitch)); i <= Math.Min(Max, (int)(v + mid / Pitch) + 1); i++)
        {
            double x = mid + (i - v) * Pitch, near = Math.Max(0, 1 - Math.Abs(x - mid) / mid);
            bool major = i % 5 == 0;
            dc.PushOpacity(Math.Min(1, near * 1.6) * (major ? .9 : .4));
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(x - 1, 6, 2, major ? 18 : 11), 1, 1);
            if (major && i > 0)
            {
                var t = new FormattedText(i.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 11, Brushes.White);
                dc.DrawText(t, new Point(x - t.Width / 2, 31));
            }
            dc.Pop();
        }
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x40)), null, new Rect(mid - 1.75, 0, 3.5, 28), 1.75, 1.75);
    }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, int mods, int key);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint s);
    [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbitmap); }

    public static ImageSource Thumbnail(string path, int size, bool iconOnly = false)
    {
        IntPtr hb = IntPtr.Zero;
        try
        {
            IShellItemImageFactory f;
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
            if (f.GetImage(new SIZE { W = size, H = size }, iconOnly ? 4 : 0, out hb) != 0) return null;
            var b = Imaging.CreateBitmapSourceFromHBitmap(hb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze();
            return b;
        }
        catch { return null; }
        finally { if (hb != IntPtr.Zero) DeleteObject(hb); }
    }
}

// Volume e muto dei dispositivi predefiniti di Windows (Core Audio)
static class Audio
{
    public const int Output = 0, Input = 1;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumerator
    {
        void EnumAudioEndpoints(int flow, int state, out ICollection list);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate([MarshalAs(UnmanagedType.LPStruct)] Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        void OpenPropertyStore(int access, out IStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICollection { void GetCount(out int n); void Item(int i, out IDevice d); }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore { void GetCount(); void GetAt(); void GetValue(ref Key key, out Variant v); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        void Register(); void Unregister(); void ChannelCount(); void SetLevelDb();
        void SetLevel(float v, [MarshalAs(UnmanagedType.LPStruct)] Guid ctx);
        void GetLevelDb();
        void GetLevel(out float v);
        void SetChannelDb(); void SetChannel(); void GetChannelDb(); void GetChannel();
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, [MarshalAs(UnmanagedType.LPStruct)] Guid ctx);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid Id; public int Pid; }
    [StructLayout(LayoutKind.Sequential)] struct Variant { public short Type, A, B, C; public IntPtr P, Q; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);

    static IDevice Device(int flow)
    {
        IDevice d;
        return ((IEnumerator)new Enumerator()).GetDefaultAudioEndpoint(flow, flow == Input ? 2 : 0, out d) == 0 ? d : null;
    }
    // Si riapre ogni volta: cosi' segue subito le cuffie che colleghi o scolleghi
    static T With<T>(int flow, T fallback, Func<IVolume, T> f)
    {
        try
        {
            var d = Device(flow);
            if (d == null) return fallback;
            object o;
            d.Activate(typeof(IVolume).GUID, 23, IntPtr.Zero, out o);
            return f((IVolume)o);
        }
        catch { return fallback; }
    }
    // Apre un'altra funzione dello stesso dispositivo (la registrazione)
    public static object Open(int flow, Guid iid)
    {
        var d = Device(flow);
        if (d == null) return null;
        object o;
        d.Activate(iid, 23, IntPtr.Zero, out o);
        return o;
    }
    public static float GetVolume() { return With(Output, -1f, delegate(IVolume v) { float x; v.GetLevel(out x); return x; }); }
    public static void SetVolume(float x)
    {
        With(Output, 0, delegate(IVolume v)
        {
            float before; v.GetLevel(out before);
            v.SetLevel(x, Guid.Empty);
            bool m; v.GetMute(out m);
            if (m && x > before) v.SetMute(false, Guid.Empty);
            return 0;
        });
    }
    public static bool? GetMute(int flow) { return With<bool?>(flow, null, delegate(IVolume v) { bool m; v.GetMute(out m); return m; }); }
    public static void SetMute(int flow, bool m) { With(flow, 0, delegate(IVolume v) { v.SetMute(m, Guid.Empty); return 0; }); }

    // Tutti i microfoni attivi: un programma potrebbe usarne uno diverso da quello predefinito.
    // Alla riattivazione tornano attivi solo quelli spenti da qui, non quelli che erano gia' muti.
    static readonly HashSet<string> mutedHere = new HashSet<string>();
    public static void MuteMics(bool mute)
    {
        bool known = mutedHere.Count > 0;
        EachMic(delegate(string id, IVolume v)
        {
            bool m; v.GetMute(out m);
            if (mute && !m) { v.SetMute(true, Guid.Empty); mutedHere.Add(id); }
            if (!mute && m && mutedHere.Contains(id)) v.SetMute(false, Guid.Empty);
        });
        if (mute) return;
        mutedHere.Clear();
        if (!known || GetMute(Input) == true) SetMute(Input, false);
    }
    static int EachMic(Action<string, IVolume> f)
    {
        int n = 0, ok = 0;
        try
        {
            ICollection list;
            ((IEnumerator)new Enumerator()).EnumAudioEndpoints(Input, 1, out list);
            list.GetCount(out n);
            for (int i = 0; i < n; i++)
                try
                {
                    IDevice d; string id; object o;
                    list.Item(i, out d); d.GetId(out id);
                    d.Activate(typeof(IVolume).GUID, 23, IntPtr.Zero, out o);
                    f(id, (IVolume)o); ok++;
                }
                catch { }
        }
        catch { }
        return ok;
    }
    // Per le prove: riscrive a ogni microfono lo stato che ha gia'
    public static int RewriteMics() { return EachMic(delegate(string id, IVolume v) { bool m; v.GetMute(out m); v.SetMute(m, Guid.Empty); }); }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyClient { }
    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy
    {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10();
        [PreserveSig] int SetDefault([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }
    static string DefaultId(int role)
    {
        IDevice d; string id;
        if (((IEnumerator)new Enumerator()).GetDefaultAudioEndpoint(Output, role, out d) != 0) return null;
        d.GetId(out id);
        return id;
    }
    public static string DefaultId() { try { return DefaultId(0); } catch { return null; } }
    public static List<string> Outputs()
    {
        var l = new List<string>();
        try
        {
            ICollection list; int n;
            ((IEnumerator)new Enumerator()).EnumAudioEndpoints(Output, 1, out list);
            list.GetCount(out n);
            for (int i = 0; i < n; i++) { IDevice d; string id; list.Item(i, out d); d.GetId(out id); l.Add(id); }
        }
        catch { }
        return l;
    }
    // Rende predefinita un'uscita, come dal pannello di Windows. Le chiamate la seguono solo se prima usavano la stessa.
    public static bool SetOutput(string id)
    {
        try
        {
            bool calls = DefaultId(2) == DefaultId(0);
            var p = (IPolicy)new PolicyClient();
            return p.SetDefault(id, 0) == 0 & p.SetDefault(id, 1) == 0 & (!calls || p.SetDefault(id, 2) == 0);
        }
        catch { return false; }
    }
    public static bool NextOutput()
    {
        var all = Outputs();
        return all.Count > 1 && SetOutput(all[(all.IndexOf(DefaultId()) + 1) % all.Count]);
    }

    public static string WindowId(IntPtr h, Front.StoreOf open)
    {
        object o;
        if (open(h, typeof(IStore).GUID, out o) != 0) return null;
        var k = new Key { Id = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Pid = 5 }; Variant v;
        ((IStore)o).GetValue(ref k, out v);
        var id = v.Type == 31 ? Marshal.PtrToStringUni(v.P) : null;
        PropVariantClear(ref v);
        return id;
    }

    public static string OutputName()
    {
        try
        {
            IStore s;
            Device(Output).OpenPropertyStore(0, out s);
            var k = new Key { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            Variant v;
            s.GetValue(ref k, out v);
            var name = v.Type == 31 ? Marshal.PtrToStringUni(v.P) : null;
            PropVariantClear(ref v);
            return name;
        }
        catch { return null; }
    }

    // Windows annota qui quali programmi stanno usando il microfono: fine = 0 vuol dire "ancora in corso"
    public static bool MicInUse()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone"))
                return k != null && InUse(k);
        }
        catch { return false; }
    }
    // Se un programma va in crash la voce resta aperta per sempre: vale solo se e' di questa accensione e il programma gira ancora
    static bool Fresh(long start, string name)
    {
        if (DateTime.FromFileTimeUtc(start) < DateTime.UtcNow.AddMilliseconds(-(double)Native.GetTickCount64())) return false;
        if (!name.Contains("#")) return true;
        var ps = System.Diagnostics.Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(name.Substring(name.LastIndexOf('#') + 1)));
        foreach (var p in ps) p.Dispose();
        return ps.Length > 0;
    }
    static bool InUse(Microsoft.Win32.RegistryKey k)
    {
        foreach (var n in k.GetSubKeyNames())
            using (var s = k.OpenSubKey(n))
            {
                var start = s.GetValue("LastUsedTimeStart"); var stop = s.GetValue("LastUsedTimeStop");
                if (start is long && stop is long && (long)start != 0 && (long)stop == 0 && Fresh((long)start, n)) return true;
                if (n == "NonPackaged" && InUse(s)) return true;
            }
        return false;
    }
}

// Preferenze in un file di testo accanto al programma
class Prefs
{
    readonly Dictionary<string, string> v = new Dictionary<string, string>();
    readonly string file;
    public Prefs(string file)
    {
        this.file = file;
        if (file != null && File.Exists(file))
            try { foreach (var l in File.ReadAllLines(file)) { int i = l.IndexOf('='); if (i > 0) v[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
    }
    public string this[string k]
    {
        get { string s; return v.TryGetValue(k, out s) ? s : null; }
        set
        {
            if (value == null) v.Remove(k); else v[k] = value;
            if (file == null) return;
            var lines = new List<string>();
            foreach (var p in v) lines.Add(p.Key + "=" + p.Value);
            try { File.WriteAllLines(file, lines); } catch { }
        }
    }
    public bool On(string k) { return this[k] != "no"; } // tutto acceso se non lo spegni
    public void Set(string k, bool on) { this[k] = on ? null : "no"; }
}
