// Una goccia di vetro che si stacca dalla notch e va dove serve. Ci stanno dentro il ritaglio, la risposta sul testo, i file pronti e la guida.
// Tutte vivono su un solo foglio trasparente grande come lo schermo: il mouse lo attraversa, tranne dove c'e' davvero una goccia.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;

// Un corpo di liquido: il corpo della goccia, oppure uno dei suoi due pulsanti
sealed class Pezzo
{
    public readonly Spring X = new Spring(0), Y = new Spring(0), W = new Spring(18), H = new Spring(18), R = new Spring(18), Feel = new Spring(0);
    public double Stiff = 150, Drag = 20, Ink; public bool On, Fit, Corner; // Corner: il contenuto parte dall'angolo in alto a sinistra e si scopre crescendo
    // Fit: il contenuto cambia misura insieme alla goccia (le immagini)
    public FrameworkElement Face; public Border Dark; public double FaceW, FaceH, Show = 1; // Dark: il nero di chi non ha il vetro
    public void Born(double x, double y, double r) { On = true; foreach (var s in new[] { X, Y }) s.V = 0; X.X = X.Target = x; Y.X = Y.Target = y; foreach (var s in new[] { W, H, R }) { s.X = s.Target = r; s.V = 0; } }
    public void Go(double x, double y, double k, double c) { X.Target = x; Y.Target = y; Stiff = k; Drag = c; }
    public void Size(double w, double h, double r) { W.Target = w / 2; H.Target = h / 2; R.Target = r; }
    public bool Step(double dt)
    {
        return X.Step(dt, Stiff, Drag) | Y.Step(dt, Stiff, Drag) | W.Step(dt, 230, 23) | H.Step(dt, 230, 23) | R.Step(dt, 230, 26) | NotchWindow.Settle(Feel, dt, 400, 29);
    }
    // In corsa si allunga nel verso in cui va, come una goccia vera
    public void Box(double stretch, out double w, out double h)
    {
        double q = Math.Min(.3, Math.Abs(Y.V) * .00022) * stretch, z = Math.Min(.3, Math.Abs(X.V) * .00022) * stretch;
        w = Math.Max(1, W.X * (1 + z - q * .55)) * (1 + .012 * Feel.X); h = Math.Max(1, H.X * (1 + q - z * .55)) * (1 + .028 * Feel.X);
    }
}

sealed class Goccia
{
    readonly NotchWindow own; public readonly Canvas Layer = new Canvas(); readonly Rectangle pane = new Rectangle { IsHitTestVisible = false }; readonly VetroEffect look; Lente lens;
    WriteableBitmap clear, soft; bool asked; Int32Rect area; double glassIn; int texW, texH;
    public readonly Pezzo Body = new Pezzo(), Left = new Pezzo(), Right = new Pezzo(); readonly Pezzo[] all;
    readonly Spring neck = new Spring(.5), join = new Spring(.5), glow = new Spring(0), spread = new Spring(46), dent = new Spring(0);
    public double Stretch = 1, Shade, Veil; public bool Big, Awake; // Big: una finestra, non una goccia: sta di fianco alla notch e non si lancia via
    public double Neck { set { neck.X = neck.Target = value; } } public void Room(double w, double h) { wl = wr = Up(w / 2 * 1.1 + 44); wt = wb = Up(h / 2 * 1.1 + 44); } // il posto che le servira', chiesto subito
    public bool Home, Held, Dead; public bool Over; public Action Gone; public Action<bool> Hover; public Action<Goccia> Each; // Each: a ogni passo, prima di disegnare
    Point grip, lamp, finger; Pezzo under; readonly Queue<KeyValuePair<double, Point>> trail = new Queue<KeyValuePair<double, Point>>(); double clock;

    public Goccia(NotchWindow own, VetroEffect look, Lente lens)
    {
        this.own = own; this.look = look; this.lens = lens; all = new[] { Body, Left, Right };
        if (look != null) { pane.Fill = Brushes.Black; pane.Effect = look; look.Vivo = Nothing; look.Nebbia = Nothing; Layer.Children.Add(pane); }
        foreach (var p in all) { p.Dark = new Border { Background = Brushes.Black, Visibility = Visibility.Collapsed, IsHitTestVisible = false }; if (look == null) Layer.Children.Add(p.Dark); }
    }

