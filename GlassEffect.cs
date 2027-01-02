// Il vetro: quando la notch si allunga, in basso il nero si scioglie in quello che c'e' dietro.
// Lo sfondo si legge da un thread a parte e solo finche' serve; tutto il resto lo fa la scheda video in una passata (GlassEffect.hlsl).
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;

// Legge lo schermo sotto la notch con la lente di Windows: a differenza di una foto puo' saltare la nostra finestra,
// che cosi' resta visibile negli screenshot e nelle registrazioni degli altri programmi
sealed class Lente
{
    [StructLayout(LayoutKind.Sequential)] struct Head { public int W, H; public Guid Format; public int Stride, Offset; public IntPtr Size; }
    delegate int Scaled(IntPtr h, IntPtr src, Head s, IntPtr dst, Head d, Native.RECT a, Native.RECT b, IntPtr dirty);
    [DllImport("magnification.dll")] static extern bool MagInitialize(); [DllImport("magnification.dll")] static extern bool MagUninitialize(); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("magnification.dll")] static extern bool MagSetImageScalingCallback(IntPtr h, Scaled f);
    [DllImport("magnification.dll")] static extern bool MagSetWindowSource(IntPtr h, Native.RECT r);
    [DllImport("magnification.dll")] static extern bool MagSetWindowFilterList(IntPtr h, int mode, int n, IntPtr[] list);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string c, string n, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int cx, int cy, bool paint);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

    const int Fast = 12, Slow = 60, Small = 4; // ms tra una lettura e l'altra se dietro qualcosa si muove, o se e' tutto fermo
    public volatile Action Ready; readonly IntPtr[] skip; readonly object gate = new object();
    Dispatcher own; DispatcherTimer beat; IntPtr box, lens; bool working, got, have, blank; int still;
    int x, y, w, h, bw, bh; byte[] now, last, fog, back;
    public volatile int Idle = Slow; public volatile bool Failed; public int Reads, Changes; public double Cost; // per le prove

    public Lente(Action ready, params IntPtr[] skip)
    {
        this.skip = skip; Ready = ready;
        // Windows accetta la lente da un solo thread per programma: tutte le lenti, della notch e delle gocce, vivono su quello
        lock (once) if (reader == null)
        {
            using (var up = new System.Threading.ManualResetEvent(false))
            {
                var t = new System.Threading.Thread(delegate() { reader = Dispatcher.CurrentDispatcher; try { begun = MagInitialize(); } catch { } up.Set(); Dispatcher.Run(); }) { IsBackground = true, Name = "Lente", Priority = System.Threading.ThreadPriority.BelowNormal };
                t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); up.WaitOne();
            }
        }
        own = reader; own.Invoke(new Action(Build));
    }
    static readonly object once = new object(); static bool begun; static Dispatcher reader; static Lente turn; static Scaled keep; // turn: di chi e' la lettura in corso
    void Build()
    {
        try
        {
            var me = GetModuleHandle(null); if (keep == null) keep = delegate(IntPtr hw, IntPtr src, Head a, IntPtr dst, Head d, Native.RECT x1, Native.RECT x2, IntPtr dirty) { return turn == null ? 1 : turn.Got(hw, src, a, dst, d, x1, x2, dirty); };
            if (begun)
            {
                box = CreateWindowEx(0x080800A0, "Static", "", unchecked((int)0x80000000), 0, 0, 64, 64, IntPtr.Zero, IntPtr.Zero, me, IntPtr.Zero); // mai mostrata
                lens = CreateWindowEx(0, "Magnifier", "", 0x50000000, 0, 0, 64, 64, box, IntPtr.Zero, me, IntPtr.Zero);
            }
            Failed = lens == IntPtr.Zero || !MagSetImageScalingCallback(lens, keep) || !MagSetWindowFilterList(lens, 0, skip.Length, skip);
        }
        catch { Failed = true; }
        if (beat != null) return; beat = new DispatcherTimer(DispatcherPriority.Normal, own) { Interval = TimeSpan.FromMilliseconds(Fast) }; beat.Tick += delegate { Look(); };
    }

    // Dopo una sospensione o un riavvio della scheda video la lente puo' smettere di rispondere, in silenzio: la si rifa' da capo
    int deaf, tries; DateTime remade; public int Remade;
    void Remake()
    {
        if ((DateTime.UtcNow - remade).TotalMilliseconds < Math.Min(8000, 250 * (tries + 1))) return; remade = DateTime.UtcNow; tries++; Remade++; deaf = 0;
        if (box != IntPtr.Zero) DestroyWindow(box); box = lens = IntPtr.Zero; if (tries % 3 == 0) try { MagUninitialize(); begun = MagInitialize(); } catch { }
        Build(); Failed = false; if (lens == IntPtr.Zero) return; if (w > 0) { MoveWindow(box, 0, 0, w, h, false); MoveWindow(lens, 0, 0, w, h, false); } blank = true; got = false;
    }
    public void Break() { own.Invoke(new Action(delegate { DestroyWindow(lens); })); } // nelle prove: come se si fosse rotta

    public void Start(Int32Rect a)
    {
        moved = false; // uno spostamento chiesto da chi la usava prima non vale piu'
        if (Failed) own.BeginInvoke(new Action(Remake));
        own.BeginInvoke(new Action(delegate
        {
            if (a.Width != w || a.Height != h)
            {
                lock (gate) { w = a.Width; h = a.Height; bw = (w + Small - 1) / Small; bh = (h + Small - 1) / Small; now = new byte[w * h * 4]; last = new byte[w * h * 4]; fog = new byte[bw * bh * 4]; back = new byte[bw * bh * 4]; got = have = false; }
                MoveWindow(box, 0, 0, w, h, false); MoveWindow(lens, 0, 0, w, h, false); blank = true;
            }
            x = a.X; y = a.Y; working = true; still = 0; got = false; beat.Interval = TimeSpan.FromMilliseconds(Fast); Look(); beat.Start();
        }));
    }
    // Una goccia si sposta: stessa misura, altro posto. Il prossimo giro legge li'
    public void Aim(int nx, int ny) { nextX = nx; nextY = ny; moved = true; }
    volatile int nextX, nextY; volatile bool moved; int lastX, lastY; public int AtX, AtY; // AtX, AtY: da dove viene l'ultimo sfondo preso
    public void Stop() { own.BeginInvoke(new Action(delegate { working = false; beat.Stop(); })); }

    void Look()
    {
        if (!working) return; if (moved) { moved = false; if (x != nextX || y != nextY) { x = nextX; y = nextY; still = 0; got = false; } }
        var t = System.Diagnostics.Stopwatch.StartNew(); fresh = false;
        turn = this; MagSetWindowSource(lens, new Native.RECT { Left = x, Top = y, Right = x + w, Bottom = y + h });
        Reads++; if (fresh) deaf = tries = 0; else if (++deaf > 12) { Remake(); return; }
        if (blank) { blank = false; return; } // la prima lettura dopo un cambio di misura puo' essere nera
        if (fresh && (!got || !Same(now, last)))
        {
            Changes++; still = 0;
            lock (gate) { Blur(); var z = last; last = now; now = z; lastX = x; lastY = y; got = true; have = true; }
            Ready();
        }
        else still++;
        Cost += t.Elapsed.TotalMilliseconds;
        var pace = TimeSpan.FromMilliseconds(still > 12 ? Idle : Fast); if (beat.Interval != pace) beat.Interval = pace;
    }
    bool fresh;
    int Got(IntPtr hw, IntPtr src, Head s, IntPtr dst, Head d, Native.RECT a, Native.RECT b, IntPtr dirty)
    {
        int cw = Math.Min(w, s.W) * 4, ch = Math.Min(h, s.H);
        for (int i = 0; i < ch; i++) Marshal.Copy(new IntPtr(src.ToInt64() + s.Offset + (long)i * s.Stride), now, i * w * 4, cw);
        fresh = true; return 1;
    }
    [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(byte[] a, byte[] b, UIntPtr n);
    static bool Same(byte[] a, byte[] b) { return memcmp(a, b, (UIntPtr)(uint)a.Length) == 0; }

    // Un quarto di grandezza e tre passate di media: una sfocatura morbida che costa quasi nulla
    void Blur()
    {
        for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int v = j * Small; v < Math.Min(h, (j + 1) * Small); v++) { int o = (v * w + i * Small) * 4; for (int u = i * Small; u < Math.Min(w, (i + 1) * Small); u++, o += 4) { b += now[o]; g += now[o + 1]; r += now[o + 2]; n++; } }
            int q = (j * bw + i) * 4; fog[q] = (byte)(b / n); fog[q + 1] = (byte)(g / n); fog[q + 2] = (byte)(r / n); fog[q + 3] = 255;
        }
        for (int k = 0; k < 3; k++) { Mean(fog, back, bw, bh, 4, bw * 4); Mean(back, fog, bh, bw, bw * 4, 4); }
    }
    static void Mean(byte[] from, byte[] to, int n, int lines, int step, int line)
    {
        const int R = 3, N = 2 * R + 1;
        for (int l = 0; l < lines; l++) for (int c = 0; c < 4; c++)
        {
            int o = l * line + c, end = o + (n - 1) * step, sum = from[o] * (R + 1);
            for (int i = 1; i <= R; i++) sum += from[Math.Min(end, o + i * step)];
            for (int i = 0; i < n; i++) { to[o + i * step] = (byte)((sum + N / 2) / N); sum += from[Math.Min(end, o + (i + R + 1) * step)] - from[Math.Max(o, o + (i - R) * step)]; }
        }
    }
    // Dal thread della finestra
    public void Take(ref WriteableBitmap clear, ref WriteableBitmap soft)
    {
        lock (gate)
        {
            if (!have) return; AtX = lastX; AtY = lastY;
            if (clear == null || clear.PixelWidth != w || clear.PixelHeight != h) { clear = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null); soft = new WriteableBitmap(bw, bh, 96, 96, PixelFormats.Bgr32, null); }
            clear.WritePixels(new Int32Rect(0, 0, w, h), last, w * 4, 0); soft.WritePixels(new Int32Rect(0, 0, bw, bh), fog, bw * 4, 0);
        }
    }
}

