// Il bagliore dell'AI sul testo, dentro l'app dov'e' scritto: le lettere selezionate diventano luce e, quando arriva il testo nuovo, si trasformano in quello.
// La forma delle lettere si legge dallo schermo; il resto lo fa la scheda video in una passata (LetterGlow.hlsl).
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

// Le lettere trovate in un pezzo di schermo. Tutto in pixel veri, cosi' combaciano con quelle sotto
sealed class Letters
{
    public Int32Rect Area; public byte[] Sharp, Soft, Wide, Along, Sheet; public Color Paper, Ink; public bool Plain; // Plain: la pagina dietro e' di un colore solo, quindi si puo' coprire
    static int Gap(byte[] p, int o, int c) { return Math.Max(Math.Abs(p[o] - (c & 255)), Math.Max(Math.Abs(p[o + 1] - (c >> 8 & 255)), Math.Abs(p[o + 2] - (c >> 16 & 255)))); }
    // Lo spessore: la media dei tre colori, perche' Windows sfuma i bordi delle lettere un colore alla volta e il massimo le farebbe sembrare in grassetto
    static int Mid(byte[] p, int o, int c) { return (Math.Abs(p[o] - (c & 255)) + 2 * Math.Abs(p[o + 1] - (c >> 8 & 255)) + Math.Abs(p[o + 2] - (c >> 16 & 255))) / 4; }
    static int Most(Dictionary<int, int> n, out double share) { int best = 0xFFFFFF, top = 0, all = 0; foreach (var x in n) { all += x.Value; if (x.Value > top) { top = x.Value; best = x.Key; } } share = all == 0 ? 0 : top / (double)all; return best; }
    static void Add(Dictionary<int, int> n, byte[] p, int o) { int c = p[o] | p[o + 1] << 8 | p[o + 2] << 16, v; n.TryGetValue(c, out v); n[c] = v + 1; }
    static Color Of(int c) { return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
    static double Light(Color c) { return (.2126 * c.R + .7152 * c.G + .0722 * c.B) / 255; }

    public static Letters Read(byte[] p, Int32Rect at, List<Rect> lines, double k)
    {
        int w = at.Width, h = at.Height; var me = new Letters { Area = at, Sharp = new byte[w * h], Along = new byte[w * h], Sheet = new byte[w * h] }; var rows = new List<Int32Rect>(); double all = 0; Rect box = Rect.Empty;
        foreach (var r in lines) { int x0 = Math.Max(0, (int)Math.Floor(r.X) - at.X), y0 = Math.Max(0, (int)Math.Floor(r.Y) - at.Y), x1 = Math.Min(w, (int)Math.Ceiling(r.Right) - at.X), y1 = Math.Min(h, (int)Math.Ceiling(r.Bottom) - at.Y); if (x1 - x0 < 3 || y1 - y0 < 3) continue; rows.Add(new Int32Rect(x0, y0, x1 - x0, y1 - y0)); all += x1 - x0; box.Union(new Rect(x0, y0, x1 - x0, y1 - y0)); }
        if (rows.Count == 0) return null;
        // Il colore della pagina si guarda appena fuori dalle righe: dentro c'e' quello della selezione
        var ring = new Dictionary<int, int>(); double share; int near = (int)(5 * k), far = (int)(9 * k); foreach (var r in rows) for (int y = r.Y; y < r.Y + r.Height; y += 2) for (int d = near; d < far; d++) { if (r.X - d >= 0) Add(ring, p, (y * w + r.X - d) * 4); if (r.X + r.Width + d < w) Add(ring, p, (y * w + r.X + r.Width + d) * 4); }
        int paper = Most(ring, out share); me.Paper = Of(paper); me.Plain = share > .7;
        double soFar = 0; var inks = new Dictionary<int, int>(); int n = 0; var backs = new List<int>();
        foreach (var r in rows)
        {
            var inside = new Dictionary<int, int>(); for (int y = r.Y; y < r.Y + r.Height; y++) for (int x = r.X; x < r.X + r.Width; x++) Add(inside, p, (y * w + x) * 4);
            int back = Most(inside, out share); backs.Add(back); int farthest = 40; for (int y = r.Y; y < r.Y + r.Height; y++) for (int x = r.X; x < r.X + r.Width; x++) farthest = Math.Max(farthest, Mid(p, (y * w + x) * 4, back)); double full = farthest * .99;
            for (int y = r.Y; y < r.Y + r.Height; y++) for (int x = r.X; x < r.X + r.Width; x++)
            {
                int o = (y * w + x) * 4, d = Mid(p, o, back); if (paper != back) d = Math.Min(d, Mid(p, o, paper)); double v = d < 4 ? 0 : d / full; var b = (byte)(255 * Math.Min(1, v)); if (b > me.Sharp[y * w + x]) me.Sharp[y * w + x] = b; if (b > 245) Add(inks, p, o);
            }
        }
        // Quanto manca alla fine della lettura, riga dopo riga, anche nello spazio attorno
        for (int y = 0; y < h; y++)
        {
            int best = 0; double gap = 1e9, start = 0, run = 0; for (int i = 0; i < rows.Count; i++) { double d = Math.Abs(y - rows[i].Y - rows[i].Height / 2.0) - rows[i].Height / 2.0; if (d < gap) { gap = d; best = i; start = run; } run += rows[i].Width; }
            var r = rows[best]; for (int x = 0; x < w; x++) me.Along[y * w + x] = (byte)(255 * (start + Math.Max(0, Math.Min(r.Width, x - r.X))) / all);
        }
        // Si copre solo cio' che e' gia' del colore della pagina, o della selezione: il resto del documento non si tocca
        int pad = (int)(3 * k); if (me.Plain) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int o = (y * w + x) * 4; if (Gap(p, o, paper) < 7) me.Sheet[y * w + x] = 255; }
        if (me.Plain) for (int i = 0; i < rows.Count; i++) { var r = rows[i]; for (int y = Math.Max(0, r.Y - pad); y < Math.Min(h, r.Y + r.Height + pad); y++) for (int x = Math.Max(0, r.X - 4 * pad); x < Math.Min(w, r.X + r.Width + 4 * pad); x++) if (y >= r.Y && y < r.Y + r.Height && x >= r.X - 1 && x <= r.X + r.Width || Gap(p, (y * w + x) * 4, backs[i]) < 24) me.Sheet[y * w + x] = 255; }
        int ink = Most(inks, out share); me.Ink = Of(ink); if (Math.Abs(Light(me.Ink) - Light(me.Paper)) < .3) me.Ink = Light(me.Paper) > .5 ? Color.FromRgb(28, 30, 33) : Color.FromRgb(240, 240, 244); // selezionato era bianco su blu: non e' il suo vero colore
        me.Soft = Blur(me.Sharp, w, h, Math.Max(2, (int)Math.Round(2.6 * k)), 2.1); me.Wide = Blur(me.Sharp, w, h, Math.Max(3, (int)Math.Round(5.5 * k)), 2.6); foreach (var b in me.Sharp) n += b > 128 ? 1 : 0; return n < 8 ? null : me;
    }
    static byte[] Blur(byte[] a, int w, int h, int r, double gain)
    {
        var x = (byte[])a.Clone(); var y = new byte[a.Length]; for (int i = 0; i < 3; i++) { Mean(x, y, w, h, 1, w, r); Mean(y, x, h, w, w, 1, r); }
        for (int i = 0; i < x.Length; i++) x[i] = (byte)Math.Min(255, x[i] * gain); return x;
    }
    static void Mean(byte[] from, byte[] to, int n, int lines, int step, int line, int r)
    {
        int N = 2 * r + 1; for (int l = 0; l < lines; l++) { int o = l * line, sum = 0; for (int i = 0; i <= r && i < n; i++) sum += from[o + i * step]; for (int i = 0; i < n; i++) { to[o + i * step] = (byte)(sum / N); if (i + r + 1 < n) sum += from[o + (i + r + 1) * step]; if (i - r >= 0) sum -= from[o + (i - r) * step]; } }
    }
}