    static readonly Brush Nothing = Blank(); static Brush Blank() { var b = new ImageBrush(BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr32, null, new byte[4], 4)); b.Freeze(); return b; } // finche' non si e' letto lo sfondo

    // ---------- Contenuto ----------

    public void Put(Pezzo p, FrameworkElement face, double w, double h)
    {
        if (p.Face != null) Layer.Children.Remove(p.Face);
        p.Face = face; p.FaceW = w; p.FaceH = h; if (face != null) { face.Opacity = 0; Layer.Children.Add(face); }
    }
    // Un pulsante che nasce dal corpo della goccia
    public void Bud(Pezzo p, Button b, double fromX, double x, double y, double w, double h)
    {
        p.Born(fromX, Body.Y.X + Body.H.X - 20, 17); p.Go(x, y, 190, 19); p.Size(40, h, h / 2); b.Width = w; b.Height = h; b.Tag = look != null ? "vetro" : "nero"; Put(p, b, w, h); join.X = join.Target = 34;
        b.MouseEnter += delegate { Touch(p, 1); }; b.MouseLeave += delegate { Touch(p, 0); };
        b.PreviewMouseLeftButtonDown += delegate { Touch(p, 2); }; b.PreviewMouseLeftButtonUp += delegate { Touch(p, b.IsMouseOver ? 1 : 0); };
    }
    public void Part() { join.Target = .5; }
    public void DropButtons() { foreach (var p in new[] { Left, Right }) { p.On = false; Put(p, null, 0, 0); } join.Target = .5; }

    void Touch(Pezzo p, int how) // come i pulsanti sotto la notch
    {
        p.Feel.Target = how == 2 ? -1 : how == 1 ? .35 : 0; if (how == 2) { p.Feel.V -= 7; glow.V += 1; dent.V += 10; }
        if (how > 0) { under = p; finger = own.Where(); if (glow.X < .03) lamp = finger; } else if (under != p) return;
        glow.Target = how == 2 ? .25 : how == 1 ? .15 : 0; spread.Target = how == 2 ? 74 : 44; dent.Target = how == 2 ? 1.3 : how == 1 ? .3 : 0; own.Flow();
    }

    // ---------- Muoverla ----------

    public void Hold(Point at) { Held = true; Home = false; grip = new Point(Body.X.X - at.X, Body.Y.X - at.Y); trail.Clear(); own.Flow(); }
    public void Grab(Vector v) { grip += v; }
    void Follow(Point at)
    {
        Body.Go(at.X + grip.X, at.Y + grip.Y, 620, 44);
        trail.Enqueue(new KeyValuePair<double, Point>(clock, at)); while (trail.Count > 2 && clock - trail.Peek().Key > .09) trail.Dequeue();
    }
    // Lanciata verso l'alto, o lasciata sulla notch: torna a casa. Altrimenti scivola ancora un attimo e si ferma
    public void Release()
    {
        Held = false; var v = new Vector(); if (trail.Count > 1) { var a = trail.Peek(); KeyValuePair<double, Point> b = a; foreach (var x in trail) b = x; if (b.Key > a.Key) v = (b.Value - a.Value) / (b.Key - a.Key); }
        if (!Big && v.Y < -1100 && Math.Abs(v.Y) > Math.Abs(v.X) * .8 || own.Where().Y < 34 && Math.Abs(own.Where().X - own.Middle) < 150) { Return(95); return; }
        var size = own.Floor; double x1 = Body.X.Target + v.X * .07, y1 = Body.Y.Target + v.Y * .07;
        if (Big) { Body.Go(Math.Max(60, Math.Min(size.Width - 60, x1)), Math.Max(Body.H.Target + 8, Math.Min(size.Height - 90 + Body.H.Target, y1)), 190, 24); return; } // la sua testata resta sempre a portata
        Body.Go(Math.Max(40, Math.Min(size.Width - 40, x1)), Math.Max(Math.Min(Body.H.Target + 8, 60), Math.Min(size.Height - 30, y1)), 190, 24);
    }
    public void Return(double k = 80) { if (Home || Dead) return; Held = false; Home = true; Body.Show = 0; homeK = k; leave = clock; if (Left.On) { leave += .15; join.Target = 34; foreach (var p in new[] { Left, Right }) { p.Show = 0; p.Size(36, 36, 18); } } else Leave(); own.Flow(); }
    double homeK, leave; // i pulsanti rientrano prima nel corpo, poi si parte
    void Leave() { leave = 0; foreach (var p in new[] { Left, Right }) if (p.On) { p.On = false; Put(p, null, 0, 0); } Body.Size(36, 36, 18); Body.Go(own.Middle, 8, homeK, 15); }

    public bool Step(double dt)
    {
        clock += dt; if (Held) { if (own.Pressed) Follow(own.Where()); else Release(); }
        if (Each != null) Each(this);
        if (Home)
        {
            if (leave > 0 && clock >= leave) Leave();
            foreach (var p in new[] { Left, Right }) if (p.On) { p.Ink = Math.Max(0, p.Ink - dt / .08); double side = Math.Max(-1, Math.Min(1, (p.X.X - Body.X.X) / 60)) * Math.Max(0, Body.W.X - 22); p.Go(Body.X.X + side, Body.Y.X, 700, 46); if (Math.Abs(p.Y.X - Body.Y.X) < 7) { p.On = false; Put(p, null, 0, 0); } }
        }
        bool go = Held || Awake; double gap = Body.Y.X - Body.H.X - own.NotchBottom, near = Math.Abs(Body.X.X - own.Middle); // il collo di liquido segue la distanza dalla notch
        neck.Target = Big ? Left.On ? 30 : (Home && near - Body.W.X - own.NotchHalf < 15 && gap < 15 ? 44 : .5) : near < own.NotchHalf + 30 && gap < 17 ? 40 : .5;
        foreach (var p in all) if (p.On) go |= p.Step(dt);
        var run = finger - lamp; if (run.Length > .3) { lamp += run * (1 - Math.Exp(-dt * 20)); go = true; } else lamp = finger;
        go |= NotchWindow.Settle(neck, dt, 300, 34) | NotchWindow.Settle(join, dt, 300, 34) | NotchWindow.Settle(glow, dt, 260, 30) | spread.Step(dt, 170, 24) | NotchWindow.Settle(dent, dt, 380, 30);
        if (texW > 0 && glassIn < 1) { glassIn = Math.Min(1, glassIn + dt / .16); go = true; }
        if (Home && Body.Y.X < Math.Max(18, own.NotchBottom - 8)) { Dead = true; if (lens != null) { lens.Stop(); lens.Idle = 60; } return false; }
        return go || Home;
    }
    // Per le prove: se il vetro c'e' e quanto e' chiaro lo sfondo che ha letto
    public string State()
    {
        if (look == null) return "senza vetro"; if (clear == null) return "nessuno sfondo letto, letture " + lens.Reads; var d = new byte[clear.PixelWidth * clear.PixelHeight * 4]; clear.CopyPixels(d, clear.PixelWidth * 4, 0); long n = 0; for (int i = 0; i < d.Length; i += 4) n += d[i] + d[i + 1] + d[i + 2]; return "luce " + n / (d.Length / 4 * 3) + ", vetro " + glassIn.ToString("0.0") + ", letture " + lens.Reads + ", cambi " + lens.Changes;
    }
    public void Dry() { if (look == null) return; pane.Effect = null; look.Let(); clear = soft = null; }
    public Lente Lens { get { return lens; } }
    public void Finger(Point p) { if (p == finger || under == null || glow.Target == 0) return; finger = p; own.Flow(); }

    public bool Contains(Point p)
    {
        foreach (var q in all) { if (!q.On) continue; double w, h; q.Box(Stretch, out w, out h); if (Math.Abs(p.X - q.X.X) <= w && Math.Abs(p.Y - q.Y.X) <= h) return true; }
        return false;
    }

    // ---------- Disegnarla ----------

    public void LensReady() { if (asked || Dead) return; asked = true; own.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(Arrived)); }
    void Arrived()
    {
        asked = false; if (Dead) return; var was = clear; lens.Take(ref clear, ref soft); if (clear == null) return;
        if (clear != was) { look.Vivo = new ImageBrush(clear) { Stretch = System.Windows.Media.Stretch.Fill }; look.Nebbia = new ImageBrush(soft) { Stretch = System.Windows.Media.Stretch.Fill }; }
        bool first = texW == 0; texW = clear.PixelWidth; texH = clear.PixelHeight; if (first) own.Flow(); else Draw();
    }

    double wl, wr, wt, wb;
    static double Up(double v) { return Math.Ceiling(v / 32) * 32; }
    public void Draw()
    {
        double k = own.Scale; var size = own.Floor; double l = 64, r = 64, t = 64, b = 64, bx = Body.X.X, by = Body.Y.X;
        foreach (var p in all) if (p.On)
        {
            double w = Math.Max(p.W.X, p.W.Target) * 1.1 + 44, h = Math.Max(p.H.X, p.H.Target) * 1.1 + 44; double dx = p.X.X - bx, dy = p.Y.X - by;
            l = Math.Max(l, w - dx); r = Math.Max(r, w + dx); t = Math.Max(t, h - dy); b = Math.Max(b, h + dy);
        }
        // Il pezzo di schermo letto cresce e basta: cambiarlo a ogni passo farebbe lampeggiare il vetro
        l = wl = Math.Max(wl, Up(l)); r = wr = Math.Max(wr, Up(r)); t = wt = Math.Max(wt, Up(t)); b = wb = Math.Max(wb, Up(b));
        // Il pezzetto di schermo che serve, sempre a pixel interi
        int px = (int)Math.Round((bx - l) * k), py = (int)Math.Round((by - t) * k), pw = (int)Math.Round((l + r) * k), ph = (int)Math.Round((t + b) * k);
        if (look != null)
        {
            int sw = (int)Math.Round(size.Width * k), sh = (int)Math.Round(size.Height * k), lw = Math.Min(pw, sw), lh = Math.Min(ph, sh), lx = Math.Max(0, Math.Min(sw - lw, px)), ly = Math.Max(0, Math.Min(sh - lh, py));
            if (lw != area.Width || lh != area.Height) { area = new Int32Rect(lx, ly, lw, lh); lens.Start(area); } else if (lx != area.X || ly != area.Y) { area = new Int32Rect(lx, ly, lw, lh); lens.Aim(lx, ly); }
            pane.Width = pw / k; pane.Height = ph / k; Canvas.SetLeft(pane, px / k); Canvas.SetTop(pane, py / k);
        }
        double ox = (px + pw / 2.0) / k, oy = py / k; int n = 0; var num = new double[3, 5];
        foreach (var p in all)
        {
            double w = 1, h = 1; if (p.On) p.Box(Stretch, out w, out h); double rad = Math.Min(p.R.X, Math.Min(w, h));
            num[n, 0] = p.On ? p.X.X - ox : 0; num[n, 1] = p.On ? p.Y.X - oy : -900; num[n, 2] = w; num[n, 3] = h; num[n, 4] = Math.Max(1, rad); n++;
            p.Dark.Visibility = p.On && look == null ? Visibility.Visible : Visibility.Collapsed;
            if (!p.On) continue;
            if (look == null) { p.Dark.Width = 2 * w; p.Dark.Height = 2 * h; p.Dark.CornerRadius = new CornerRadius(rad); Canvas.SetLeft(p.Dark, p.X.X - w); Canvas.SetTop(p.Dark, p.Y.X - h); }
            if (p.Face == null) continue;
            double fw = p.Fit ? 2 * w - 14 : p.FaceW, fh = p.Fit ? 2 * h - 14 : p.FaceH; if (p.Fit) { p.Face.Width = Math.Max(1, fw); p.Face.Height = Math.Max(1, fh); }
            p.Face.Opacity = p.Fit ? NotchWindow.Ease_(24, 62, w) : p.Show * NotchWindow.Ease_(.5, .9, Math.Min(w / Math.Max(1, p.W.Target), h / Math.Max(1, p.H.Target))) * (p.W.Target < 30 ? 0 : 1);
            p.Face.Visibility = p.Face.Opacity > .01 ? Visibility.Visible : Visibility.Hidden;
            double fx = p.X.X - (p.Corner ? w : fw / 2), fy = p.Y.X - (p.Corner ? h : fh / 2); if (!p.Fit) { fx = Math.Round(fx * k) / k; fy = Math.Round(fy * k) / k; } Canvas.SetLeft(p.Face, fx); Canvas.SetTop(p.Face, fy);
            double inset = p.Fit ? 7 : 0; p.Face.Clip = new RectangleGeometry(new Rect(p.X.X - w + inset - fx, p.Y.X - h + inset - fy, Math.Max(0, 2 * (w - inset)), Math.Max(0, 2 * (h - inset))), Math.Max(3, rad - inset), Math.Max(3, rad - inset));
        }
        if (look == null) return;
        look.Set(0, pw / k, ph / k, 1 / k, Body.W.X > 24 ? 1 : .5);
        double H = own.NotchBottom; look.Set(1, own.NotchHalf, H - oy, own.NotchRound, own.NotchFlare); look.Set(11, Big && neck.X < 1.5 ? -9000 : own.Middle - ox, Shade, -oy, Veil); // staccata del tutto, la finestra non disegna piu' l'ombra della notch
        look.Set(2, num[0, 0], num[0, 1], num[0, 2], num[0, 3]); look.Set(3, num[1, 0], num[1, 1], num[1, 2], num[1, 3]); look.Set(5, num[2, 0], num[2, 1], num[2, 2], num[2, 3]); look.Set(12, num[0, 4], num[1, 4], num[2, 4], 0);
        look.Set(13, 0, 0, Big ? 1 : 0, 0); look.Set(4, 0, 0, Math.Max(.5, Math.Max(neck.X, join.X)), glassIn);
        if (texW > 0) look.Set(10, (double)pw / texW, (double)ph / texH, (double)(px - lens.AtX) / texW, (double)(py - lens.AtY) / texH); else look.Set(10, 1, 1, 0, 0);
        look.Set(6, lamp.X - ox, lamp.Y - oy, Math.Max(0, glow.X), Math.Max(10, spread.X)); look.Set(7, 1, 0, 0, Math.Max(-1, dent.X));
        int u = under == null ? -1 : Array.IndexOf(all, under); if (u > 0) look.Set(9, num[u, 0], num[u, 2], num[u, 1], num[u, 3]); else look.Set(9, 0, 1, -900, 1);
        look.Set(8, 0, Left.Ink, Right.Ink, Big ? 0 : NotchWindow.Ease_(.3, .9, Left.On ? Left.W.X / Math.Max(1, Left.FaceW / 2) : 0));
    }
}

