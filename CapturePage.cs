// La sezione Cattura: miniatura dello schermo, foto, video e le loro animazioni.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

partial class NotchWindow
{
    const double MiniW = 192, MiniH = 108;
    readonly RectangleGeometry miniRegion = new RectangleGeometry(new Rect(2, 2, MiniW - 4, MiniH - 4), 5, 5);
    readonly TranslateTransform modeThumb = new TranslateTransform();
    readonly Liquid[] shutters = { new Liquid(Lagoon, 14, .5), new Liquid(Coral, 14, .5), new Liquid(Color.FromRgb(0xB0, 0xB0, 0xB8), 14, .3), new Liquid(Color.FromRgb(0xB0, 0xB0, 0xB8), 14, .3), new Liquid(Coral, 14, .5), new Liquid(Color.FromRgb(0xB0, 0xB0, 0xB8), 14, .3) };
    int captureMode;             // 0 schermo, 1 finestra, 2 area
    Int32Rect? lastArea;
    bool capturing;              // si sta scegliendo o contando: niente seconda cattura
    int countdown;
    Recorder recorder;
    Int32Rect recordArea;
    Window recordFrame;
    Flight flight;
    readonly Spring belly = new Spring(0); // la notch che si sporge verso cio' che beve
    DateTime shotUntil;
    string captureError;
    bool grabbingMini;
    DateTime lastMini;

    bool Recording { get { return recorder != null; } }
    bool ShotOn { get { return DateTime.Now < shotUntil; } }
    double PxPerDip { get { var s = PresentationSource.FromVisual(this); return s == null ? 1 : s.CompositionTarget.TransformToDevice.M11; } }

