// Il primo avvio: la notch si presenta facendosi usare. Ogni passo si fa davvero (passare il mouse, girare la rotellina,
// premere i tasti, trascinare un file), si puo' sempre andare avanti e si salta con un clic. Si rivede dal menu della notch.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class NotchWindow
{
    const double TourH = 198; const int TourSteps = 6;
    bool touring, tourWait; int tourAt; Button tourGo, tourSkip; TextBlock tourText; Grid tourFace; Action tourYes, tourNo;
    int tourSpins, tourPage; readonly List<FrameworkElement> tourTabs = new List<FrameworkElement>(); Border tourThumb;
    readonly Dictionary<string, Border> tourKeys = new Dictionary<string, Border>(); Border tourZone; DispatcherTimer typing;

    bool Tall { get { return Writing || touring; } } // aperta oltre le sezioni: non si chiude quando il mouse esce

    void BuildTour()
    {
        tourGo = DropButton(Lang.T("Inizia", "Start")); tourSkip = DropButton(Lang.T("Salta", "Skip")); tourSkip.Margin = new Thickness(8, 0, 0, 0);
        tourGo.Click += delegate { if (touring && tourYes != null) tourYes(); }; tourSkip.Click += delegate { if (touring && tourNo != null) tourNo(); };
        F<StackPanel>("TourEnd").Children.Add(tourGo); F<StackPanel>("TourEnd").Children.Add(tourSkip);
        F<Grid>("Tour").MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; TourSpin(e.Delta < 0 ? 1 : -1); };
    }

    void StartTour()
    {
        if (touring || tourWait || capturing || Recording || countdown > 0) return;
        if (chatting) StopChat(false); if (searching) StopSearch(false);
        if (prefs["benvenuto"] == null) prefs["benvenuto"] = "da finire"; // spento a meta': si riprende al prossimo avvio
        OpenTour(0);
    }
    void OpenTour(int step)
    {
        tourWait = false; EndHint(); touring = true; searchTurn++; host.Height = TallH; tourFace = null; F<Grid>("Tour").Height = TourH; F<Grid>("Tour").Children.Clear();
        var g = F<Grid>("Tour"); g.Visibility = Visibility.Visible; g.IsHitTestVisible = true; Fade(g, 1, 180, 10); ShowStep(step);
        if (open) Retarget(); else SetOpen(true);
        var o = F<Grid>("Open"); o.IsHitTestVisible = false; Fade(o, 0, 80, 0);
    }
    void CloseTour()
    {
        touring = false; StopTyping(); var g = F<Grid>("Tour"); g.IsHitTestVisible = false; Sink(g, 170);
        StepAside(.7); Retarget(); RefreshCompact(); Settle(g);
    }
    void EndTour(bool done)
    {
        if (!touring && !tourWait) return;
        prefs["benvenuto"] = "fatto"; if (tourWait) { tourWait = false; EndHint(); return; }
        CloseTour(); if (done) Notice(null, Lang.T("Tutto pronto", "All set"), "SparkIcon");
    }
    // Il primo gesto si impara facendolo: la notch si chiude e aspetta il mouse
    void TourHover()
    {
        CloseTour(); tourWait = true; string say = Lang.T("Passa qui il mouse", "Hover here");
        F<TextBlock>("CHintText").Text = F<TextBlock>("CHintLit").Text = say; ListenHint();
        F<Rectangle>("CHintCaret").BeginAnimation(OpacityProperty, null); F<Rectangle>("CHintCaret").Opacity = 0;
        F<TextBlock>("CHintText").BeginAnimation(OpacityProperty, new DoubleAnimation(.45, 1, TimeSpan.FromMilliseconds(750)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
    }
    void HintWords() { F<TextBlock>("CHintText").Text = F<TextBlock>("CHintLit").Text = Lang.T("Seleziona prima un testo", "Select some text first"); F<Rectangle>("CHintCaret").Opacity = 1; }

    // ---------- I passi ----------

    void ShowStep(int step)
    {
        tourAt = step; StopTyping(); tourTabs.Clear(); tourKeys.Clear(); tourZone = null; tourThumb = null; tourSpins = 0;
        var stage = new Grid { Height = 92, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 26, 0, 0) }; string title, text, yes = Lang.T("Avanti", "Next"), no = Lang.T("Salta", "Skip"); bool lit_ = false;
        tourYes = delegate { ShowStep(step + 1); }; tourNo = delegate { EndTour(false); };
        switch (step)
        {
            case 0: title = Lang.T("Ciao, sono Droplet", "Hi, I'm Droplet"); text = Lang.T("Vivo quassù, al centro dello schermo. Un minuto e sai usarmi.", "I live up here, at the top of your screen. One minute and you'll know me."); yes = Lang.T("Inizia", "Start"); lit_ = true; DrawHello(stage); tourYes = TourHover; break;
            case 1: title = Lang.T("Ora gira la rotellina", "Now scroll the wheel"); text = Lang.T("Ogni scatto è una sezione. Questa è Musica.", "Each step is a section. This one is Music."); DrawWheel(stage); break;
            case 2: title = Lang.T("Tre scorciatoie da ricordare", "Three shortcuts to remember"); text = Lang.T("Provale adesso: si accendono.", "Try them now: they light up."); DrawKeys(stage); break;
            case 3: title = Lang.T("Trascinami i file", "Drag your files to me"); text = Lang.T("Li tengo qui e li riprendi da un'altra finestra. L'originale non si sposta.", "I keep them here for any other window. The original doesn't move."); DrawFile(stage); break;
            case 4: title = Lang.T("Mi accendo insieme a Windows?", "Start me with Windows?"); text = Lang.T("Così mi trovi sempre. Si cambia dalle impostazioni.", "So I'm always here. You can change it in settings."); yes = Lang.T("Sì", "Yes"); no = "No"; lit_ = true; DrawStart(stage);
                tourYes = delegate { TourStart(true); ShowStep(5); }; tourNo = delegate { TourStart(false); ShowStep(5); }; break;
            default: bool has = service != null; title = Lang.T("L'AI, se ti va", "AI, if you want it"); text = has ? Lang.T("È già collegata: la apri quando vuoi con ", "It's already connected: open it anytime with ") + KeyOr(chatKey, "Ctrl+Alt+A") + "." : Lang.T("Serve una tua chiave o un modello sul PC. Tutto il resto funziona senza.", "You need your own key or a model on your PC. Everything else works without it."); yes = has ? Lang.T("Prova la chat", "Try the chat") : Lang.T("Collega l'AI", "Connect AI"); no = has ? Lang.T("Fine", "Done") : Lang.T("Più tardi", "Later"); lit_ = true; DrawAsk(stage);
                tourYes = delegate { prefs["benvenuto"] = "fatto"; touring = false; StopTyping(); var g = F<Grid>("Tour"); g.IsHitTestVisible = false; Sink(g, 120, delegate { if (!touring) g.Visibility = Visibility.Collapsed; }); StartChat(); }; tourNo = delegate { EndTour(true); }; break;
        }
        var face = new Grid(); face.Children.Add(stage);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 128, 0, 0) };
        words.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)host.FindResource("Display"), FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        tourText = new TextBlock { Text = text, FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(0xC7, 0xC7, 0xCC)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) }; words.Children.Add(tourText); face.Children.Add(words);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 11, 0, 0) };
        for (int i = 0; i < TourSteps; i++) dots.Children.Add(new Border { Width = i == step ? 16 : 5, Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(3, 0, 3, 0), Background = new SolidColorBrush(i == step ? Lagoon : Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF)) });
        face.Children.Add(dots);
        var box = F<Grid>("Tour"); var old = tourFace; tourFace = face; box.Children.Add(face);
        if (old != null) { old.IsHitTestVisible = false; Sink(old, 90, delegate { box.Children.Remove(old); }); Arrive(face, 190, 80); }
        ((TextBlock)tourGo.Content).Text = yes; ((TextBlock)tourSkip.Content).Text = no; Lit(tourGo, lit_, false); Lit(tourSkip, false, false);
    }
    void TourDone(string say) { if (say != null) { tourText.Text = say; Arrive(tourText, 180, 0); } Lit(tourGo, true, false); }
    static string KeyOr(Shortcut k, string other) { return k.Name ?? other; }
    void TourStart(bool on) { if (testDir == null && AutoStartOn != on) AutoStart = on; }

    Path Ink(string icon, double size, Brush fill) { return new Path { Data = (Geometry)host.FindResource(icon), Fill = fill, Stretch = Stretch.Uniform, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    static void Loop(Animatable on, DependencyProperty p, double seconds, params double[] at) // tempo, valore, tempo, valore…
    {
        var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds), RepeatBehavior = RepeatBehavior.Forever };
        for (int i = 0; i < at.Length; i += 2) a.KeyFrames.Add(new EasingDoubleKeyFrame(at[i + 1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at[i])), new CubicEase { EasingMode = EasingMode.EaseInOut }));
        Timeline.SetDesiredFrameRate(a, 60); on.BeginAnimation(p, a);
    }

    // Il logo che respira: una goccia che sta per staccarsi
    void DrawHello(Grid s)
    {
        var d = Ink("Logo", 62, new SolidColorBrush(Lagoon)); var t = new ScaleTransform(1, 1); d.RenderTransformOrigin = new Point(.5, 0); d.RenderTransform = t; s.Children.Add(d);
        Loop(t, ScaleTransform.ScaleYProperty, 2.6, 0, 1, 1.1, 1.1, 1.5, .96, 1.9, 1.02, 2.6, 1); Loop(t, ScaleTransform.ScaleXProperty, 2.6, 0, 1, 1.1, .96, 1.5, 1.03, 1.9, .99, 2.6, 1);
    }
    // Le sezioni vere, nell'ordine in cui girano
    void DrawWheel(Grid s)
    {
        const double W = 44; var c = new Canvas { Width = W * AllPages.Length, Height = 44, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        tourThumb = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromArgb(0xB8, LagoonDeep.R, LagoonDeep.G, LagoonDeep.B)), RenderTransform = new TranslateTransform() }; Canvas.SetLeft(tourThumb, 2); Canvas.SetTop(tourThumb, 2); c.Children.Add(tourThumb);
        for (int i = 0; i < AllPages.Length; i++)
        {
            var p = new Path { Data = IconOf(AllPages[i]), Stretch = Stretch.Uniform, Width = 17, Height = 17, Fill = new SolidColorBrush(i == 0 ? Lagoon : Color.FromRgb(0xA3, 0xA3, 0xAA)) };
            Canvas.SetLeft(p, W * i + (W - 17) / 2); Canvas.SetTop(p, 13.5); c.Children.Add(p); tourTabs.Add(p);
        }
        tourPage = 0; s.Children.Add(c);
    }
    void TourSpin(int move)
    {
        if (!touring || tourAt != 1 || tourTabs.Count == 0) return;
        ((Path)tourTabs[tourPage]).Fill = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)); tourPage = (tourPage + move + AllPages.Length) % AllPages.Length; ((Path)tourTabs[tourPage]).Fill = new SolidColorBrush(Lagoon);
        ((TranslateTransform)tourThumb.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(44 * tourPage, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { Amplitude = .3, EasingMode = EasingMode.EaseOut } });
        tourText.Text = Lang.T("Ogni scatto è una sezione. Questa è ", "Each step is a section. This one is ") + PageName(AllPages[tourPage]) + "."; if (++tourSpins == 3) TourDone(null);
    }
    void DrawKeys(Grid s)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var all = new[] { new[] { "cerca", Lang.T("Cerca file e app", "Search files and apps"), KeyOr(searchKey, testDir != null ? Lang.T("Alt+Spazio", "Alt+Space") : null) }, new[] { "testo", Lang.T("Correggi un testo", "Fix some text"), prefs["scorciatoia.testi"] == null || prefs["scorciatoia.testi"] == "doppio" ? "Ctrl+Ctrl" : editKey.Name }, new[] { "chat", Lang.T("Chiedi all'AI", "Ask the AI"), KeyOr(chatKey, testDir != null ? "Ctrl+Alt+A" : null) } };
        foreach (var k in all)
        {
            var caps = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var cap in (k[2] ?? Lang.T("Spenta", "Off")).Split('+')) caps.Children.Add(new Border { Height = 28, MinWidth = 28, CornerRadius = new CornerRadius(7), Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(7, 0, 7, 1), Background = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), Child = new TextBlock { Text = cap, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center } });
            var pile = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; pile.Children.Add(caps); pile.Children.Add(new TextBlock { Text = k[1], FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0xC7, 0xC7, 0xCC)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });
            var card = new Border { Width = 142, Height = 82, CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(((SolidColorBrush)host.FindResource("Card")).Color), Margin = new Thickness(4, 0, 4, 0), Child = pile }; row.Children.Add(card); tourKeys[k[0]] = card; if (k[2] == null) card.Tag = "visto";
        }
        s.Children.Add(row);
    }
    // Durante la presentazione i tasti si accendono e basta. Vero = ci ha pensato lei
    bool TourKey(string what)
    {
        if (offering) { if (fetching) return true; CloseOffer(); return false; } if (tourWait) { EndTour(false); return false; } if (!touring) return false; Border c; if (tourAt != 2 || !tourKeys.TryGetValue(what, out c)) return true;
        c.Tag = "visto"; c.Background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(0xE0, 0x12, 0x46, 0x3B), TimeSpan.FromMilliseconds(160)));
        var z = new ScaleTransform(.94, .94); c.RenderTransformOrigin = new Point(.5, .5); c.RenderTransform = z; var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)) { EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut } }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        foreach (UIElement cap in ((StackPanel)((StackPanel)c.Child).Children[0]).Children) ((TextBlock)((Border)cap).Child).Foreground = new SolidColorBrush(Lagoon);
        bool all = true; foreach (var k in tourKeys.Values) all &= (string)k.Tag == "visto"; if (all) TourDone(Lang.T("Perfetto. Funzionano da qualsiasi finestra.", "Perfect. They work from any window.")); return true;
    }
    void DrawFile(Grid s)
    {
        tourZone = new Border { Width = 230, Height = 78, CornerRadius = new CornerRadius(18), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Background = new SolidColorBrush(Color.FromArgb(0x17, 0xFF, 0xFF, 0xFF)) }; var g = new Grid(); tourZone.Child = g;
        g.Children.Add(new Rectangle { RadiusX = 18, RadiusY = 18, Stroke = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)), StrokeThickness = 1.4, StrokeDashArray = new DoubleCollection { 4, 4 } });
        var f = Ink("FolderIcon", 26, new SolidColorBrush(Lagoon)); var t = new TranslateTransform(); f.RenderTransform = t; g.Children.Add(f); Loop(t, TranslateTransform.YProperty, 2.2, 0, 14, .7, 0, 1.6, 0, 2.2, 14);
        var o = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(2.2), RepeatBehavior = RepeatBehavior.Forever }; foreach (var k in new[] { new[] { 0, 0.0 }, new[] { .5, 1 }, new[] { 1.7, 1 }, new[] { 2.2, 0 } }) o.KeyFrames.Add(new LinearDoubleKeyFrame(k[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[0])))); f.BeginAnimation(OpacityProperty, o); s.Children.Add(tourZone);
    }
    void TourOver(bool on) { if (tourZone != null) tourZone.Background = new SolidColorBrush(on ? Color.FromArgb(0x3A, Lagoon.R, Lagoon.G, Lagoon.B) : Color.FromArgb(0x17, 0xFF, 0xFF, 0xFF)); }
    void TourDropped(int n)
    {
        if (!touring || tourAt != 3 || tourZone == null) return; TourOver(true); var g = (Grid)tourZone.Child; g.Children.RemoveAt(1); var v = new Grid { Width = 18, Height = 18, LayoutTransform = new ScaleTransform(1.7, 1.7), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(v); Verdict(v, true);
        TourDone(n == 1 ? Lang.T("Preso: lo trovi nella sezione Ripiano.", "Got it: it's in the Shelf section.") : Lang.T("Presi: li trovi nella sezione Ripiano.", "Got them: they're in the Shelf section."));
    }
    void DrawStart(Grid s)
    {
        var track = new Border { Width = 92, Height = 50, CornerRadius = new CornerRadius(25), Background = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var knob = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 0, 0, 0), Child = Ink("StartIcon", 18, new SolidColorBrush(LagoonDeep)) }; var t = new TranslateTransform(); knob.RenderTransform = t; track.Child = knob; s.Children.Add(track);
        t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(42, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(520), EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } });
        track.Background.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Lagoon, TimeSpan.FromMilliseconds(300)) { BeginTime = TimeSpan.FromMilliseconds(560) });
    }
    // Tre domande vere che si scrivono da sole: si capisce a cosa serve senza spiegarlo
    static readonly string[] TourAsks = { Lang.T("trova la bolletta di novembre", "find the November bill"), Lang.T("fai uno screenshot e dimmi cosa devo fare", "take a screenshot and tell me what to do"), Lang.T("unisci queste foto in un PDF", "merge these photos into a PDF") };
    void DrawAsk(Grid s)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 0) }; line.Children.Add(Ink("ChatIcon", 18, new SolidColorBrush(Lagoon)));
        var t = new TextBlock { FontSize = 15, Margin = new Thickness(12, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center }; line.Children.Add(t); var caret = new Rectangle { Width = 2, Height = 18, RadiusX = 1, RadiusY = 1, Fill = new SolidColorBrush(Lagoon), Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; line.Children.Add(caret);
        s.Children.Add(new Border { Width = 372, Height = 52, CornerRadius = new CornerRadius(26), Background = (Brush)host.FindResource("Card"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = line });
        int which = 0, n = 0, hold = 0; typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(38) };
        typing.Tick += delegate { if (hold > 0) { if (--hold == 0) { which = (which + 1) % TourAsks.Length; n = 0; t.Text = ""; } return; } n++; t.Text = TourAsks[which].Substring(0, Math.Min(n, TourAsks[which].Length)); if (n >= TourAsks[which].Length) hold = 42; }; typing.Start();
    }
    void StopTyping() { if (typing != null) typing.Stop(); typing = null; }
}
