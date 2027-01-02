// "Seleziona prima un testo": la frase si seleziona da sola, cosi' fa vedere il gesto invece di spiegarlo.
// Il cursore compare quasi subito: si capisce che Ctrl due volte e' stato sentito.
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

partial class NotchWindow
{
    bool hinting; int hintRun; double hintW = 200;

    async void HintSoon()
    {
        int me = ++hintRun; await Task.Delay(120);
        if (me == hintRun && grabbing) ListenHint();
    }
    void ListenHint()
    {
        var word = F<TextBlock>("CHintText"); word.Measure(new Size(double.PositiveInfinity, 30)); hintW = Math.Ceiling(word.DesiredSize.Width) + 46;
        F<Border>("CHintMark").BeginAnimation(WidthProperty, null); F<Border>("CHintMark").Width = 0;
        word.BeginAnimation(OpacityProperty, null); word.Opacity = 0;
        F<TextBlock>("CHintLit").Clip = new RectangleGeometry(new Rect(0, 0, 0, 30));
        var c = F<Rectangle>("CHintCaret"); c.RenderTransform = new TranslateTransform();
        c.BeginAnimation(OpacityProperty, new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(900), RepeatBehavior = RepeatBehavior.Forever, KeyFrames = { new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)), new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(.55)) } });
        hinting = true; RefreshCompact();
    }

    async void SayHint()
    {
        if (!hinting) ListenHint();
        int me = ++hintRun; double wide = hintW - 46 + 8; // il segno sborda di 4 per lato, come una selezione vera
        var wait = TimeSpan.FromMilliseconds(260); var time = TimeSpan.FromMilliseconds(460); var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        F<TextBlock>("CHintText").BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        F<Border>("CHintMark").BeginAnimation(WidthProperty, new DoubleAnimation(0, wide, time) { BeginTime = wait, EasingFunction = ease });
        F<TextBlock>("CHintLit").Clip.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(new Rect(-4, 0, 0, 30), new Rect(-4, 0, wide, 30), time) { BeginTime = wait, EasingFunction = ease });
        var c = F<Rectangle>("CHintCaret"); c.BeginAnimation(OpacityProperty, null);
        c.RenderTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, wide, time) { BeginTime = wait, EasingFunction = ease });
        await Task.Delay(2500);
        if (me == hintRun) EndHint();
    }
    void EndHint()
    {
        hintRun++; if (!hinting) return;
        hinting = false; F<Rectangle>("CHintCaret").BeginAnimation(OpacityProperty, null); HintWords(); RefreshCompact();
    }

    async Task TestHint()
    {
        cursor = delegate { return new Point(0, 270); };
        ListenHint(); await Task.Delay(260); Shot("h1-ascolta"); Check("il cursore compare subito", hinting && F<Grid>("CHint").IsVisible && w.Target == hintW);
        SayHint(); await Task.Delay(500); Shot("h2-si-seleziona"); await Task.Delay(500); Shot("h3-selezionato"); Check("frase selezionata per intero", F<Border>("CHintMark").ActualWidth > 100);
        await Task.Delay(2200); Check("poi sparisce e tutto e' fermo", !hinting && !animating && w.X == 180 && !F<Grid>("CHint").IsVisible);
        foreach (var why in new[] { Lang.T("Troppo lungo: selezionane meno", "Too long: select less"), Lang.T("È una chiave: non la mando", "That's a key: I won't send it") })
        { Fail(why); await Task.Delay(800); Shot("h4-" + why.Length); var n = F<TextBlock>("CNote"); n.Measure(new Size(999, 30)); Check("ci sta tutta: " + why, n.Text == why && n.DesiredSize.Width <= F<Grid>("Compact").ActualWidth); await Task.Delay(2600); }
        title = "Brano"; artist = "Prova"; playing = true; RefreshMusic();
        for (int i = 0; i < 6; i++) { await Task.Delay(i == 0 ? 800 : 230); Shot("o" + i); }
        Check("onda sottile: " + F<Onda>("CBars").Thick.ToString("0.00"), F<Onda>("CBars").Thick <= 2 && F<Onda>("CBars").IsVisible);
        ListenHint(); SayHint(); await Task.Delay(900); Shot("h5-con-musica"); Check("durante la frase la musica si fa da parte", !F<Onda>("CBars").IsVisible && !F<Border>("CArt").IsVisible); await Task.Delay(2400); Check("poi torna", F<Onda>("CBars").IsVisible);
    }
}