    void BuildCapture()
    {
        var full = new RectangleGeometry(new Rect(0, 0, MiniW, MiniH));
        F<Grid>("Mini").Clip = new RectangleGeometry(new Rect(0, 0, MiniW, MiniH), 18, 18);
        F<Path>("MiniDim").Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, miniRegion);
        F<Path>("MiniEdge").Data = miniRegion;
        F<Border>("ModeThumb").RenderTransform = modeThumb;
        var names = new[] { Lang.T("Schermo", "Screen"), Lang.T("Finestra che stai usando", "Window you're using"), "Area" };
        for (int i = 0; i < 3; i++)
        {
            int m = i;
            var g = F<Grid>("Mode" + i);
            g.ToolTip = names[i];
            g.MouseLeftButtonDown += delegate { SetCaptureMode(m); };
        }
        var buttons = new[] { "Shoot", "Record", "ReadText", "RecPause", "RecStop", "PickInk" };
        for (int i = 0; i < 6; i++)
        {
            var liquid = shutters[i]; var b = F<Button>(buttons[i]);
            F<Grid>(buttons[i] + "Liquid").Children.Add(liquid);
            b.MouseEnter += delegate { liquid.Flow(1, 380); };
            b.MouseLeave += delegate { liquid.Flow(0, 380); };
        }
        F<Button>("Shoot").Click += async delegate { await Shoot(captureMode); };
        F<Button>("Record").Click += async delegate { await StartRecording(captureMode); };
        F<Button>("ReadText").Click += async delegate { await CopyText(captureMode); };
        F<Button>("PickInk").Click += delegate { PickColor(); };
        F<Button>("RecPause").Click += delegate { if (Recording) { recorder.TogglePause(); RefreshRecording(); } };
        F<Button>("RecStop").Click += delegate { StopRecording(); };
        int mode;
        SetCaptureMode(int.TryParse(prefs["cattura"], out mode) && mode >= 0 && mode < 3 ? mode : 2);
        RefreshRecording();
    }

    // ---------- Miniatura ----------

    void SetCaptureMode(int m)
    {
        captureMode = m;
        prefs["cattura"] = m.ToString();
        for (int i = 0; i < 3; i++) F<Path>("ModeIcon" + i).Fill = new SolidColorBrush(i == m ? Lagoon : Color.FromRgb(0xA3, 0xA3, 0xAA));
        modeThumb.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(m * 56.6, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } });
        AimMini(true);
    }

    Int32Rect? TargetWindow()
    {
        var h = Native.GetForegroundWindow();
        var cls = new System.Text.StringBuilder(64);
        Native.GetClassName(h, cls, 64);
        var c = cls.ToString();
        if (h == hwnd || c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return null;
        return Grab.Window(h);
    }

    void AimMini(bool animate)
    {
        var s = Grab.Screen;
        Int32Rect r = s;
        if (Recording) r = recordArea;
        else if (captureMode == 1) r = TargetWindow() ?? s;
        else if (captureMode == 2) r = lastArea ?? new Int32Rect(s.Width / 4, s.Height / 4, s.Width / 2, s.Height / 2);
        double kx = MiniW / s.Width, ky = MiniH / s.Height;
        double x = Math.Max(1.5, r.X * kx), y = Math.Max(1.5, r.Y * ky);
        var to = new Rect(x, y, Math.Max(4, Math.Min(MiniW - 1.5, (r.X + r.Width) * kx) - x), Math.Max(4, Math.Min(MiniH - 1.5, (r.Y + r.Height) * ky) - y));
        bool whole = r.Width == s.Width && r.Height == s.Height;
        miniRegion.RadiusX = miniRegion.RadiusY = whole ? 16.5 : 4;
        F<Path>("MiniEdge").Stroke = new SolidColorBrush(Recording ? Coral : Lagoon);
        if (animate) miniRegion.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(to, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        else { miniRegion.BeginAnimation(RectangleGeometry.RectProperty, null); miniRegion.Rect = to; }
    }

    // Lo schermo in piccolo si aggiorna solo mentre lo stai guardando
    async void RefreshMini()
    {
        if (testDir != null || grabbingMini || !open || page != "Capture" || (DateTime.Now - lastMini).TotalMilliseconds < 700) return;
        grabbingMini = true;
        try
        {
            HideFromCapture();
            var img = await Task.Run(delegate { Grab.DwmFlush(); return Grab.Image(Grab.Screen, 384, 216); });
            F<Border>("MiniImage").Background = new ImageBrush(img) { Stretch = Stretch.Fill };
            AimMini(false);
        }
        catch { }
        finally { grabbingMini = false; lastMini = DateTime.Now; }
    }

    // La notch non deve finire nelle foto e nei video: Windows la toglie dalle catture finche' serve
    bool hidden, stageAway, part_; // part_: nelle prove le gocce si devono poter fotografare
    void HideFromCapture()
    {
        bool want = capturing || Recording || flight != null || (open && page == "Capture");
        bool away = capturing || Recording || guiding; if (stageHwnd != IntPtr.Zero && part != "26" && !part_ && away != stageAway) { stageAway = away; Grab.SetWindowDisplayAffinity(stageHwnd, away ? 0x11u : 0u); }
        if (want == hidden || hwnd == IntPtr.Zero) return;
        hidden = want;
        Grab.SetWindowDisplayAffinity(hwnd, want ? 0x11u : 0u);
    }

    // ---------- Foto ----------

    static string Folder(Environment.SpecialFolder root) { return System.IO.Path.Combine(Environment.GetFolderPath(root), "Droplet"); }
    string NewFile(string what, string ext)
    {
        var dir = testDir ?? Folder(ext == ".mp4" ? Environment.SpecialFolder.MyVideos : Environment.SpecialFolder.MyPictures);
        Directory.CreateDirectory(dir);
        var name = System.IO.Path.Combine(dir, what + " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss"));
        var path = name + ext;
        for (int i = 2; File.Exists(path); i++) path = name + " (" + i + ")" + ext;
        return path;
    }

    // La notch si chiude e non si riapre da sola sotto il mouse
    void StepAside(double seconds)
    {
        holdUntil = DateTime.MinValue;
        enteredAt = DateTime.Now.AddSeconds(seconds);
        SetOpen(false);
    }

    async Task<Int32Rect?> Choose(int mode)
    {
        if (mode == 0) return Grab.Screen;
        if (mode == 1) return TargetWindow() ?? Grab.Screen;
        var before = Native.GetForegroundWindow();
        var img = await Task.Run(delegate { Grab.DwmFlush(); Grab.DwmFlush(); return Grab.Image(Grab.Screen); });
        var r = await new Picker(img, PxPerDip, lastArea).Pick();
        SetForegroundWindow(before);
        if (r != null) { lastArea = r; picked = img; }
        return r;
    }
    BitmapSource picked; // lo schermo com'era quando hai scelto l'area
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    async Task<BitmapSource> Take(Int32Rect a)
    {
        if (picked == null) return await Task.Run(delegate { Grab.DwmFlush(); Grab.DwmFlush(); return Grab.Image(a); });
        var c = new CroppedBitmap(picked, a); c.Freeze();
        return c;
    }

    async Task Shoot(int mode)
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
            bool hint = mode == 2 && Tips < 3; if (hint) Tips++;
            Drink(img, r.Value, hint ? Lang.T("Tiralo giù per tenerlo", "Pull it down to keep it") : null); Fresh(img);
            if (testDir == null) CopyImage(img);
            if (!prefs.On("foto.salva")) return;
            var path = NewFile("Screenshot", ".png");
            await Task.Run(delegate
            {
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img));
                using (var f = File.Create(path)) enc.Save(f);
            });
            AddVisitor(path);
        }
        catch (Exception e) { Fail(e.Message); }
        finally { capturing = false; picked = null; HideFromCapture(); }
    }

    static void CopyImage(BitmapSource img)
    {
        for (int i = 0; i < 5; i++)
            try { Clipboard.SetImage(img); return; }
            catch { System.Threading.Thread.Sleep(30); } // appunti occupati per un attimo da un altro programma
    }

    string note, noteIcon;
    int Tips { get { int n; return testDir != null ? 9 : int.TryParse(prefs["ritaglio.visto"], out n) ? n : 0; } set { prefs["ritaglio.visto"] = value.ToString(); } } // il suggerimento si da' solo le prime volte
    void Notice(BitmapSource img, string text, string icon)
    {
        note = text; noteIcon = icon; captureError = null; ready = null;
        shotUntil = DateTime.Now.AddSeconds(text == null ? 1.7 : 2.4);
        ShowShot(img);
    }

    void Fail(string why)
    {
        captureError = why.Length > 34 ? Lang.T("Cattura non riuscita", "Capture failed") : why;
        shotUntil = DateTime.Now.AddSeconds(3);
        ShowShot(null);
    }

    // ---------- La notch beve la cattura, poi il check ----------

    void Drink(BitmapSource img, Int32Rect r, string text = null, bool silent = false)
    {
        double k = PxPerDip;
        var s = Grab.Screen;
        fresh = null; if (flight != null) flight.Close();
        flight = new Flight(img, new Rect(r.X / k, r.Y / k, r.Width / k, r.Height / k), s.Width / k, s.Height / k, hwnd, testDir != null && part != "6") { Note = text, Silent = silent };
        HideFromCapture();
        Retarget();
    }

    // Chiamata a ogni fotogramma dal ciclo dell'animazione
    bool StepDrink(double dt)
    {
        if (flight != null)
        {
            flight.Step(dt);
            // La pancia dura un attimo: si sente piu' di quanto si veda
            belly.Target = flight.Progress > .66 && flight.Progress < 1 ? 10 : 0;
            if (flight.Progress >= 1)
            {
                var f = flight;
                flight.Close(); flight = null;
                w.V += 230; // un piccolo sussulto mentre ingoia
                if (!f.Silent) Notice(f.Image, f.Note, null); if (f.Files != null) FreshFiles(f.Files);
                HideFromCapture();
            }
        }
        else belly.Target = Tuggable && hover ? 7 : 0;
        bool moving = belly.Target > 0 ? belly.Step(dt, 1500, 60) : belly.Step(dt, 1100, 62);
        return moving || flight != null;
    }

    // L'anello si chiude girando, poi arriva il segno: spunta se va bene, X rossa se non va
    static void Verdict(Grid at, bool ok)
    {
        at.Children.Clear();
        var ink = new SolidColorBrush(ok ? Lagoon : Coral); var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var turn = new RotateTransform();
        var ring = Stroke("M9,1.4 A7.6,7.6 0 1 1 8.99,1.4", ink, 24); ring.RenderTransformOrigin = new Point(.5, .5); ring.RenderTransform = turn; at.Children.Add(ring);
        ring.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(330)) { EasingFunction = ease });
        turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(-120, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease });
        int delay = 230;
        foreach (var line in ok ? new[] { "M5.6,9.3 L8,11.7 L12.5,6.8" } : new[] { "M6.3,6.3 L11.7,11.7", "M11.7,6.3 L6.3,11.7" })
        {
            var mark = Stroke(line, ink, ok ? 6 : 4); at.Children.Add(mark);
            mark.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(ok ? 6 : 4, 0, TimeSpan.FromMilliseconds(ok ? 190 : 130)) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(delay) });
            mark.BeginAnimation(OpacityProperty, new DoubleAnimationUsingKeyFrames { KeyFrames = { new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)), new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))) } });
            delay += 90;
        }
    }
    static Path Stroke(string d, Brush ink, double dash)
    {
        return new Path { Data = Geometry.Parse(d), Stroke = ink, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { dash, dash }, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
    }

    async void ShowShot(BitmapSource img)
    {
        var until = shotUntil;
        if (img != null)
        {
            var small = new TransformedBitmap(img, new ScaleTransform(Math.Min(1, 84.0 / img.PixelWidth), Math.Min(1, 84.0 / img.PixelWidth)));
            F<Border>("CShot").Background = new ImageBrush(small) { Stretch = note != null ? Stretch.Uniform : Stretch.UniformToFill };
        }
        Verdict(F<Grid>("CCheck"), captureError == null);
        RefreshCompact();
        do await Task.Delay(Math.Max(20, (int)(shotUntil - DateTime.Now).TotalMilliseconds + 30)); while (ShotOn && until <= shotUntil && captureError == null && (fresh != null || ready != null));
        if (!ShotOn) { captureError = null; fresh = null; ready = null; RefreshCompact(); Wake(); }
    }

    // ---------- Video ----------

    async Task StartRecording(int mode)
    {
        if (capturing || Recording) return;
        capturing = true; picked = null; captureError = null;
        try
        {
            HideFromCapture();
            var r = await Choose(mode);
            StepAside(r == null ? .6 : 2.2);
            if (r == null) return;
            recordArea = new Int32Rect(r.Value.X, r.Value.Y, r.Value.Width & ~1, r.Value.Height & ~1);
            if (recordArea.Width != Grab.Screen.Width || recordArea.Height != Grab.Screen.Height) ShowFrame();
            if (prefs.On("video.conto"))
                for (countdown = 3; countdown > 0; countdown--) { RefreshCompact(); await Task.Delay(500); }
            var path = NewFile("Video", ".mp4");
            var rec = new Recorder(recordArea, path, prefs["video.voce"] == "si");
            rec.Done += delegate { Dispatcher.BeginInvoke(new Action(delegate { Recorded(rec, path); })); };
            recorder = rec;
            rec.Start();
        }
        catch (Exception e) { countdown = 0; HideFrame(); Fail(e.Message); }
        finally { capturing = false; picked = null; HideFromCapture(); UpdateSecondTimer(); RefreshRecording(); }
    }

    void StopRecording() { if (Recording) { StepAside(2.4); recorder.Stop(); } }

    void Recorded(Recorder rec, string path)
    {
        if (recorder != rec) return;
        BitmapSource last = null;
        try { last = Grab.Image(recordArea); } catch { }
        recorder = null;
        HideFrame(); UpdateSecondTimer(); RefreshRecording();
        if (rec.Error != null)
        {
            try { if (new FileInfo(path).Length == 0) File.Delete(path); } catch { }
            Fail(rec.Error);
        }
        else { if (last != null) Drink(last, recordArea); AddVisitor(path); }
        HideFromCapture();
    }

    void RefreshRecording()
    {
        var on = Recording ? Visibility.Visible : Visibility.Collapsed;
        F<Grid>("CapIdle").Visibility = Recording ? Visibility.Collapsed : Visibility.Visible;
        F<Grid>("CapRec").Visibility = on;
        if (Recording)
        {
            F<TextBlock>("RecTime").Text = Fmt(recorder.Elapsed);
            F<TextBlock>("RecPauseText").Text = recorder.Paused ? Lang.T("Riprendi", "Resume") : Lang.T("Pausa", "Pause");
            F<Path>("RecPauseIcon").Data = (Geometry)host.FindResource(recorder.Paused ? "PlayShape" : "PauseShape");
        }
        AimMini(false);
        RefreshCompact();
    }

    // Il puntino respira solo mentre registra davvero
    bool pulsing;
    void Pulse(bool on)
    {
        if (on == pulsing) return;
        pulsing = on;
        foreach (var n in new[] { "CRec", "RecDot" })
        {
            var e = F<Ellipse>(n);
            if (!on) { e.BeginAnimation(OpacityProperty, null); continue; }
            var a = new DoubleAnimation(1, .35, TimeSpan.FromMilliseconds(800)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
            Timeline.SetDesiredFrameRate(a, 20);
            e.BeginAnimation(OpacityProperty, a);
        }
    }

    void ShowFrame()
    {
        if (testDir != null && part != "6") return;
        double k = PxPerDip, m = 4;
        recordFrame = Glass(new Rect(recordArea.X / k - m, recordArea.Y / k - m, recordArea.Width / k + 2 * m, recordArea.Height / k + 2 * m));
        recordFrame.Content = new Rectangle { Stroke = new SolidColorBrush(Coral), StrokeThickness = 2, RadiusX = 6, RadiusY = 6, Margin = new Thickness(1) };
        recordFrame.Show();
        Through(recordFrame, hwnd);
    }
    void HideFrame() { if (recordFrame != null) recordFrame.Close(); recordFrame = null; }

    // Finestra trasparente che non riceve mai il mouse e non finisce nelle catture
    public static Window Glass(Rect r)
    {
        return new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, IsHitTestVisible = false, Left = r.X, Top = r.Y, Width = r.Width, Height = r.Height };
    }
    public static void Through(Window x, IntPtr under)
    {
        var h = new WindowInteropHelper(x).Handle;
        Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x08000000 | 0x80 | 0x20);
        Grab.SetWindowDisplayAffinity(h, 0x11);
        if (under != IntPtr.Zero) SetWindowPos(h, under, 0, 0, 0, 0, 0x13); // subito sotto la notch
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);

    // ---------- Scorciatoia ----------

    readonly Shortcut shotKey = new Shortcut(2, "SCP"), textKey = new Shortcut(3, "TXO");

    // Foto di un'area; se sta registrando, ferma il video
    async void ShotKeyPressed() { if (Recording) StopRecording(); else await Shoot(2); }
    async void TextKeyPressed() { await CopyText(2); }
}

