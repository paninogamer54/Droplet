// Come le cose entrano ed escono dalla notch: mai di colpo, e mai un vuoto nero mentre la forma si muove.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

partial class NotchWindow
{
    // La molla della notch: arriva, supera di un soffio e si posa
    double Pull { get { return open ? 290 : 330; } }
    double Drag_ { get { return open ? 26.5 : 30.5; } }

    // Esce: resta leggibile mentre la forma gli si chiude sopra, poi cede in fretta
    static void Sink(UIElement e, int ms, Action then = null)
    {
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        if (then != null) a.Completed += delegate { then(); };
        e.BeginAnimation(OpacityProperty, a);
    }
    // Entra da invisibile, dopo un'attesa
    public static void Arrive(UIElement e, int ms, int delay)
    {
        e.Opacity = 0; // se la si interrompe subito, riparte da qui e non da piena
        var a = new DoubleAnimationUsingKeyFrames();
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if (delay > 0) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
        a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay + ms)), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        e.BeginAnimation(OpacityProperty, a);
    }
    static void Slide(FrameworkElement e, double width, int ms)
    {
        if (ms == 0 || double.IsNaN(e.Width)) { e.BeginAnimation(WidthProperty, null); e.Width = width; return; }
        e.BeginAnimation(WidthProperty, new DoubleAnimation(width, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    // Da chiusa: cio' che c'era prima sfuma mentre arriva il nuovo. E' una foto in due meta', ognuna segue il suo lato
    string seenKey = ""; bool wasEmpty = true;
    void Ghost(bool was, bool next)
    {
        if (open) return; // coperta dalla vista aperta
        var now = F<Grid>("CNow"); var box = F<Grid>("CGhost"); double W = now.ActualWidth, H = now.ActualHeight, k = PxPerDip; box.Children.Clear();
        if (was && W > 20 && H > 20 && F<Grid>("Compact").Opacity > .5)
        {
            var r = new RenderTargetBitmap((int)Math.Ceiling(W * k), (int)Math.Ceiling(H * k), 96 * k, 96 * k, PixelFormats.Pbgra32); r.Render(now); r.Freeze();
            for (int i = 0; i < 2; i++) box.Children.Add(new Border { Width = W / 2, HorizontalAlignment = i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, Background = new ImageBrush(r) { Viewbox = new Rect(i * .5, 0, .5, 1), Stretch = Stretch.Fill } });
            box.BeginAnimation(OpacityProperty, null); box.Opacity = 1; var mine = box.Children[0];
            Sink(box, next ? 95 : 130, delegate { if (box.Children.Contains(mine)) box.Children.Clear(); });
        }
        Arrive(now, 150, was ? 55 : 0);
    }

    // Da aperta: la sezione vecchia si sposta e svanisce, la nuova le arriva dietro
    readonly HashSet<Grid> leaving = new HashSet<Grid>();
    void LeavePage(Grid g, int move)
    {
        if (leaving.Contains(g)) return;
        if (!open || g.Visibility != Visibility.Visible || g.Opacity < .6) // girando in fretta quelle di passaggio non si accavallano
        { g.Visibility = Visibility.Collapsed; return; }
        leaving.Add(g); g.IsHitTestVisible = false; var t = new TranslateTransform(); g.RenderTransform = t;
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, move < 0 ? 12 : -12, TimeSpan.FromMilliseconds(100)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } });
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(80)); a.Completed += delegate { if (leaving.Remove(g)) g.Visibility = Visibility.Collapsed; }; g.BeginAnimation(OpacityProperty, a);
    }

    // Nel ripiano solo i file appena arrivati sbocciano, gli altri restano fermi
    HashSet<string> onShelf = new HashSet<string>();
    void Bloom(UIElement tile)
    {
        var s = new ScaleTransform(.7, .7); tile.RenderTransformOrigin = new Point(.5, .5); tile.RenderTransform = s; Arrive(tile, 150, 0);
        var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(300)) { EasingFunction = new BackEase { Amplitude = .4, EasingMode = EasingMode.EaseOut } };
        s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}