sealed class LetterEffect : ShaderEffect
{
    static DependencyProperty S(string n, int i) { return RegisterPixelShaderSamplerProperty(n, typeof(LetterEffect), i, SamplingMode.Bilinear); }
    static DependencyProperty C(string n, int i) { return DependencyProperty.Register(n, typeof(Point4D), typeof(LetterEffect), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i))); }
    static readonly DependencyProperty[] Maps = { S("Carta", 0), S("Prima", 1), S("Dopo", 2) }, Numbers = { C("Area", 0), C("Stato", 1), C("Foglio", 2), C("InchiostroA", 3), C("InchiostroB", 4), C("Onda", 5) };
    static PixelShader code;
    public LetterEffect() { if (code == null) { code = new PixelShader(); using (var f = typeof(NotchWindow).Assembly.GetManifestResourceStream("LetterGlow.ps")) code.SetStreamSource(f); } PixelShader = code; foreach (var m in Maps) UpdateShaderValue(m); foreach (var n in Numbers) UpdateShaderValue(n); }
    public void Let() { PixelShader = null; foreach (var m in Maps) ClearValue(m); } // il programma e' condiviso: finito, lo si lascia
    public void Map(int i, BitmapSource b) { SetValue(Maps[i], new ImageBrush(b) { Stretch = Stretch.Fill }); }
    public void Set(int i, double a, double b, double c, double d) { SetValue(Numbers[i], new Point4D(a, b, c, d)); }
    public void Set(int i, Color c, double d) { Set(i, c.R / 255.0, c.G / 255.0, c.B / 255.0, d); }
}

