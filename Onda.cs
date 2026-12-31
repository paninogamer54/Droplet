// L'onda della musica nella notch: sei linee sottili con le punte tonde, piu' alte al centro.
// Si allungano davvero (niente scala), cosi' le punte restano tonde anche quando sono basse.
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

public sealed class Onda : FrameworkElement
{
    const int N = 6; const double Tall = 15;
    static readonly double[] Peak = { .46, .8, 1, .88, .66, .4 };
    readonly LineGeometry[] lines = new LineGeometry[N]; readonly Pen pen = new Pen(Brushes.White, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    double thick; bool moving; public static int Fps = 60;

    public Onda() { for (int i = 0; i < N; i++) lines[i] = new LineGeometry(); IsHitTestVisible = false; Fit(1); }
    public Color Tint { set { pen.Brush = new SolidColorBrush(value); } }
    public double Thick { get { return thick; } }

    // Spessore e spazi in pixel interi dello schermo: sottili ma nitide
    public void Fit(double scale)
    {
        double t = Math.Max(1, Math.Floor(1.7 * scale + .5)) / scale; if (Math.Abs(t - thick) < .001) return;
        thick = t; pen.Thickness = t; Width = (2 * N - 1) * t; Height = Tall;
        for (int i = 0; i < N; i++) { lines[i].StartPoint = At(i, .12, -1); lines[i].EndPoint = At(i, .12, 1); }
        if (moving) { moving = false; Move(true); }
        InvalidateVisual();
    }
    Point At(int i, double level, int side) { return new Point((2 * i + .5) * thick, Tall / 2 + side * Math.Max(.05, (Tall * level - thick) / 2)); }

    protected override void OnRender(DrawingContext dc) { foreach (var l in lines) dc.DrawGeometry(null, pen, l); }

    public void Move(bool on)
    {
        if (on == moving) return;
        moving = on; var dice = new Random(7);
        for (int i = 0; i < N; i++)
        {
            if (!on) { lines[i].BeginAnimation(LineGeometry.StartPointProperty, null); lines[i].BeginAnimation(LineGeometry.EndPointProperty, null); continue; }
            // Ogni linea ha il suo giro, di durata diversa: l'insieme non si ripete mai uguale
            var up = new PointAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever }; var down = new PointAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
            double first = 0, t = 0; bool high = i % 2 == 0;
            for (int k = 0; k <= 10; k++)
            {
                double level = k == 10 ? first : Peak[i] * (high ? .72 + .28 * dice.NextDouble() : .24 + .26 * dice.NextDouble()); if (k == 0) first = level; high = !high;
                var when = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(t)); var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
                up.KeyFrames.Add(new EasingPointKeyFrame(At(i, level, -1), when, ease)); down.KeyFrames.Add(new EasingPointKeyFrame(At(i, level, 1), when, ease));
                t += 190 + dice.Next(150);
            }
            Timeline.SetDesiredFrameRate(up, Fps); Timeline.SetDesiredFrameRate(down, Fps);
            lines[i].BeginAnimation(LineGeometry.StartPointProperty, up); lines[i].BeginAnimation(LineGeometry.EndPointProperty, down);
        }
    }
}