// Il ritaglio che vola nella notch
class Flight
{
    public readonly BitmapSource Image;
    public readonly Canvas Stage;
    public double Progress; public string Note; public bool Silent; public string[] Files;
    const double Time = .34;
    readonly Window window; readonly Rect from; readonly double middle; readonly Border flash; readonly MatrixTransform move = new MatrixTransform();
    readonly Border picture; readonly double intro;
    double t;

    public Flight(BitmapSource img, Rect from, double sw, double sh, IntPtr notch, bool test, double intro = 0)
    {
        Image = img; this.from = from; middle = sw / 2; this.intro = intro;
        picture = new Border { Width = from.Width, Height = from.Height, CornerRadius = new CornerRadius(10), Background = new ImageBrush(img) { Stretch = Stretch.Fill }, RenderTransform = move };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.Linear);
        flash = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(10), Opacity = intro > 0 ? 0 : .45 };
        if (intro > 0) picture.Opacity = 0;
        picture.Child = flash;
        Canvas.SetLeft(picture, from.X); Canvas.SetTop(picture, from.Y);
        Stage = new Canvas { Width = sw, Height = sh, ClipToBounds = true };
        Stage.Children.Add(picture);
        if (test) return;
        window = NotchWindow.Glass(new Rect(0, 0, sw, Math.Min(sh, from.Bottom + 60)));
        window.Content = Stage;
        window.Show();
        NotchWindow.Through(window, notch);
    }

    public void Step(double dt)
    {
        t += dt;
        double p = Progress = Math.Max(0, Math.Min(1, (t - intro) / Time));
        if (t < intro)
        {
            // Un download non era sullo schermo: prima sboccia sotto la notch
            double a = t / intro, z = .55 + .45 * (1 - Math.Pow(1 - a, 3));
            flash.Opacity = 0; picture.Opacity = Math.Min(1, a * 1.8); Progress = 0;
            move.Matrix = new Matrix(z, 0, 0, z, from.Width / 2 * (1 - z), from.Height / 2 * (1 - z));
            return;
        }
        picture.Opacity = 1;
        flash.Opacity = intro > 0 ? 0 : .45 * Math.Max(0, 1 - p * 3);
        // Parte morbido e accelera: come se venisse risucchiato
        double e = p * p * (.35 + .65 * p), end = Math.Min(44 / from.Width, 22 / from.Height), k = 1 + (Math.Min(1, end) - 1) * Math.Pow(e, .8);
        double pull = Math.Sin(Math.PI * p) * p, sx = k * (1 - .3 * pull), sy = k * (1 + .22 * pull);
        double cx = from.Width / 2, dx = (middle - from.X - cx) * e, dy = (4 - from.Y) * e;
        move.Matrix = new Matrix(sx, 0, 0, sy, cx - cx * sx + dx, dy);
    }
    public void Close() { if (window != null) window.Close(); }
}