sealed class TextGlow
{
    public enum Phase { Work, Wait, Cover, Reveal, Leave }
    public readonly Rectangle Face = new Rectangle { IsHitTestVisible = false, Fill = Brushes.Black, Visibility = Visibility.Collapsed }; readonly LetterEffect look = new LetterEffect(); readonly double k;
    Letters was, next; bool running; TimeSpan last; double clock, lit, tint, shown, front = -1, crest = -.3, page = 1; public bool Hidden;
    public Phase Now { get; private set; } public Action Gone; public double Front { get { return front; } } public bool Seen { get { return was != null; } } public bool Plain { get { return was != null && was.Plain; } } public double Cost; public int Frames; // per le prove
    public TextGlow(double scale) { k = scale; Face.Effect = look; }

    public void Show(Letters l) { was = l; next = null; Build(); Run(true); }
    public void Turn(Letters l) { next = l; if (was == null) { Go(Phase.Leave); return; } Build(); Go(Phase.Reveal); }
    public void Go(Phase p) { if (Now == Phase.Leave) return; Now = p; if (p == Phase.Reveal) front = 0; Run(true); }
    public void Hide(bool on) { if (Hidden == on) return; Hidden = on; Run(true); }
    public void Stop() { Run(false); }
    public void Let() { Face.Effect = null; look.Let(); was = next = null; }
    void Run(bool on) { if (on == running) return; running = on; last = TimeSpan.Zero; if (on) CompositionTarget.Rendering += Tick; else CompositionTarget.Rendering -= Tick; }

    // Prima e dopo sullo stesso foglio: grande quanto basta a tenerli tutti e due
    void Build()
    {
        var a = was.Area; if (next != null) { var b = next.Area; int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y); a = new Int32Rect(x, y, Math.Max(a.X + a.Width, b.X + b.Width) - x, Math.Max(a.Y + a.Height, b.Y + b.Height) - y); }
        var old = new byte[a.Width * a.Height * 4]; var now = new byte[old.Length]; var sheet = new byte[old.Length]; Lay(was, a, old, sheet, 2); if (next != null) Lay(next, a, now, sheet, 1);
        look.Map(0, Bits(sheet, a)); look.Map(1, Bits(old, a)); look.Map(2, Bits(now, a)); var paper = next != null ? next.Paper : was.Paper; page = (.2126 * paper.R + .7152 * paper.G + .0722 * paper.B) / 255;
        look.Set(2, paper, was.Plain && (next == null || next.Plain) ? 1 : 0); look.Set(3, was.Ink, 1); look.Set(4, next != null ? next.Ink : was.Ink, next != null ? 1 : 0);
        Face.Width = a.Width / k; Face.Height = a.Height / k; Canvas.SetLeft(Face, a.X / k); Canvas.SetTop(Face, a.Y / k); size = a; Face.Visibility = Visibility.Visible; Draw();
    }
    Int32Rect size;
    static void Lay(Letters l, Int32Rect a, byte[] into, byte[] sheet, int side)
    {
        int dx = l.Area.X - a.X, dy = l.Area.Y - a.Y, w = l.Area.Width, h = l.Area.Height;
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++)
        {
            int ix = Math.Max(0, Math.Min(w - 1, x - dx)), iy = Math.Max(0, Math.Min(h - 1, y - dy)), i = iy * w + ix, o = (y * a.Width + x) * 4; bool inside = ix == x - dx && iy == y - dy;
            into[o] = l.Along[i]; if (!inside) continue; into[o + 2] = l.Sharp[i]; into[o + 1] = l.Soft[i]; sheet[o + side] = l.Sheet[i]; if (side == 2) sheet[o] = l.Wide[i];
        }
    }
    static BitmapSource Bits(byte[] b, Int32Rect a) { var s = BitmapSource.Create(a.Width, a.Height, 96, 96, PixelFormats.Bgr32, null, b, a.Width * 4); s.Freeze(); return s; }

    static double Near(double v, double to, double dt, double speed) { return v + (to - v) * (1 - Math.Exp(-dt * speed)); }
    void Tick(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == TimeSpan.Zero ? 1 / 60.0 : Math.Min(.034, (now - last).TotalSeconds); last = now; clock += dt; if (was == null) { if (Now == Phase.Leave) End(); return; }
        var w = System.Diagnostics.Stopwatch.StartNew(); lit = Math.Min(1, lit + dt / .7); crest += dt * .78; if (crest > 1.35) crest = -.3;
        tint = Near(tint, Now == Phase.Wait ? .82 : 1, dt, 6); if (Now == Phase.Reveal) front = Math.Min(1, front + dt / 1.25);
        bool off = Hidden || Now == Phase.Leave || Now == Phase.Reveal && front >= 1; shown = off ? Math.Max(0, shown - dt / (Hidden ? .06 : .16)) : Math.Min(1, shown + dt / .14);
        Draw(); Cost += w.Elapsed.TotalMilliseconds; Frames++;
        if (off && shown <= 0) { if (Hidden && Now != Phase.Leave && Now != Phase.Reveal) { Face.Visibility = Visibility.Collapsed; Run(false); } else End(); }
        else if (Now == Phase.Wait && lit >= 1 && shown >= 1 && Math.Abs(tint - .82) < .005 && (crest < -.25 || crest > 1.3)) Run(false); // aspetta che tu scelga: resta colorato, fermo
    }
    void End() { Run(false); Face.Visibility = Visibility.Collapsed; var g = Gone; Gone = null; if (g != null) g(); Let(); }
    void Draw()
    {
        double slow = front <= 0 ? front : front * front * (3 - 2 * front) * .35 + front * .65;
        look.Set(0, 1.0 / size.Width, 1.0 / size.Height, (double)size.Height / size.Width, clock * 1.25); look.Set(1, tint, lit, slow, shown); look.Set(5, .55, crest, page > .5 ? 1 : 0, 0);
    }
}

