// Per scrivere all'AI o cercare, la notch si stacca dal bordo dello schermo e diventa una pillola che galleggia. Chiusa, torna su e si riattacca.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class NotchWindow
{
    const double Afloat = 14; // quanto sta sotto il bordo
    readonly Spring sky = new Spring(0); readonly TranslateTransform floatMove = new TranslateTransform();
    bool Floats { get { return open && Writing && !touring; } }
    double Sky { get { return Math.Max(0, sky.X); } }
    bool Parting { get { return sky.X > 0 && sky.X < Afloat * .75; } } // il collo di liquido lo disegna la forma nera: il vetro aspetta

    void BuildIsland()
    {
        foreach (var n in new[] { "Compact", "Chat", "Search" }) F<Grid>(n).RenderTransform = floatMove;
    }

    bool StepIsland(double dt)
    {
        // Chiudendosi risale solo quando si e' gia' raccolta. Se invece si passa a una sezione, che resta aperta, si riattacca subito
        sky.Target = Floats ? Afloat : !open && sky.Target > 0 && (h.X > 70 || glassIn > 0) ? Afloat : 0;
        bool go = sky.Step(dt, sky.Target > 0 ? 105 : open ? 110 : 170, sky.Target > 0 ? 14.5 : open ? 20 : 25);
        floatMove.Y = Sky; return go || sky.Target == Afloat && !Floats;
    }

    // Quanto e' tonda da staccata: una pillola finche' e' bassa, poi gli angoli della notch aperta
    double IslandRound(double H) { return Math.Max(1, Math.Min(H / 2, 31)); }

    // l, r: i fianchi; flare, round: raccordo e angolo che aveva da attaccata
    Geometry Island(double l, double r, double H, double flare, double round)
    {
        double s = Sky, free = Ease_(0, Afloat * .55, s), big = IslandRound(H), up = big * free, low = round + (big - round) * free;
        up = Math.Min(up, H / 2); low = Math.Min(low, H - up);
        var body = new StreamGeometry();
        using (var x = body.Open())
        {
            x.BeginFigure(new Point(l + up, s), true, true);
            x.LineTo(new Point(r - up, s), true, false); Corner(x, new Point(r, s + up), up);
            x.LineTo(new Point(r, s + H - low), true, false); Corner(x, new Point(r - low, s + H), low);
            x.LineTo(new Point(l + low, s + H), true, false); Corner(x, new Point(l, s + H - low), low);
            x.LineTo(new Point(l, s + up), true, false); Corner(x, new Point(l + up, s), up);
        }
        body.Freeze();
        // Il collo: largo quanto la notch appena parte, si assottiglia e cede
        double m = (l + r) / 2, half = (r - l) / 2, thin = 1 - Ease_(0, Afloat * .8, s), neck = half * thin * thin * thin;
        if (neck < 1.5)
        {
            double left = 5 * (1 - Ease_(Afloat * .7, Afloat, s)); // cio' che resta attaccato al bordo rientra
            if (left < .3) return body;
            var drop = new StreamGeometry(); using (var x = drop.Open()) { x.BeginFigure(new Point(m - 16, 0), true, true); x.BezierTo(new Point(m - 6, 0), new Point(m - 5, left), new Point(m, left), true, true); x.BezierTo(new Point(m + 5, left), new Point(m + 6, 0), new Point(m + 16, 0), true, true); }
            drop.Freeze(); return new CombinedGeometry(GeometryCombineMode.Union, body, drop);
        }
        double ear = flare * thin + s * 1.1, foot = Math.Min(Math.Max(0, half - up - neck) + up * .5, s * 1.1 + 2), mid = s * .5;
        var tie = new StreamGeometry();
        using (var x = tie.Open())
        {
            x.BeginFigure(new Point(m - neck - ear, 0), true, true);
            x.QuadraticBezierTo(new Point(m - neck, 0), new Point(m - neck, Math.Max(mid, flare * thin * .6)), true, true);
            x.QuadraticBezierTo(new Point(m - neck, s + 1), new Point(m - neck - foot, s + 1.5), true, true);
            x.LineTo(new Point(m - neck, s + up + 1), true, false); x.LineTo(new Point(m + neck, s + up + 1), true, false); x.LineTo(new Point(m + neck + foot, s + 1.5), true, false);
            x.QuadraticBezierTo(new Point(m + neck, s + 1), new Point(m + neck, Math.Max(mid, flare * thin * .6)), true, true);
            x.QuadraticBezierTo(new Point(m + neck, 0), new Point(m + neck + ear, 0), true, true);
        }
        tie.Freeze(); return new CombinedGeometry(GeometryCombineMode.Union, body, tie);
    }
    static void Corner(StreamGeometryContext x, Point to, double r) { if (r > .2) x.ArcTo(to, new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); }
}