partial class NotchWindow
{
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    Window stage; Canvas floor; IntPtr stageHwnd; bool flowing, solid; TimeSpan lastFlow; readonly List<Goccia> gocce = new List<Goccia>(); readonly Stack<Lente> lenses = new Stack<Lente>();
    readonly DispatcherTimer eye = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) }; Func<Point> where; Func<bool> pressed; // where, pressed: le prove ci mettono un mouse finto
    Goccia keyed; PixelShader shared;

    public double Scale { get { return PxPerDip; } }
    public Size Floor { get { return new Size(floor.Width, floor.Height); } }
    public double Middle { get { return Left + HostW / 2; } }
    public double NotchBottom { get { return Math.Max(0, h.X) + Sky; } }
    public double NotchHalf { get { return Math.Max(1, (w.X - 2 * Math.Min(top.X, h.X / 2)) / 2); } }
    public double NotchRound { get { return Math.Max(1, Math.Min(bottom.X, h.X / 1.35) * 1.12); } }
    public double NotchFlare { get { return Math.Max(.5, Math.Min(top.X, h.X / 2)); } }
    public Point Where() { if (where != null) return where(); Native.POINT p; Native.GetCursorPos(out p); double k = PxPerDip; return new Point(p.X / k, p.Y / k); }
    public bool Pressed { get { return pressed != null ? pressed() : (GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) != 0; } }

    void BuildStage()
    {
        if (stage != null) return; double k = PxPerDip; var s = Grab.Screen;
        floor = new Canvas { Width = s.Width / k, Height = s.Height / k };
        stage = Glass(new Rect(0, 0, s.Width / k, s.Height / k)); stage.IsHitTestVisible = true; stage.Title = Lang.T("Droplet: gocce", "Droplet: drops"); stage.Content = floor; stage.UseLayoutRounding = true;
        stage.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); stage.Foreground = Brushes.White; TextOptions.SetTextRenderingMode(stage, TextRenderingMode.Grayscale);
        stage.Deactivated += delegate { var g = keyed; if (g == null) return; keyed = null; if (testDir != null) { string app, id; Front.Describe(Native.GetForegroundWindow(), out app, out id); Trace_("persa la tastiera, ora davanti: " + app + " " + ClassOf(Native.GetForegroundWindow())); } if (keyLost != null) keyLost(); };
        stage.Show(); stageHwnd = new WindowInteropHelper(stage).Handle; Native.SetWindowLong(stageHwnd, -20, Native.GetWindowLong(stageHwnd, -20) | 0x08000000 | 0x80 | 0x20);
        eye.Tick += delegate { Eye(); };
    }
    Action keyLost; static readonly Action Nobody = delegate { };
    // Un programma che sta anche lui sempre in primo piano puo' passarle davanti quando lo si clicca
    void Raise() { SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); SetWindowPos(stageHwnd, hwnd, 0, 0, 0, 0, 0x13); }

    Lente OneLens(Action ready) { foreach (var l in lenses) { lenses.Pop(); l.Ready = ready; return l; } return new Lente(ready, stageHwnd, hwnd); }

    // Nasce dentro la notch. Chi la chiama le dice dove andare
    Goccia Born(Action gone)
    {
        BuildStage(); double k = PxPerDip; var s = Grab.Screen; if (Math.Abs(floor.Width - s.Width / k) > 1 || Math.Abs(floor.Height - s.Height / k) > 1) { stage.Width = floor.Width = s.Width / k; stage.Height = floor.Height = s.Height / k; }
        VetroEffect look = null; Lente lens = null; Goccia g = null;
        if (GlassAllowed() && !glassBlocked)
        {
            lens = OneLens(delegate { if (g != null) g.LensReady(); });
            if (lens.Failed) lens = null;
            else { if (shared == null) { shared = new PixelShader(); using (var f = typeof(NotchWindow).Assembly.GetManifestResourceStream("GlassEffect.ps")) shared.SetStreamSource(f); } look = new VetroEffect(shared); }
        }
        g = new Goccia(this, look, lens) { Gone = gone }; gocce.Add(g); floor.Children.Add(g.Layer);
        g.Body.Born(Middle, Math.Max(8, NotchBottom - 20), 17); g.Body.Size(40, 40, 20);
        if (stage.Visibility != Visibility.Visible) stage.Visibility = Visibility.Visible;
        Raise(); HideFromCapture(); eye.Start(); Flow(); return g;
    }

    public void Flow() { if (flowing || gocce.Count == 0) return; flowing = true; lastFlow = TimeSpan.Zero; CompositionTarget.Rendering += Flows; }
    void Flows(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == lastFlow) return;
        double dt = lastFlow == TimeSpan.Zero ? 1.0 / 60 : Math.Min(.033, (now - lastFlow).TotalSeconds); lastFlow = now; flowed++;
        if (StepDrops(dt)) return;
        CompositionTarget.Rendering -= Flows; flowing = false;
    }
    int flowed;
    bool StepDrops(double dt)
    {
        bool go = false;
        foreach (var g in gocce.ToArray())
        {
            if (!g.Dead) go |= g.Step(dt);
            if (!g.Dead) { g.Draw(); continue; }
            // Rientrata: la notch la beve con un piccolo sussulto
            gocce.Remove(g); floor.Children.Remove(g.Layer); g.Dry(); if (g.Lens != null) { g.Lens.Ready = Nobody; lenses.Push(g.Lens); } if (keyed == g) keyed = null;
            if (h.X > 20 && !open) { w.V += 190; h.V += 90; Wake(); } if (g.Gone != null) g.Gone();
        }
        KeepStage();
        return go && gocce.Count > 0;
    }

    // Il foglio si lascia attraversare dal mouse finche' sotto non c'e' davvero una goccia: nemmeno l'ombra ruba un clic
    void Eye()
    {
        var p = Where(); Goccia on = null; for (int i = gocce.Count - 1; i >= 0 && on == null; i--) if (!gocce[i].Home && (gocce[i].Held || gocce[i].Contains(p))) on = gocce[i];
        Solid(on != null); foreach (var g in gocce) { bool over = g == on; if (over != g.Over) { g.Over = over; if (g.Hover != null) g.Hover(over); } if (over) g.Finger(p); }
    }
    void Solid(bool on)
    {
        if (on == solid || stageHwnd == IntPtr.Zero) return; solid = on; int x = Native.GetWindowLong(stageHwnd, -20); Native.SetWindowLong(stageHwnd, -20, on ? x & ~0x20 : x | 0x20);
    }

    // Una goccia con la tastiera: Invio ed Esc valgono per lei, e se si clicca altrove lo si viene a sapere
    void GiveKeys(Goccia g, UIElement field, Action lost)
    {
        if (!Live) { keyed = g; keyLost = lost; return; }
        keyLost = lost; Native.SetWindowLong(stageHwnd, -20, Native.GetWindowLong(stageHwnd, -20) & ~0x08000000);
        stage.Activate(); SetForegroundWindow(stageHwnd); field.Focus(); Keyboard.Focus(field); keyed = g;
    }
    void TakeKeysBack(IntPtr to)
    {
        keyed = null; if (!Live) return;
        Native.SetWindowLong(stageHwnd, -20, Native.GetWindowLong(stageHwnd, -20) | 0x08000000); if (to != IntPtr.Zero) SetForegroundWindow(to);
    }

    // La crocetta tonda: compare solo passandoci sopra
    Border Cross(Action click)
    {
        var x = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)), Opacity = 0, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        x.Child = new Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        x.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; x.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); }; return x;
    }
}