partial class NotchWindow
{
    TextGlow glowing; int glowTurn; int landed; // landed: per le prove, quante righe nuove ha trovato
    void KeepStage() { if (stage != null && gocce.Count == 0 && glowing == null) { eye.Stop(); Solid(false); stage.Visibility = Visibility.Hidden; HideFromCapture(); } }

    // Legge le lettere com'erano sotto le nostre finestre, con la lente del vetro
    Task<Letters> ReadLetters(List<Rect> lines)
    {
        var done = new TaskCompletionSource<Letters>(); double k = PxPerDip; var s = Grab.Screen; Rect box = Rect.Empty; double tall = 0; foreach (var r in lines) { box.Union(r); tall = Math.Max(tall, r.Height); }
        box.Inflate(18 * k, 16 * k); box = new Rect(box.X, box.Y, box.Width, box.Height + tall * 1.6); box.Intersect(new Rect(s.X, s.Y, s.Width, s.Height)); if (box.IsEmpty || box.Width < 8 || box.Height < 8) { done.SetResult(null); return done.Task; }
        var at = new Int32Rect((int)box.X, (int)box.Y, (int)box.Width, (int)box.Height); Lente l = null; bool taken = false;
        Action ready = delegate
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (taken || l == null) return; WriteableBitmap a = null, b = null; l.Take(ref a, ref b); if (a == null || a.PixelWidth != at.Width || a.PixelHeight != at.Height || l.AtX != at.X || l.AtY != at.Y) return;
                taken = true; l.Stop(); lenses.Push(l); var p = new byte[at.Width * at.Height * 4]; a.CopyPixels(p, at.Width * 4, 0); Task.Run(delegate { Letters r = null; try { r = Letters.Read(p, at, lines, k); } catch { } done.TrySetResult(r); });
            }));
        };
        l = OneLens(ready); if (l.Failed) { done.TrySetResult(null); return done.Task; } l.Start(at);
        Task.Delay(700).ContinueWith(delegate { Dispatcher.BeginInvoke(new Action(delegate { if (taken) return; taken = true; l.Stop(); lenses.Push(l); done.TrySetResult(null); })); }); return done.Task;
    }
    static bool SameLines(List<Rect> a, List<Rect> b) { if (a.Count != b.Count) return false; for (int i = 0; i < a.Count; i++) if (Math.Abs(a[i].X - b[i].X) > .6 || Math.Abs(a[i].Y - b[i].Y) > .6 || Math.Abs(a[i].Width - b[i].Width) > .6) return false; return true; }
    static List<Rect> RealLines(List<Rect> l) { return l == null ? null : l.FindAll(delegate(Rect r) { return r.Width > 3; }); }

    // Solo se l'app sa dire dove stanno le righe: altrimenti meglio niente che una luce nel posto sbagliato
    async void StartGlow(IntPtr from)
    {
        EndGlow(true); int asked = ++glowTurn; for (int i = 0; i < 25 && seeking && Occhi.Lines.Count == 0; i++) { await Task.Delay(80); if (asked != glowTurn || beside == null || beside.Running == null) return; } var l = RealLines(Occhi.Lines); if (l.Count == 0 || !SystemParameters.ClientAreaAnimation) return; BuildStage();
        var g = glowing = new TextGlow(PxPerDip); g.Gone = delegate { floor.Children.Remove(g.Face); if (glowing == g) glowing = null; KeepStage(); }; int turn = ++glowTurn;
        floor.Children.Insert(0, g.Face); if (stage.Visibility != Visibility.Visible) stage.Visibility = Visibility.Visible;
        // Se si scorre la pagina la luce si spegne, e si riaccende dove il testo si e' fermato
        var drawn = new List<Rect>(); var before = l;
        while (glowing == g && turn == glowTurn && (g.Now == TextGlow.Phase.Work || g.Now == TextGlow.Phase.Wait))
        {
            if (l != null && !SameLines(l, drawn))
            {
                if (g.Seen) g.Hide(true);
                if (l.Count > 0 && SameLines(l, before)) { var read = await ReadLetters(l); if (glowing != g || turn != glowTurn) return; if (g.Now != TextGlow.Phase.Work && g.Now != TextGlow.Phase.Wait) return; drawn = l; if (read != null) { g.Show(read); g.Hide(false); } }
            }
            if (l != null) before = l; await Task.Delay(70); l = RealLines(await Occhi.Again(400));
        }
    }
    void EndGlow(bool now)
    {
        var g = glowing; if (g == null) return; glowTurn++; if (!now) { g.Go(TextGlow.Phase.Leave); return; }
        glowing = null; g.Gone = null; g.Stop(); floor.Children.Remove(g.Face); g.Let(); KeepStage();
    }
    // Il testo nuovo e' stato incollato, sotto quello di luce: si cerca dove sta, se ne leggono le lettere e uno si trasforma nell'altro
    async void LandGlow(string text)
    {
        var g = glowing; if (g == null) return; int turn = glowTurn; landed = 0; Letters now = null;
        for (int i = 0; i < 12 && now == null; i++)
        {
            await Task.Delay(45); var l = RealLines(await Occhi.Landed(text, 400)); if (glowing != g || turn != glowTurn) return; if (l == null || l.Count == 0) continue;
            await Task.Delay(40); landed = l.Count; now = await ReadLetters(l); if (glowing != g || turn != glowTurn) return; break;
        }
        if (now == null || g.Hidden) { g.Go(TextGlow.Phase.Leave); return; } g.Turn(now);
    }

    // Lo stesso gesto dentro la goccia: le parole escono dalla luce e diventano bianche
    void Unveil(TextBlock t, double w, double h)
    {
        bool one = h < 30; double dx = one ? w : w * .42, dy = one ? 0 : h, f = one ? 1 : (w * dx + h * dy) / (dx * dx + dy * dy), soft = one ? .22 : Math.Min(.5, 70 / Math.Max(70, h) + .16); int ms = (int)Math.Min(1300, 560 + h * 2.6);
        var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(dx * f, dy * f) };
        var look = new[] { Colors.White, Color.FromRgb(0xFF, 0xD4, 0x7A), Color.FromRgb(0xFF, 0x6F, 0xB5), Color.FromRgb(0xA0, 0x7B, 0xFF), Color.FromArgb(0, 0x6A, 0x8C, 0xFF) };
        for (int i = 0; i < look.Length; i++) { var s = new GradientStop(look[i], -2); double from = soft * (i / 4.0 - 1); b.GradientStops.Add(s); s.BeginAnimation(GradientStop.OffsetProperty, new DoubleAnimation(from, from + 1 + soft + .02, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }); }
        t.Foreground = b; Task.Delay(ms + 60).ContinueWith(delegate { t.Dispatcher.BeginInvoke(new Action(delegate { if (t.Foreground == b) t.Foreground = Brushes.White; })); });
    }
}