// Scelta di un'area: lo schermo si ferma e si trascina sopra
class Picker
{
    readonly Window window; readonly TaskCompletionSource<Int32Rect?> done = new TaskCompletionSource<Int32Rect?>();
    readonly RectangleGeometry hole = new RectangleGeometry(new Rect(-10, -10, 0, 0));
    readonly Rectangle edge = new Rectangle { Stroke = new SolidColorBrush(Color.FromRgb(0x4D, 0xE8, 0xC2)), StrokeThickness = 1.5, Visibility = Visibility.Collapsed };
    readonly TextBlock size = new TextBlock { Foreground = Brushes.White, FontSize = 12, FontWeight = FontWeights.SemiBold };
    readonly Border tag, hint; readonly double k; readonly double sw, sh;
    Point start; bool dragging; Int32Rect? again; readonly Rectangle ghost = new Rectangle { Stroke = new SolidColorBrush(Color.FromArgb(0xB0, 0x4D, 0xE8, 0xC2)), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 4 }, RadiusX = 3, RadiusY = 3 };

    public Picker(BitmapSource screen, double k, Int32Rect? again = null)
    {
        this.again = again;
        this.k = k; sw = screen.PixelWidth / k; sh = screen.PixelHeight / k;
        var c = new Canvas { Width = sw, Height = sh, Background = Brushes.Black };
        var img = new Image { Source = screen, Width = sw, Height = sh, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        c.Children.Add(img);
        c.Children.Add(new Path { Fill = new SolidColorBrush(Color.FromArgb(0x78, 0, 0, 0)), Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, sw, sh)), hole) });
        if (again != null) { ghost.Width = again.Value.Width / k + 3; ghost.Height = again.Value.Height / k + 3; Canvas.SetLeft(ghost, again.Value.X / k - 1.5); Canvas.SetTop(ghost, again.Value.Y / k - 1.5); c.Children.Add(ghost); }
        c.Children.Add(edge);
        tag = Pill(size); tag.Visibility = Visibility.Collapsed; c.Children.Add(tag);
        hint = Pill(new TextBlock { Text = Lang.T("Trascina per scegliere l'area     ", "Drag to choose the area     ") + (again != null ? Lang.T("Invio: la stessa di prima     ", "Enter: same as last time     ") : "") + Lang.T("Esc per annullare", "Esc to cancel"), Foreground = Brushes.White, FontSize = 13 });
        hint.Measure(new Size(900, 100)); Canvas.SetLeft(hint, (sw - hint.DesiredSize.Width) / 2); Canvas.SetTop(hint, sh * .82);
        c.Children.Add(hint);
        window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, Left = 0, Top = 0, Width = sw, Height = sh, Content = c, Cursor = Cursors.Cross, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), Title = Lang.T("Droplet: scegli un'area", "Droplet: choose an area") };
        window.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) End(null); else if (e.Key == Key.Enter && !dragging) Same(); };
        window.MouseRightButtonUp += delegate { End(null); };
        window.Deactivated += delegate { End(null); };
        window.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { Begin(e.GetPosition(c)); window.CaptureMouse(); };
        window.MouseMove += delegate(object s, MouseEventArgs e) { if (dragging) Drag(e.GetPosition(c)); };
        window.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (dragging) { Drag(e.GetPosition(c)); window.ReleaseMouseCapture(); Finish(); } };
    }
    static Border Pill(UIElement x) { return new Border { Child = x, Background = new SolidColorBrush(Color.FromArgb(0xD8, 0, 0, 0)), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 5, 10, 6) }; }

    public Canvas Stage { get { return (Canvas)window.Content; } }
    public Task<Int32Rect?> Pick() { window.Show(); window.Activate(); window.Focus(); return done.Task; }
    public Task<Int32Rect?> Result { get { return done.Task; } }

    public void Begin(Point p) { start = p; dragging = true; hint.Visibility = ghost.Visibility = Visibility.Collapsed; edge.Visibility = tag.Visibility = Visibility.Visible; Drag(p); }
    Int32Rect? Pixels()
    {
        var r = hole.Rect;
        return Grab.Clip((int)Math.Round(r.Left * k), (int)Math.Round(r.Top * k), (int)Math.Round(r.Right * k), (int)Math.Round(r.Bottom * k));
    }
    public void Drag(Point p)
    {
        p = new Point(Math.Max(0, Math.Min(sw, p.X)), Math.Max(0, Math.Min(sh, p.Y)));
        var r = new Rect(start, p); hole.Rect = r;
        edge.Width = r.Width + 3; edge.Height = r.Height + 3; Canvas.SetLeft(edge, r.X - 1.5); Canvas.SetTop(edge, r.Y - 1.5);
        size.Text = Math.Round(r.Width * k) + " × " + Math.Round(r.Height * k);
        tag.Measure(new Size(400, 100));
        Canvas.SetLeft(tag, Math.Max(4, Math.Min(sw - tag.DesiredSize.Width - 4, r.Right - tag.DesiredSize.Width)));
        Canvas.SetTop(tag, r.Bottom + 38 < sh ? r.Bottom + 8 : r.Bottom - 36);
    }
    public void Finish()
    {
        dragging = false;
        var r = Pixels();
        if (r != null) { End(r); return; }
        // Solo un clic: si riparte
        hole.Rect = new Rect(-10, -10, 0, 0); edge.Visibility = tag.Visibility = Visibility.Collapsed; hint.Visibility = ghost.Visibility = Visibility.Visible;
    }
    // Una diapositiva dopo l'altra, lo stesso riquadro di un video: non serve ritagliarlo ogni volta
    public void Same() { if (again != null) End(again); }
    void End(Int32Rect? r) { if (done.TrySetResult(r)) window.Close(); }
}