sealed class VetroEffect : ShaderEffect
{
    public static readonly DependencyProperty VivoProperty = RegisterPixelShaderSamplerProperty("Vivo", typeof(VetroEffect), 0, SamplingMode.Bilinear), NebbiaProperty = RegisterPixelShaderSamplerProperty("Nebbia", typeof(VetroEffect), 1, SamplingMode.Bilinear);
    static DependencyProperty C(string n, int i) { return DependencyProperty.Register(n, typeof(Point4D), typeof(VetroEffect), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i))); }
    public static readonly DependencyProperty[] Numbers = { C("Area", 0), C("Forma", 1), C("GocciaA", 2), C("GocciaB", 3), C("Luce", 4), C("GocciaC", 5), C("Tocco", 6), C("Colore", 7), C("Tinta", 8), C("Sotto", 9), C("Lastra", 10), C("Posto", 11), C("Raggi", 12), C("Volo", 13) };
    public VetroEffect(PixelShader s) { PixelShader = s; UpdateShaderValue(VivoProperty); UpdateShaderValue(NebbiaProperty); foreach (var n in Numbers) UpdateShaderValue(n); }
    // Il programma e' condiviso e si ricorderebbe per sempre di chi lo usa: finito, lo si lascia
    public void Let() { PixelShader = null; ClearValue(VivoProperty); ClearValue(NebbiaProperty); }
    public Brush Vivo { set { SetValue(VivoProperty, value); } }
    public Brush Nebbia { set { SetValue(NebbiaProperty, value); } }
    public void Set(int i, double a, double b, double c, double d) { SetValue(Numbers[i], new Point4D(a, b, c, d)); }
}

