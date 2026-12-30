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

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool test = args.Length >= 2 && args[0] == "--test"; // --test <cartella> [1|2]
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

class NotchWindow : Window
{
    const double OpenW = 500, OpenH = 144, HostW = 720;
    static readonly Color Amber = Color.FromRgb(0xFF, 0xB3, 0x40);
    static readonly Color Lagoon = Color.FromRgb(0x4D, 0xE8, 0xC2);
    static readonly Color LagoonDeep = Color.FromRgb(0x0D, 0x2F, 0x28);
    static readonly Color Coral = Color.FromRgb(0xFF, 0x6B, 0x5E);
    static readonly Color CoralDeep = Color.FromRgb(0x42, 0x17, 0x13);
    static readonly Color Gray = Color.FromRgb(0x2C, 0x2C, 0x2E);
    static readonly string[] Pages = { "Music", "Shelf", "Timer", "Controls" };

    readonly Grid host;
    readonly string testDir, part;
    readonly Spring w = new Spring(180), h = new Spring(0), top = new Spring(6), bottom = new Spring(12);
    bool animating, open, hover, fullscreen, maximized;
    bool shrinkOnMaximized = true;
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
        this.part = part;
        this.testDir = testDir;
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
        F<Grid>("RulerHost").Children.Add(ruler);
        F<Grid>("RunLiquid").Children.Add(runLiquid);
        F<Grid>("MicLiquid").Children.Add(micLiquid);
        F<Grid>("AwakeLiquid").Children.Add(awakeLiquid);
        Wire();
        Place();
        SourceInitialized += delegate
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            // Non ruba il focus e non compare in Alt+Tab
            Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x08000000 | 0x00000080);
            if (this.testDir != null) return;
            // Ctrl+Alt+M: microfono muto o attivo da qualsiasi programma
            hotkey = Native.RegisterHotKey(hwnd, 1, 0x4003, 0x4D);
            HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled)
            {
                if (msg == 0x0312) { ToggleMic(); handled = true; }
                return IntPtr.Zero;
            });
        };
        Loaded += async delegate { await Start(); };
        Closed += delegate
        {
            if (mutedByUs) Audio.SetMute(Audio.Input, false); // non lascia il microfono muto senza piu' un pulsante per riattivarlo
            if (tray != null) tray.Dispose();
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
        LayoutTabs(0);
        SetDropHighlight(false); RefreshMusic(); RefreshShelf(); RefreshTimer(); SelectPage("Music");
        if (testDir != null) { await RunTest(); return; }
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke(new Action(Place)); };
        BuildTray();
        watch.Tick += delegate { WatchForeground(); if (++ticks % 4 == 0) WatchMic(); };
        watch.Start();
        WatchForeground();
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

    bool HasActivity { get { return playing || timerActive || files.Count > 0 || HudOn || MuteAlert; } }

    void Retarget()
    {
        double tw, th, tt = 6, tb = 12;
        if (fullscreen && !open) { tw = 150; th = 0; }
        else if (open) { tw = OpenW; th = OpenH; tt = 14; tb = 36; }
        else if (HasActivity) { tw = 264; th = 30; }
        else if (maximized && shrinkOnMaximized && !hover) { tw = 150; th = 6; tt = 2; tb = 4; }
        else { tw = 180; th = 30; }
        if (hover && !open) { tw += 14; th += 4; }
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
        Apply();
        if (!(a || b || d || f))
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
            x.LineTo(new Point(R - t - p, H), true, true);
            x.BezierTo(new Point(R - t - q, H), new Point(R - t, H - q), new Point(R - t, H - p), true, true);
            x.LineTo(new Point(R - t, t), true, true);
            x.QuadraticBezierTo(new Point(R - t, 0), new Point(R, 0), true, true);
        }
        g.Freeze();
        notch.Clip = g;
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
        }
        else SetDropHighlight(false);
        Fade(F<Grid>("Compact"), open ? 0 : 1, open ? 90 : 200, open ? 0 : 130);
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
        return p.Y <= Math.Max(h.X, h.Target) + m && Math.Abs(p.X - HostW / 2) <= Math.Max(w.X, w.Target) / 2 + m;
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
        if (CursorInside() || Mouse.Captured != null)
        {
            lastInside = now;
            // Un attimo di attesa evita aperture accidentali mentre si va verso le schede del browser
            if (hover && !open && (now - enteredAt).TotalMilliseconds > 260) SetOpen(true);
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
        notch.MouseLeftButtonDown += delegate { if (!open) { Enter(); SetOpen(true); } };
        notch.MouseRightButtonUp += delegate { if (menu != null) menu.Show(WF.Cursor.Position); };
        poll.Tick += delegate { Poll(); };
        second.Tick += delegate { TickTimer(); if (open) { UpdateProgress(); if (page == "Controls") RefreshControls(); } };

        foreach (var n in Pages)
        {
            var name = n;
            F<Button>("Tab" + n).Click += delegate { SelectPage(name); };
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
        F<Button>("ClearShelf").Click += delegate { files.Clear(); RefreshShelf(); };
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
        BeginAnimation(CarouselProperty, new DoubleAnimation(carousel, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        foreach (var name in Pages)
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

    // Una cosa per volta. Priorita': volume che stai cambiando > microfono muto in chiamata > timer > musica > ripiano
    void RefreshCompact()
    {
        var art = F<Border>("CArt"); var icon = F<Path>("CIcon");
        var bars = F<StackPanel>("CBars"); var text = F<TextBlock>("CText");
        string shape = null, label = null;
        Color tint = Lagoon, textTint = Colors.White;
        bool showBars = false;
        if (HudOn) shape = hudVolume > 0 ? "SpeakerIcon" : "SpeakerOffIcon";
        else if (MuteAlert) { shape = "MicOffIcon"; label = "Sei muto"; tint = textTint = Coral; }
        else if (timerActive) { shape = playing ? null : "TimerIcon"; label = Fmt(Remaining); tint = textTint = Amber; }
        else if (playing) showBars = true;
        else if (files.Count > 0) { shape = "FolderIcon"; label = files.Count + " file"; }

        art.Visibility = playing && shape == null ? Visibility.Visible : Visibility.Collapsed;
        icon.Visibility = shape != null ? Visibility.Visible : Visibility.Collapsed;
        if (shape != null) { icon.Data = (Geometry)host.FindResource(shape); icon.Fill = new SolidColorBrush(tint); }
        bars.Visibility = showBars ? Visibility.Visible : Visibility.Collapsed;
        text.Visibility = label != null ? Visibility.Visible : Visibility.Collapsed;
        if (label != null) { text.Text = label; text.Foreground = new SolidColorBrush(textTint); }
        F<Grid>("CHud").Visibility = HudOn ? Visibility.Visible : Visibility.Collapsed;
        F<Border>("CHudFill").Width = 150 * Math.Max(0, Math.Min(1, hudVolume));
        F<Path>("CDrop").Visibility = HasActivity ? Visibility.Collapsed : Visibility.Visible;
        AnimateBars(showBars);
        Retarget();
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
        foreach (var p in paths) if (!files.Contains(p)) files.Add(p);
        RefreshShelf();
    }

    void RefreshShelf()
    {
        var items = F<StackPanel>("Items");
        items.Children.Clear();
        foreach (var p in files) items.Children.Add(Tile(p));
        F<StackPanel>("ShelfEmpty").Visibility = files.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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
            if (e.ChangedButton == MouseButton.Middle) { files.Remove(path); RefreshShelf(); return; }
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
    static string ShelfFile { get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ripiano.txt"); } }
    void LoadShelf()
    {
        if (testDir != null) return;
        try { foreach (var p in File.ReadAllLines(ShelfFile)) if (File.Exists(p) || Directory.Exists(p)) files.Add(p); } catch { }
        shelfLoaded = true;
    }
    void SaveShelf() { if (shelfLoaded) try { File.WriteAllLines(ShelfFile, files); } catch { } }
    bool shelfLoaded;

    // ---------- Volume, microfono, schermo ----------

    bool hotkey, micMuted, micInUse, mutedByUs, awake;
    int ticks;
    float hudVolume;
    DateTime hudUntil;
    readonly DispatcherTimer hudTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    bool HudOn { get { return DateTime.Now < hudUntil; } }
    bool MuteAlert { get { return micInUse && micMuted; } }

    void WireControls()
    {
        F<Grid>("Notch").MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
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
        Audio.SetMute(Audio.Input, !m.Value);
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

    void WatchMic()
    {
        bool used = Audio.MicInUse(), muted = Audio.GetMute(Audio.Input) == true;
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
        F<TextBlock>("OutName").Text = v < 0 ? "Nessuna uscita audio" : device;
        F<TextBlock>("VolText").Text = v < 0 ? "" : off ? "Muto" : Math.Round(v * 100) + "%";
        // Mai piu' corto della sua altezza: le estremita' restano sempre tonde
        F<Border>("VolFill").Width = v <= 0 ? 0 : Math.Max(12, 386 * v);
        F<Border>("VolFill").Opacity = off ? .35 : 1;
        F<Path>("VolIcon").Data = (Geometry)host.FindResource(off ? "SpeakerOffIcon" : "SpeakerIcon");

        F<Button>("MicButton").IsEnabled = hasMic;
        F<Path>("MicGlyph").Data = (Geometry)host.FindResource(micMuted ? "MicOffIcon" : "MicIcon");
        F<Path>("MicGlyph").Fill = micMuted ? new SolidColorBrush(Coral) : Brushes.White;
        F<TextBlock>("MicState").Text = !hasMic ? "Non trovato" : (micMuted ? "Muto" : micInUse ? "In uso" : "Attivo") + (hotkey ? ", Ctrl+Alt+M" : "");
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

    void UpdateSecondTimer() { second.IsEnabled = open || (timerActive && !timerPaused); }

    void TickTimer()
    {
        if (!timerActive || timerPaused) return;
        if (DateTime.Now >= timerEnd)
        {
            timerActive = false; timerDone = true;
            if (testDir == null) System.Media.SystemSounds.Exclamation.Play();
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
        var shrink = new WF.ToolStripMenuItem("Riduci sulle finestre massimizzate") { Checked = true, CheckOnClick = true };
        shrink.CheckedChanged += delegate { shrinkOnMaximized = shrink.Checked; Retarget(); };
        menu.Items.Add(shrink);
        var auto = new WF.ToolStripMenuItem("Avvia con Windows") { Checked = AutoStart, CheckOnClick = true };
        auto.CheckedChanged += delegate { AutoStart = auto.Checked; };
        menu.Items.Add(auto);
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

    void Shot(string name)
    {
        host.UpdateLayout();
        var dv = new DrawingVisual();
        using (var c = dv.RenderOpen())
        {
            c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x7F, 0xA8, 0xD8), Color.FromRgb(0xE8, 0xC4, 0xD0), 30), null, new Rect(0, 0, 720, 280));
            c.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 720, 280) }, null, new Rect(0, 0, 720, 280));
        }
        var rt = new RenderTargetBitmap(1080, 420, 144, 144, PixelFormats.Pbgra32);
        rt.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rt));
        using (var f = File.Create(System.IO.Path.Combine(testDir, name + ".png"))) enc.Save(f);
    }

    async Task RunTest()
    {
        try
        {
            var far = new Point(0, 270); var on = new Point(360, 5);
            cursor = delegate { return far; };
            Retarget(); await Task.Delay(900);
            if (part == "2") goto second;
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
            log.AppendLine("microfono presente: " + (inMute != null) + ", in uso: " + Audio.MicInUse());
            cursor = delegate { return on; }; SelectPage("Controls"); second.Stop(); SetOpen(true); second.Stop();
            SetAwake(true); DrawControls(.62f, false, "Cuffie di esempio", true); await Task.Delay(900); Shot("c-controlli");
            SetAwake(false); micMuted = micInUse = false;
            var brand = ShowBrand(700); await Task.Delay(500); Shot("0-avvio"); await brand;

            await StartMedia();
            Check("collegamento ai controlli multimediali di Windows", manager != null);
            log.AppendLine("sessione multimediale presente ora: " + (session != null));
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
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, int mods, int key);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint s);
    [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr bc, [MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbitmap); }

    public static ImageSource Thumbnail(string path, int size)
    {
        IntPtr hb = IntPtr.Zero;
        try
        {
            IShellItemImageFactory f;
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
            if (f.GetImage(new SIZE { W = size, H = size }, 0, out hb) != 0) return null;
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
        void EnumAudioEndpoints();
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate([MarshalAs(UnmanagedType.LPStruct)] Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        void OpenPropertyStore(int access, out IStore store);
    }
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
