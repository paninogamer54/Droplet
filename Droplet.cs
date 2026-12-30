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
        bool test = args.Length == 2 && args[0] == "--test";
        bool first;
        using (var mutex = new System.Threading.Mutex(true, "DropletApp" + (test ? "Test" : ""), out first))
        {
            if (!first) return;
            var app = new Application();
            app.Run(new NotchWindow(test ? args[1] : null));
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
    static readonly Color Orange = Color.FromRgb(0xFF, 0x9F, 0x0A);
    static readonly Color Blue = Color.FromRgb(0x0A, 0x84, 0xFF);

    readonly Grid host;
    readonly string testDir;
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

    public NotchWindow(string testDir)
    {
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
        Wire();
        Place();
        SourceInitialized += delegate
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            // Non ruba il focus e non compare in Alt+Tab
            Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x08000000 | 0x00000080);
        };
        Loaded += async delegate { await Start(); };
        Closed += delegate { if (tray != null) tray.Dispose(); };
    }

    void Place()
    {
        Left = testDir != null ? -4000 : (SystemParameters.PrimaryScreenWidth - HostW) / 2;
        Top = 0;
    }

    async Task Start()
    {
        SetDropHighlight(false); RefreshMusic(); RefreshShelf(); RefreshTimer(); SelectPage("Music");
        if (testDir != null) { await RunTest(); return; }
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { Dispatcher.BeginInvoke(new Action(Place)); };
        BuildTray();
        watch.Tick += delegate { WatchForeground(); };
        watch.Start();
        WatchForeground();
        await StartMedia();
        // Breve apertura iniziale, per far vedere dove si trova
        holdUntil = DateTime.Now.AddSeconds(2.5);
        SetOpen(true);
    }

    // ---------- Forma e animazione ----------

    bool HasActivity { get { return playing || timerActive || files.Count > 0; } }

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
        if (!hover) { hover = true; enteredAt = DateTime.Now; }
        lastInside = DateTime.Now;
        poll.Start();
        Retarget();
    }

    void Poll()
    {
        var now = DateTime.Now;
        if (CursorInside())
        {
            lastInside = now;
            // Un attimo di attesa evita aperture accidentali mentre si va verso le schede del browser
            if (hover && !open && (now - enteredAt).TotalMilliseconds > 260) SetOpen(true);
        }
        else if (!open || ((now - lastInside).TotalMilliseconds > 350 && now > holdUntil))
        {
            hover = false;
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
        second.Tick += delegate { TickTimer(); if (open) UpdateProgress(); };

        foreach (var n in new[] { "Music", "Shelf", "Timer" })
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
            v.ScrollToHorizontalOffset(v.HorizontalOffset - e.Delta * .6);
        };

        F<Button>("Prev").Click += delegate { if (session != null) Ignore(session.TrySkipPreviousAsync()); };
        F<Button>("Next").Click += delegate { if (session != null) Ignore(session.TrySkipNextAsync()); };
        F<Button>("Play").Click += delegate { if (session != null) Ignore(session.TryTogglePlayPauseAsync()); };
        F<Grid>("Track").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (session == null || duration <= TimeSpan.Zero) return;
            double f = e.GetPosition((Grid)s).X / ((Grid)s).ActualWidth;
            Ignore(session.TryChangePlaybackPositionAsync((long)(duration.Ticks * Math.Max(0, Math.Min(1, f)))));
        };

        foreach (Button b in F<StackPanel>("Presets").Children)
        {
            int min = int.Parse((string)b.Tag);
            b.Click += delegate { StartTimer(TimeSpan.FromMinutes(min)); };
        }
        F<Button>("TStop").Click += delegate { StopTimer(); };
        F<Button>("TPlus").Click += delegate { AddMinute(); };
        F<Button>("TPause").Click += delegate { TogglePause(); };
    }

    void SelectPage(string p)
    {
        page = p;
        foreach (var n in new[] { "Music", "Shelf", "Timer" })
        {
            var g = F<Grid>("Page" + n);
            var b = F<Button>("Tab" + n);
            bool on = n == p;
            if (on && g.Visibility != Visibility.Visible) { g.Opacity = 0; Fade(g, 1, 180, 0); }
            g.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            b.Background = on ? new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2E)) : Brushes.Transparent;
            b.Foreground = on ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x9F));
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

    // Priorita' a destra: timer > musica > ripiano
    void RefreshCompact()
    {
        var art = F<Border>("CArt"); var icon = F<Path>("CIcon");
        var bars = F<StackPanel>("CBars"); var text = F<TextBlock>("CText");
        bool showBars = playing && !timerActive;
        art.Visibility = playing ? Visibility.Visible : Visibility.Collapsed;
        icon.Visibility = !playing && HasActivity ? Visibility.Visible : Visibility.Collapsed;
        bars.Visibility = showBars ? Visibility.Visible : Visibility.Collapsed;
        text.Visibility = HasActivity && !showBars ? Visibility.Visible : Visibility.Collapsed;
        AnimateBars(showBars);
        if (timerActive)
        {
            icon.Data = (Geometry)host.FindResource("TimerIcon"); icon.Fill = text.Foreground = new SolidColorBrush(Orange);
            text.Text = Fmt(Remaining);
        }
        else if (files.Count > 0)
        {
            icon.Data = (Geometry)host.FindResource("FolderIcon"); icon.Fill = new SolidColorBrush(Blue); text.Foreground = Brushes.White;
            text.Text = files.Count + " file";
        }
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
        z.Stroke = on ? new SolidColorBrush(Blue) : Brushes.Transparent;
        z.Fill = new SolidColorBrush(on ? Color.FromRgb(0x06, 0x1B, 0x33) : Color.FromRgb(0x16, 0x16, 0x18));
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
        F<TextBlock>("TimerTitle").Text = timerDone ? "Tempo scaduto" : "Timer";
        F<TextBlock>("TimerTitle").Foreground = timerDone ? new SolidColorBrush(Orange) : Brushes.White;
        F<TextBlock>("TimerSub").Text = timerDone ? "Ne avvii un altro? Scegli i minuti" : "Scegli i minuti";
        F<StackPanel>("Idle").Visibility = timerActive ? Visibility.Collapsed : Visibility.Visible;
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
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Esci", null, delegate { Close(); });
        var bmp = new System.Drawing.Bitmap(32, 32);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var drop = new System.Drawing.Drawing2D.GraphicsPath())
            {
                drop.AddBezier(16f, 1f, 19f, 8f, 26f, 13f, 26f, 20.5f);
                drop.AddArc(6f, 10.5f, 20f, 20f, 0f, 180f);
                drop.AddBezier(6f, 20.5f, 6f, 13f, 13f, 8f, 16f, 1f);
                drop.CloseFigure();
                g.FillPath(System.Drawing.Brushes.White, drop);
            }
        }
        tray = new WF.NotifyIcon { Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon()), Text = "Droplet", Visible = true, ContextMenuStrip = menu };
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
            Shot("1-riposo"); Check("a riposo alta 30", h.X == 30);
            Check("ciclo di rendering fermo a riposo", !animating);

            maximized = true; Retarget(); await Task.Delay(900);
            Check("ridotta su finestra massimizzata", h.X == 6);
            maximized = false; fullscreen = true; Retarget(); await Task.Delay(900);
            Check("nascosta a schermo intero", F<Grid>("Notch").Visibility == Visibility.Collapsed);
            fullscreen = false; Retarget();

            cursor = delegate { return on; }; Enter(); await Task.Delay(120);
            Check("non si apre subito", !open);
            await Task.Delay(1100); Check("si apre dopo l'attesa", open && h.X == OpenH);
            Shot("2-musica-vuota");
            cursor = delegate { return far; }; await Task.Delay(1400);
            Check("si chiude quando il mouse esce", !open && h.X == 30);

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

            SelectPage("Timer"); await Task.Delay(300); Shot("6-timer-scelta");
            StartTimer(TimeSpan.FromMinutes(5)); timerEnd = DateTime.Now.AddSeconds(192); await Task.Delay(500); Shot("7-timer-in-corso");
            TogglePause(); var before = Remaining; await Task.Delay(1300); Check("la pausa ferma il tempo", Remaining == before);
            TogglePause(); AddMinute(); Check("+1 minuto", (Remaining - before).TotalSeconds >= 59);
            cursor = delegate { return far; }; await Task.Delay(1500); Shot("8-timer-chiuso");
            timerEnd = DateTime.Now; await Task.Delay(1300); Check("a fine timer si apre da sola", open && timerDone); Shot("9-timer-scaduto");

            await StartMedia();
            Check("collegamento ai controlli multimediali di Windows", manager != null);
            log.AppendLine("sessione multimediale presente ora: " + (session != null));
        }
        catch (Exception ex) { log.AppendLine("ERRORE " + ex); }
        File.WriteAllText(System.IO.Path.Combine(testDir, "esito.txt"), log.ToString());
        Close();
    }
}

class DarkMenu : WF.ProfessionalColorTable
{
    static readonly System.Drawing.Color Bg = System.Drawing.Color.FromArgb(0x1C, 0x1C, 0x1E), Hi = System.Drawing.Color.FromArgb(0x3A, 0x3A, 0x3C), Accent = System.Drawing.Color.FromArgb(0x0A, 0x84, 0xFF);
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