partial class NotchWindow
{
    const double TallH = 474, GlassW = 588; // la finestra quando si scrive: c'e' posto per le gocce sotto
    Rectangle glass; VetroEffect glassy; Lente lente; WriteableBitmap clear, soft; bool glassOn, glassReady, glassAsked, glassBlocked; double glassIn; int glassH;
    readonly Spring drip = new Spring(0), wide = new Spring(0); StackPanel dripping; // i pulsanti che si staccano sotto

    // Chi ha spento la trasparenza in Windows, o ha una scheda video troppo vecchia, tiene la notch nera
    static bool GlassAllowed()
    {
        if (!RenderCapability.IsPixelShaderVersionSupported(3, 0) || RenderCapability.Tier >> 16 < 2) return false;
        try { var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1); return !(v is int) || (int)v != 0; } catch { return true; }
    }
    void BuildGlass()
    {
        glass = F<Rectangle>("Glass"); glass.Width = GlassW;
        foreach (var n in new[] { "PassEnd", "PlanEnd", "PassJobs", "ChatSetup", "TourEnd", "KeyEnd" }) { var p = F<StackPanel>(n); p.Visibility = Visibility.Collapsed; foreach (Button b in p.Children) Feel(b); }
    }

    // Il tocco: sotto il mouse la goccia si gonfia appena, premuta si schiaccia e torna su con un rimbalzo. Una luce segue il dito
    readonly System.Collections.Generic.Dictionary<Button, Spring> feel = new System.Collections.Generic.Dictionary<Button, Spring>();
    readonly Spring glow = new Spring(0), spread = new Spring(46), dent = new Spring(0); Point finger, lamp; Button under; // lamp: la luce, che insegue il mouse con un filo di ritardo
    readonly System.Collections.Generic.Dictionary<Button, double> ink = new System.Collections.Generic.Dictionary<Button, double>();
    void Feel(Button b)
    {
        feel[b] = new Spring(0); ink[b] = 0; b.RenderTransformOrigin = new Point(.5, .5); b.RenderTransform = new MatrixTransform();
        b.MouseEnter += delegate(object s, System.Windows.Input.MouseEventArgs e) { Touch(b, 1, e.GetPosition(host)); };
        b.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e) { finger = e.GetPosition(host); Wake(); };
        b.MouseLeave += delegate { Touch(b, 0, finger); };
        b.PreviewMouseLeftButtonDown += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { Touch(b, 2, e.GetPosition(host)); };
        b.PreviewMouseLeftButtonUp += delegate(object s, System.Windows.Input.MouseButtonEventArgs e) { Touch(b, b.IsMouseOver ? 1 : 0, e.GetPosition(host)); };
    }
    void Touch(Button b, int how, Point at) // 0 via, 1 sopra, 2 premuto
    {
        var f = feel[b]; f.Target = how == 2 ? -1 : how == 1 ? .35 : 0; if (how == 2) { f.V -= 7; glow.V += 1; dent.V += 10; } // anche un clic velocissimo si sente
        if (how == 0 && under != b) { Wake(); return; } // si e' gia' sul pulsante accanto
        glow.Target = how == 2 ? .25 : how == 1 ? .15 : 0; spread.Target = how == 2 ? 74 : 44; dent.Target = how == 2 ? 1.3 : how == 1 ? .3 : 0; if (how > 0) { finger = at; if (glow.X < .03) lamp = at; under = b; } Wake();
    }
    bool StepTouch(double dt)
    {
        bool go = false; foreach (var f in feel.Values) go |= Settle(f, dt, 400, 29);
        var gap = finger - lamp; if (gap.Length > .3) { lamp += gap * (1 - Math.Exp(-dt * 20)); go = true; } else lamp = finger;
        foreach (var b in new System.Collections.Generic.List<Button>(feel.Keys)) { bool on; lit.TryGetValue(b, out on); double to = on ? 1 : 0, x = ink[b]; if (x == to) continue; ink[b] = to > x ? Math.Min(1, x + dt / .17) : Math.Max(0, x - dt / .17); go = true; }
        return go | Settle(glow, dt, 260, 30) | spread.Step(dt, 170, 24) | Settle(dent, dt, 380, 30);
    }
    // Da che parte del pulsante ci si appoggia: -1 a sinistra, 1 a destra
    double Lean { get { if (under == null || !under.IsVisible) return 0; double half = under.ActualWidth / 2, x = under.TranslatePoint(new Point(half, 0), host).X; return Math.Max(-1, Math.Min(1, (lamp.X - x) / (half * .8))); } }
    // Come Spring.Step, ma per valori piccoli: si ferma quando davvero non si vede piu'
    public static bool Settle(Spring s, double dt, double k, double c)
    {
        for (int i = 0; i < 4; i++) { s.V += (-k * (s.X - s.Target) - c * s.V) * dt / 4; s.X += s.V * dt / 4; }
        if (Math.Abs(s.X - s.Target) < .004 && Math.Abs(s.V) < .05) { s.X = s.Target; s.V = 0; return false; } return true;
    }
    bool bothLenses; // nelle prove delle gocce: accende anche il vetro della notch
    bool BeginGlass()
    {
        if (glassBlocked || testDir != null && part != "23" && !bothLenses || hwnd == IntPtr.Zero || !GlassAllowed()) return false;
        if (lente == null)
        {
            lente = new Lente(delegate { if (glassAsked) return; glassAsked = true; Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(GlassArrived)); }, hwnd);
            if (!lente.Failed)
            {
                var s = new PixelShader(); var own = testDir == null ? null : System.IO.Path.Combine(testDir, "GlassEffect.ps");
                using (var f = own != null && System.IO.File.Exists(own) ? System.IO.File.OpenRead(own) : typeof(NotchWindow).Assembly.GetManifestResourceStream("GlassEffect.ps")) s.SetStreamSource(f);
                glass.Effect = glassy = new VetroEffect(s);
            }
        }
        return glassy != null;
    }
    void GlassArrived()
    {
        glassAsked = false; if (!glassOn) return;
        var was = clear; lente.Take(ref clear, ref soft); if (clear == null) return;
        if (clear != was) { glassy.Vivo = Fixed(clear); glassy.Nebbia = Fixed(soft); }
        if (!glassReady && (int)Math.Round(host.Height * PxPerDip) == clear.PixelHeight) { glassReady = true; Retarget(); Wake(); }
    }
    // A riposo niente gira: si riparte solo se il vetro o le gocce devono cambiare
    bool GlassStill { get { return drip.X == 0 && dripping == null && !glassOn && !(open && h.Target > 64) && !touring && !(chatting && (plan != null || passResult != null)); } }
    static Brush Fixed(BitmapSource b) { return new ImageBrush(b) { Stretch = Stretch.Fill }; }
    void Wake() { if (animating) return; animating = true; lastFrame = TimeSpan.Zero; CompositionTarget.Rendering += Frame; }

    // Ad ogni passo dell'animazione. Dice se il vetro e' ancora in movimento
    bool StepGlass(double dt)
    {
        var now = Drops; bool want = open && (h.Target > 64 || now != null || dripping != null) && F<Grid>("Brand").Visibility != Visibility.Visible;
        if (want && !glassOn && BeginGlass()) { glassOn = true; glassReady = false; glassH = 0; }
        if (glassOn && (h.X <= 34 && !open)) { glassOn = glassReady = false; glassIn = 0; lente.Stop(); }
        if (glassOn && open && glassH != (int)host.Height)
        {
            glassH = (int)host.Height; double k = PxPerDip; var at = host.PointToScreen(new Point((HostW - GlassW) / 2, 0));
            lente.Start(new Int32Rect((int)Math.Round(at.X), (int)Math.Round(at.Y), (int)Math.Round(GlassW * k), (int)Math.Round(glassH * k)));
        }
        double to = glassReady && want && !(Parting && (Floats || glassIn == 0)) ? 1 : 0; // arriva sfumando, mai di colpo
        if (glassReady || glassIn > 0) glassIn = to > glassIn ? Math.Min(to, glassIn + dt / .16) : Math.Max(to, glassIn - dt / .2);

        drip.Target = now != null && (dripping == null || dripping == now) ? 1 : 0;
        if (now != null && dripping == null) { dripping = now; now.Visibility = Visibility.Visible; }
        if (dripping != null) { dripping.IsHitTestVisible = drip.Target == 1 && part != "23"; if (drip.Target == 0 && drip.X < .1) { dripping.Visibility = Visibility.Collapsed; dripping = null; drip.X = drip.V = wide.X = wide.V = wide.Target = 0; if (now != null) return true; } }
        // Prima cade tonda, appesa a un collo di liquido; quando il collo cede si allarga e diventa il pulsante
        bool falls = drip.Target == 1; wide.Target = falls && drip.X > .8 ? 1 : falls ? wide.Target : 0;
        bool moving = Settle(drip, dt, falls ? 210 : 300, falls ? 17.5 : 34) | Settle(wide, dt, falls ? 270 : 900, falls ? 24 : 60) | (dripping != null && !falls); // finche' non sono rientrate del tutto non ci si ferma
        return moving | StepTouch(dt) || glassIn != to && glassReady;
    }
    // Quali pulsanti servono adesso: uno alla volta, gli altri rientrano prima nella notch
    StackPanel Drops
    {
        get
        {
            if (touring && open) return F<StackPanel>("TourEnd");
            if (chatting && open && enteringKey) return checking ? null : F<StackPanel>("KeyEnd");
            if (!chatting || !open || choosing) return null;
            if (service == null) return F<StackPanel>("ChatSetup");
            if (passage != null) return passLang ? null : F<StackPanel>(passResult != null ? "PassEnd" : "PassJobs");
            return plan != null ? F<StackPanel>("PlanEnd") : null;
        }
    }
    public static double Ease_(double a, double b, double v) { v = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return v * v * (3 - 2 * v); }

    void DrawGlass(double W, double H, double t, double r)
    {
        bool on = glassOn && glassIn > 0 && H > 34; double e = drip.X, out_ = Ease_(.35, .9, wide.X);
        F<Grid>("Notch").Background = on ? Brushes.Transparent : Brushes.Black;
        glass.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        // Le gocce: nascono dentro la notch, scendono e si staccano
        var box = new double[3, 3]; int n = 0; double lx = 0, lw = 20, tallB = 40, cy = -500, hh = 20, lean = Lean; var tint = new double[3];
        if (dripping != null)
        {
            double all = -8, left = 0; foreach (Button b in dripping.Children) if (b.Visibility == Visibility.Visible) { all += b.Width + 8; tallB = b.Height; }
            cy = H + Sky - 26 + (36 + tallB / 2) * e; hh = 20 + (tallB / 2 - 20) * Math.Max(0, Math.Min(1, wide.X));
            foreach (Button b in dripping.Children)
            {
                if (b.Visibility != Visibility.Visible) continue;
                double full = b.Width / 2, hw = Math.Min(full + 3, 20 + (full - 20) * Math.Max(0, wide.X)), half = Math.Min(full, hw), p = feel[b].X, push = b == under && p < 0 ? -p * .5 * lean : 0, sx = 1 + .012 * p, sy = 1 + .028 * p; ((MatrixTransform)b.RenderTransform).Matrix = new Matrix(sx, 0, 0, sy, push, 0);
                b.Tag = on ? "vetro" : "nero"; // col vetro il colore lo mette il vetro; senza, il pulsante ha il suo nero
                b.Clip = new RectangleGeometry(new Rect(full - half, tallB / 2 - hh, 2 * half, 2 * hh), hh, hh); // mai piu' largo della goccia
                if (n < 3) { box[n, 0] = left + full - all / 2 + push; box[n, 1] = hw * sx; box[n, 2] = hh * sy; tint[n] = Ease_(0, 1, ink[b]); if (b == under) { lx = box[n, 0]; lw = box[n, 1]; } n++; } left += b.Width + 8;
            }
            dripping.Opacity = out_; Canvas.SetLeft(dripping, (HostW - all) / 2); Canvas.SetTop(dripping, cy - tallB / 2);
        }
        if (!on) return;
        double tall = clear.PixelHeight / PxPerDip; if (glass.Height != tall) glass.Height = tall; // segue lo sfondo che ha davvero, anche mentre la finestra cambia misura
        double much = glassIn * Ease_(60, 140, H) * (.82 + .18 * Ease_(150, 260, H)), from = H * (.42 - .14 * Ease_(150, 300, H)), pull = Math.Max(.5, 40 * Ease_(0, .25, e) * (1 - Ease_(.62, .98, e)));
        glassy.Set(0, GlassW, tall, 1 / PxPerDip, Math.Max(Math.Min(1, Math.Max(0, (H - 60) / 80)), .4 * Math.Min(1, Sky / Afloat)));
        bool air = Sky > 0; from += Sky;
        // Passando a una sezione si riattacca col vetro acceso: il lato alto scivola oltre il bordo, e angoli e raccordi cambiano un poco alla volta
        double still = open && !Floats ? Math.Min(1, Sky / Afloat) : 1, back = 1 - still, flat = Math.Max(1, r * 1.12), ear = air ? t * Ease_(0, 3.2, 3.2 - still * Afloat) * (still < 1 ? 1 : 0) : t;
        glassy.Set(13, air ? 1 : 0, Sky - 48 * back * back, 0, 0);
        glassy.Set(1, (W - 2 * t) / 2, H + Sky, air ? IslandRound(H) * still + flat * back : flat, Math.Max(.5, ear));
        for (int i = 0; i < 3; i++) { bool d = i < n && e > .01; glassy.Set(i == 2 ? 5 : 2 + i, d ? box[i, 0] : 0, d ? cy : -500, d ? box[i, 1] : 20, d ? box[i, 2] : 20); }
        glassy.Set(7, 0, 0, 0, Math.Max(-1, dent.X)); glassy.Set(8, tint[0], tint[1], tint[2], out_);
        glassy.Set(6, lamp.X - HostW / 2, lamp.Y, Math.Max(0, glow.X), Math.Max(10, spread.X));
        glassy.Set(9, lx, lw, cy, hh); glassy.Set(10, 1, 1, 0, 0); glassy.Set(11, 0, 0, air && ear < .6 ? -1000 : 0, 0); glassy.Set(12, n > 0 ? box[0, 2] : 20, n > 1 ? box[1, 2] : 20, n > 2 ? box[2, 2] : 20, 0);
        glassy.Set(4, much, from, pull, glassIn);
    }
}
