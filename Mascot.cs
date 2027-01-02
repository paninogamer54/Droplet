// La mascotte: una goccia con due occhietti, e nient'altro. Guarda dove scrivi, saltella mentre aspetta la risposta, chiude gli occhi sulle chiavi.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class Mascot : FrameworkElement
{
    public enum Mood { Calm, Busy, Blind }
    static readonly Geometry Shape = Make(); static readonly Brush Skin = Paint(), Dark = Ink();
    static Geometry Make() { var g = Geometry.Parse("M50,0 C54,23 92,46 92,86 A42,42 0 0 1 8,86 C8,46 46,23 50,0 Z"); g.Freeze(); return g; }
    static Brush Paint() { var b = new LinearGradientBrush(Color.FromRgb(0xEC, 0xFF, 0xFA), Color.FromRgb(0x5F, 0xE0, 0xC2), new Point(.35, 0), new Point(.65, 1)); b.Freeze(); return b; }
    static Brush Ink() { var b = new SolidColorBrush(Color.FromRgb(0x06, 0x25, 0x1F)); b.Freeze(); return b; }

    public Func<Point> Look; // dove guardare, nelle sue coordinate
    readonly Spring gx = new Spring(0), gy = new Spring(0), lid = new Spring(1), size = new Spring(1), pop = new Spring(0), flat = new Spring(0);
    Mood mood; bool running, hopping; double clock, hop, blink = 2, joy, air; TimeSpan last; readonly Random dice = new Random();
    public Mood Now { get { return mood; } set { if (mood == value) return; mood = value; if (value == Mood.Busy && !hopping) { hopping = true; hop = 0; } } }
    public double Air { get { return air; } } public double Lid { get { return lid.X; } } public bool Running { get { return running; } } // per le prove

    public Mascot() { Width = 24; Height = 31; IsHitTestVisible = false; IsVisibleChanged += delegate { Run(IsVisible); }; }
    void Run(bool on)
    {
        if (on == running) return; running = on; last = TimeSpan.Zero;
        if (on) { pop.X = .4; pop.V = 0; pop.Target = 1; mood = mood == Mood.Busy ? Mood.Busy : Mood.Calm; CompositionTarget.Rendering += Tick; } else CompositionTarget.Rendering -= Tick;
    }
    // E' arrivata la risposta: un salto piu' alto, gli occhi si spalancano, poi guarda in giu' verso il testo
    public void Cheer() { mood = Mood.Calm; joy = 1.1; }

    void Tick(object s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == last) return; double dt = last == TimeSpan.Zero ? 1 / 60.0 : Math.Min(.033, (now - last).TotalSeconds); last = now; clock += dt;
        const double Beat = .46; double wasAir = air;
        if (hopping)
        {
            hop += dt / Beat; bool end = hop >= 1; if (end) { hop -= 1; flat.V += 4.5; if (mood != Mood.Busy) { hopping = false; hop = 0; } } // finisce sempre il salto, mai a mezz'aria
            air = hopping ? 4 * hop * (1 - hop) * (joy > 0 ? 6.5 : 5.5) : 0;
        }
        else air = 0;
        if (joy > 0) joy -= dt;
        double tx = 0, ty = 0;
        if (mood == Mood.Busy) { tx = Math.Sin(clock * 2.1) * 9; ty = -7; }
        else if (mood == Mood.Blind) { ty = 5; }
        else if (joy > 0) { ty = joy > .5 ? -4 : 9; }
        else if (Look != null) { var p = Look(); double d = Math.Sqrt(p.X * p.X + p.Y * p.Y), k = d < 1 ? 0 : Math.Min(1, d / 60) / d; tx = p.X * k * 12; ty = p.Y * k * 9; }
        if (clock > blink + .11) blink = clock + 2.2 + dice.NextDouble() * 3.4;
        lid.Target = mood == Mood.Blind ? .17 : clock > blink ? .1 : 1; size.Target = joy > .5 ? 1.2 : 1;
        bool go = NotchWindow.Settle(gx, dt, 260, 28, tx) | NotchWindow.Settle(gy, dt, 260, 28, ty) | NotchWindow.Settle(lid, dt, 1400, 68) | NotchWindow.Settle(size, dt, 300, 20) | NotchWindow.Settle(pop, dt, 320, 20) | NotchWindow.Settle(flat, dt, 420, 22);
        if (go || hopping || air != wasAir) InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Disegnata su un foglio di 100 x 128, appoggiata sul fondo
        double k = ActualHeight / 128, z = Math.Max(.1, pop.X), lift = hopping ? Math.Cos(Math.PI * 2 * hop) * -.05 + .05 : 0, press = flat.X;
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight - air * ActualHeight / 31)); dc.PushTransform(new ScaleTransform(k * z * (1 + press - lift * .6), k * z * (1 - press + lift))); dc.PushTransform(new RotateTransform(gx.X * .35));
        dc.PushTransform(new TranslateTransform(-50, -128)); dc.DrawGeometry(Skin, null, Shape);
        for (int i = -1; i <= 1; i += 2) { double w = 13.5 * size.X * (1 - .13 * Math.Max(0, i * gx.X / 12)), h = Math.Max(3.4, 27 * size.X * lid.X); dc.DrawRoundedRectangle(Dark, null, new Rect(50 + i * 15.5 + gx.X - w / 2, 84 + gy.X - h / 2, w, h), Math.Min(w, h) / 2, Math.Min(w, h) / 2); }
        for (int i = 0; i < 4; i++) dc.Pop();
    }
}

partial class NotchWindow
{
    readonly Mascot pet = new Mascot { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 3, 0, 0) };
    public static bool Settle(Spring s, double dt, double k, double c, double to) { s.Target = to; return Settle(s, dt, k, c); }

    void BuildMascot()
    {
        F<System.Windows.Controls.Grid>("ChatBar").Children.Add(pet);
        pet.Look = delegate
        {
            var box = F<System.Windows.Controls.TextBox>("ChatBox"); var eyes = new Point(pet.ActualWidth / 2, pet.ActualHeight * .65);
            // Mentre scrivi segue il cursore del testo, altrimenti il mouse
            if (box.IsVisible && box.Text.Length > 0) { var r = box.GetRectFromCharacterIndex(box.CaretIndex); if (!r.IsEmpty) { var at = box.TranslatePoint(new Point(r.X, r.Y + r.Height / 2), pet); return (Point)(at - eyes); } }
            var m = cursor(); var me = pet.TranslatePoint(eyes, host); return (Point)(m - me);
        };
    }
    // La stessa goccia, piu' piccola, dentro le pillole di vetro: saltella mentre l'AI lavora
    StackPanel Thinker(Thickness margin)
    {
        var p = new Mascot { Width = 19, Height = 25, Margin = new Thickness(0, -1, 0, -4) }; p.Look = delegate { var m = Where(); return p.IsVisible && p.IsDescendantOf(floor) ? (Point)(m - p.TranslatePoint(new Point(p.ActualWidth / 2, p.ActualHeight * .65), floor)) : new Point(); };
        var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = margin }; s.Children.Add(p); return s;
    }
    static void Think(StackPanel s, bool on) { ((Mascot)s.Children[0]).Now = on ? Mascot.Mood.Busy : Mascot.Mood.Calm; }
    void PetMood(bool busy, bool secret) { pet.Now = secret ? Mascot.Mood.Blind : busy ? Mascot.Mood.Busy : Mascot.Mood.Calm; }
}
