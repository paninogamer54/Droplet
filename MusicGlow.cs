// La luce della canzone: sale dal fondo della notch con i colori della copertina. In alto il nero resta nero.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

public sealed class Luce : Grid
{
    readonly SolidColorBrush a = new SolidColorBrush(Colors.Black), b = new SolidColorBrush(Colors.Black); BitmapSource seen; double strength;
    const double Power = .6; // presente, ma mai una fascia colorata

    public Luce()
    {
        IsHitTestVisible = false; Opacity = 0; SetZIndex(this, -1);
        Children.Add(new Rectangle { Fill = a, OpacityMask = Pool(.24, .74) }); Children.Add(new Rectangle { Fill = b, OpacityMask = Pool(.80, .70) });
    }
    // Una pozza di luce sotto il bordo: sfuma a curva, cosi' non si vede dove finisce
    static Brush Pool(double x, double wide)
    {
        var r = new RadialGradientBrush { Center = new Point(x, 1.12), GradientOrigin = new Point(x, 1.12), RadiusX = wide, RadiusY = .92 };
        for (int i = 0; i <= 10; i++) { double k = 1 - i / 10.0; r.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * k * k * (3 - 2 * k)), 0, 0, 0), i / 10.0)); } r.Freeze(); return r;
    }
    public void Show(BitmapSource cover, bool playing, bool soft)
    {
        if (cover == null) strength = 0;
        else if (cover != seen)
        {
            Color p, q; double vivid = Two(cover, out p, out q); bool blend = soft && seen != null; strength = .10 + .90 * vivid; Turn(a, p, blend); Turn(b, q, blend);
        }
        seen = cover; BeginAnimation(OpacityProperty, new DoubleAnimation(Math.Min(1, strength * Power * (playing ? 1 : .42)), TimeSpan.FromMilliseconds(soft ? 550 : 0)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
    }
    static void Turn(SolidColorBrush s, Color c, bool soft) { s.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, TimeSpan.FromMilliseconds(soft ? 700 : 0)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }); }

    // Il colore piu' presente e il secondo, se e' davvero diverso. Restituisce quanto la copertina e' colorata: 0 = bianco e nero
    static double Two(BitmapSource src, out Color first, out Color second)
    {
        var small = new FormatConvertedBitmap(new TransformedBitmap(src, new ScaleTransform(16.0 / src.PixelWidth, 16.0 / src.PixelHeight)), PixelFormats.Bgra32, null, 0); int n = small.PixelWidth * small.PixelHeight; var px = new byte[n * 4]; small.CopyPixels(px, small.PixelWidth * 4, 0);
        var w = new double[24]; var sum = new double[24, 3]; double all = 0;
        for (int i = 0; i < n * 4; i += 4)
        {
            double r = px[i + 2] / 255.0, g = px[i + 1] / 255.0, u = px[i] / 255.0, mx = Math.Max(r, Math.Max(g, u)), d = mx - Math.Min(r, Math.Min(g, u)); if (d < .06) continue;
            double h = mx == r ? ((g - u) / d + 6) % 6 : mx == g ? (u - r) / d + 2 : (r - g) / d + 4; int k = (int)(h * 4) % 24; double q = d * d; w[k] += q; all += d; sum[k, 0] += r * q; sum[k, 1] += g * q; sum[k, 2] += u * q;
        }
        int one = Best(w, -1), two = Best(w, one); first = Make(w, sum, one); second = two >= 0 && w[two] > w[one] * .18 ? Make(w, sum, two) : first; return Math.Min(1, all / n * 3.2);
    }
    static int Best(double[] w, int far) { int b = far < 0 ? 0 : -1; for (int i = 0; i < 24; i++) { int d = far < 0 ? 12 : Math.Abs(i - far); d = Math.Min(d, 24 - d); if (far >= 0 && d < 3) continue; if (b < 0 || w[i] > w[b]) b = i; } return b; }
    static Color Make(double[] w, double[,] s, int k)
    {
        double t = 0, r = 0, g = 0, b = 0; for (int i = k - 1; i <= k + 1; i++) { int j = (i + 24) % 24; t += w[j]; r += s[j, 0]; g += s[j, 1]; b += s[j, 2]; } if (t <= 0) return Color.FromRgb(120, 120, 128);
        r /= t; g /= t; b /= t; double lum = .2126 * r + .7152 * g + .0722 * b, f = Math.Min(.62 / Math.Max(r, Math.Max(g, b)), .30 / Math.Max(.01, lum)); // giallo e verde sembrano piu' forti: si abbassano di piu'
        return Color.FromRgb((byte)(255 * Math.Min(1, r * f)), (byte)(255 * Math.Min(1, g * f)), (byte)(255 * Math.Min(1, b * f)));
    }
}
