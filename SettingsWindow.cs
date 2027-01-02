// Le impostazioni: un pezzo della notch si stacca, scivola a destra e si apre in una finestra di vetro. A sinistra i gruppi e la ricerca, a destra le righe.
// E' una goccia come le altre: si trascina, e chiusa torna nella notch.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.Windows.Shapes.Path;

// Scorre morbida: la rotellina sposta la meta, il contenuto la insegue
sealed class SlideView : ScrollViewer
{
    static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(SlideView), new PropertyMetadata(0.0, delegate(DependencyObject d, DependencyPropertyChangedEventArgs e) { ((SlideView)d).ScrollToVerticalOffset((double)e.NewValue); }));
    double to;
    public SlideView() { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; Focusable = false; }
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) { e.Handled = true; Slide(to - e.Delta * .8, 260); }
    public void Slide(double y, int ms)
    {
        to = Math.Max(0, Math.Min(ScrollableHeight, y));
        BeginAnimation(AtProperty, new DoubleAnimation(VerticalOffset, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    public void Top() { to = 0; BeginAnimation(AtProperty, null); ScrollToVerticalOffset(0); }
}

partial class NotchWindow
{
    sealed class Panel_
    {
        public Goccia Drop; public double W, H, Clock, Begun = -1, Cut = -1, Shut = -1; public bool Tall, Wide, Left_; // Begun: esce; Cut: il collo ha ceduto; Left_: la notch si e' richiusa
        public IntPtr From; public FrameworkElement Face;
        public Border Mark; public TranslateTransform MarkAt = new TranslateTransform(); public readonly List<Path> Icons = new List<Path>(); public readonly List<TextBlock> Names = new List<TextBlock>();
        public TextBlock Title; public SlideView View; public TextBox Find; public TextBlock FindHint; public Mascot Pet;
    }
    Panel_ panel; string lastPage = "Music";
    bool SettingsOpen { get { return panel != null && panel.Shut < 0 && !panel.Drop.Home; } }

    const double SideW = 206, Edge = 10, RowGap = 4;
    static SolidColorBrush White_(double a) { return new SolidColorBrush(Color.FromArgb((byte)(a * 255), 255, 255, 255)); }
    static readonly Color Hushed = Color.FromArgb(0xA8, 255, 255, 255);

    // ---------- Aprirla e chiuderla ----------

    void OpenSettings(int group, Setting show = null)
    {
        if (group < 0) group = settingsGroup < 0 ? 0 : settingsGroup;
        if (SettingsOpen) { panel.Find.Text = ""; ShowSettings(group, show); return; }
        if (panel != null) return; // sta ancora rientrando
        BuildStage(); var s = Grab.Screen; var narrow = testDir == null ? null : Environment.GetEnvironmentVariable("DROPLET_STRETTA"); double fw = narrow != null ? Middle + double.Parse(narrow) / 2 : s.Width / PxPerDip, fh = s.Height / PxPerDip;
        var p = new Panel_ { From = Native.GetForegroundWindow() }; panel = p;
        // A destra della notch aperta. Se lo schermo e' stretto si restringe un po', poi le passa sotto
        double left = Middle + OpenW / 2 + 22; p.W = Math.Min(780, fw - left - 14); if (p.W < 620) { p.W = Math.Min(620, fw - 28); left = fw - p.W - 14; }
        double top_ = left < Middle + 100 ? 46 : 14; p.H = Math.Min(560, fh - top_ - 60);

        var g = p.Drop = Born(delegate { PanelGone(p); });
        g.Shade = .5; g.Veil = 1; g.Big = true; g.Room(p.W, p.H); g.Body.Born(Middle, 15, 8); g.Body.Size(16, 16, 8); g.Body.Go(Middle, 15, 150, 17);
        g.Each = delegate(Goccia d) { StepPanel(p, left, top_); };
        // La notch resta aperta, con scritto dove stai andando: la finestra le esce dal fianco
        if (searching) StopSearch(true); if (chatting) StopChat(true); ShowAll(false); SelectPage("Settings"); holdUntil = DateTime.Now.AddSeconds(4); SetOpen(true);
        p.Face = PanelFace(p); ShowSettings(group, show);
    }
    static async void Soon(int ms, Action a) { await System.Threading.Tasks.Task.Delay(ms); a(); }

    void StepPanel(Panel_ p, double left, double top_)
    {
        var b = p.Drop.Body; var n = p.Drop.Left; double now = Environment.TickCount / 1000.0; if (p.Clock == 0) p.Clock = now;
        p.Drop.Stretch = Math.Min(1, 46 / Math.Max(b.W.X, b.H.X)); // in corsa si allunga, ma una finestra grande solo di un soffio
        double edge = Middle + NotchHalf, y = Math.Min(62, NotchBottom * .45);
        if (p.Begun < 0 && p.Shut < 0)
        {
            bool ready = open && !Tall && h.X > OpenH * .9 && w.X > OpenW * .94; if (!ready && now - p.Clock < .7) return;
            p.Begun = now; b.Born(edge - 36, y, 34); b.Size(84, 92, 38); b.Go(Math.Max(edge, left) + 40, y, 200, 21); n.Born(edge, y, 30);
        }
        double t_ = now - p.Begun;
        // Prima scende lunga, poi si allarga
        if (!p.Tall && p.Shut < 0 && t_ > .1) { p.Tall = true; double slim = Math.Min(190, p.W); b.Size(slim, p.H * .8, 30); b.Go(left + slim / 2, top_ + p.H * .4, 190, 22); }
        if (!p.Wide && p.Shut < 0 && t_ > .2)
        {
            p.Wide = true; p.Drop.Put(b, p.Face, p.W, p.H); b.Show = 1; b.Corner = true;
            b.Size(p.W, p.H, 30); b.Go(left + p.W / 2, top_ + p.H / 2, 230, 23);
            Soon(330, delegate { if (panel == p && p.Shut < 0 && !p.Drop.Dead) { GiveKeys(p.Drop, p.Find, null); if (p.Drop.Lens != null) p.Drop.Lens.Idle = 250; } });
        }
        // Il collo che la lega alla notch si assottiglia e cede
        if (p.Cut < 0 && p.Begun >= 0)
        {
            double thin = 30 * (1 - Ease_(.10, .40, t_)), side = b.X.X - b.W.X;
            if (thin < 1.6 || p.Shut >= 0) { p.Cut = now; n.On = false; p.Drop.Neck = .5; }
            else { n.X.X = n.X.Target = (edge + side) / 2; n.Y.X = n.Y.Target = y; n.W.X = n.W.Target = Math.Max(8, (side - edge) / 2 + 16); n.H.X = n.H.Target = n.R.X = n.R.Target = thin; }
        }
        if (p.Cut >= 0 && !p.Left_) { p.Left_ = true; LeaveNotch(); } p.Drop.Awake = !p.Left_ || p.Shut >= 0;
        if (p.Shut >= 0)
        {
            b.Show = Math.Max(0, b.Show - .17); double t = now - p.Shut;
            if (t > .2 && !p.Drop.Home) p.Drop.Return(120);
        }
    }

    // Fatto il suo, la notch torna piccola e alla sezione di prima
    void LeaveNotch()
    {
        if (page != "Settings" || Tall) return; hover = false; holdUntil = DateTime.MinValue; enteredAt = DateTime.Now.AddSeconds(1.2); SetOpen(false);
        if (Array.IndexOf(Pages, lastPage) >= 0) Soon(260, delegate { if (!open && page == "Settings") SelectPage(lastPage); });
    }

    void CloseSettings()
    {
        var p = panel; if (p == null || p.Shut >= 0 || p.Drop.Home) return;
        p.Shut = Environment.TickCount / 1000.0; p.Face.IsHitTestVisible = false; var b = p.Drop.Body;
        // Si raccoglie verso il suo angolo piu' vicino alla notch, poi ci torna
        double x = b.X.X + (b.X.X > Middle ? -1 : 1) * Math.Max(0, b.W.X - 44), y = b.Y.X - Math.Max(0, b.H.X - 44); b.Size(72, 72, 36); b.Go(x, y, 230, 25); Flow(); LetKeys(p);
    }
    void LetKeys(Panel_ p)
    {
        if (!Live || stageHwnd == IntPtr.Zero) return; var front = Native.GetForegroundWindow(); // se si e' gia' passati ad altro, non si riporta indietro nessuno
        TakeKeysBack(front == stageHwnd && p.From != hwnd && p.From != stageHwnd ? p.From : IntPtr.Zero);
    }
    void PanelGone(Panel_ p)
    {
        if (panel != p) return; if (p.Shut < 0) LetKeys(p); panel = null;
        foreach (var s in settings) { s.Row = null; s.Fresh = s.Spread = null; }
    }

    // ---------- La finestra ----------

    FrameworkElement PanelFace(Panel_ p)
    {
        var all = new Grid { Width = p.W, Height = p.H, Background = Brushes.Transparent };
        all.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (p.Shut < 0) { p.Drop.Hold(Where()); e.Handled = true; } };
        all.PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; if (p.Find.Text.Length > 0) p.Find.Text = ""; else CloseSettings(); }
            else if ((e.Key == Key.Down || e.Key == Key.Up) && p.Find.Text.Length == 0) { e.Handled = true; ShowSettings((settingsGroup + (e.Key == Key.Down ? 1 : GroupNames.Length - 1)) % GroupNames.Length); }
            else if (e.Key == Key.Enter && p.Find.Text.Length > 0) { e.Handled = true; var l = Found(p.Find.Text); if (l.Count > 0) { var one = l[0]; p.Find.Text = ""; ShowSettings(one.Group, one); } }
        };

        // A sinistra
        var side = new Grid { Width = SideW, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(Edge, 0, 0, 0) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 21, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        brand.Children.Add(new Path { Data = Icon("DropTile"), Width = 13, Height = 18, Stretch = Stretch.Uniform, Fill = new SolidColorBrush(Lagoon), VerticalAlignment = VerticalAlignment.Center });
        brand.Children.Add(new TextBlock { Text = Lang.T("Impostazioni", "Settings"), FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 1) }); side.Children.Add(brand);

        var find = new Border { Height = 34, CornerRadius = new CornerRadius(17), Background = White_(.10), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 58, 8, 0), Cursor = Cursors.IBeam }; var inside = new Grid();
        inside.Children.Add(new Path { Data = Icon("SearchIcon"), Width = 12, Height = 12, Stretch = Stretch.Uniform, Fill = new SolidColorBrush(Hushed), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(13, 0, 0, 0), IsHitTestVisible = false });
        p.FindHint = new TextBlock { Text = Lang.T("Trova un'impostazione", "Find a setting"), FontSize = 12.5, Foreground = new SolidColorBrush(Hushed), Margin = new Thickness(33, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        p.Find = new TextBox { FontSize = 12.5, Foreground = Brushes.White, CaretBrush = new SolidColorBrush(Lagoon), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(31, 0, 10, 1), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 40, FocusVisualStyle = null, SelectionBrush = new SolidColorBrush(Lagoon) };
        p.Find.PreviewMouseLeftButtonDown += delegate { if (keyed != p.Drop) GiveKeys(p.Drop, p.Find, null); };
        find.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; GiveKeys(p.Drop, p.Find, null); };
        p.Find.TextChanged += delegate { p.FindHint.Visibility = p.Find.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; if (p.Find.Text.Trim().Length > 0) ShowFound(p.Find.Text); else ShowSettings(settingsGroup); };
        inside.Children.Add(p.FindHint); inside.Children.Add(p.Find); find.Child = inside; side.Children.Add(find);

        var nav = new Grid { Margin = new Thickness(0, 106, 8, 0), VerticalAlignment = VerticalAlignment.Top };
        p.Mark = new Border { Height = 38, CornerRadius = new CornerRadius(12), Background = White_(.12), VerticalAlignment = VerticalAlignment.Top, RenderTransform = p.MarkAt, IsHitTestVisible = false };
        p.Mark.Child = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Lagoon), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 0, 0) }; nav.Children.Add(p.Mark);
        var list = new StackPanel(); nav.Children.Add(list);
        for (int i = 0; i < GroupNames.Length; i++)
        {
            int g = i; var ic = new Path { Data = Icon(GroupIcons[i]), Width = 15, Height = 15, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center }; var name = new TextBlock { Text = GroupNames[i], FontSize = 13.5, Margin = new Thickness(12, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center };
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 0, 0, 0) }; line.Children.Add(ic); line.Children.Add(name); p.Icons.Add(ic); p.Names.Add(name);
            var b = new Border { Height = 38, Margin = new Thickness(0, 0, 0, 2), CornerRadius = new CornerRadius(12), Background = White_(0), Child = line }; Press(b, 0, .07, delegate { if (p.Find.Text.Length > 0) { settingsGroup = g; p.Find.Text = ""; } else if (settingsGroup != g) ShowSettings(g); }); list.Children.Add(b);
        }
        side.Children.Add(nav); all.Children.Add(side);

        // A destra: un foglio piu' scuro, su cui si legge bene qualunque cosa ci sia dietro
        var sheet = new Border { CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromArgb(0x8C, 0, 0, 0)), Margin = new Thickness(SideW + Edge, Edge, Edge, Edge) }; var body = new Grid(); sheet.Child = body;
        p.Title = new TextBlock { FontFamily = (FontFamily)host.FindResource("Display"), FontSize = 26, FontWeight = FontWeights.SemiBold, Margin = new Thickness(24, 20, 0, 0), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left }; body.Children.Add(p.Title);
        var v = p.View = new SlideView { Margin = new Thickness(18, 70, 18, 0) }; v.ScrollChanged += delegate { bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; }; body.Children.Add(v);
        var shut = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = White_(.10), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 16, 16, 0), ToolTip = Lang.T("Chiudi", "Close") };
        shut.Child = new Path { Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"), Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Press(shut, .10, .22, CloseSettings); body.Children.Add(shut); all.Children.Add(sheet); return all;
    }

    // Un riquadro che si puo' premere: si schiarisce sotto il mouse e agisce quando si lascia
    static void Press(Border b, double rest, double over, Action click)
    {
        bool down = false; Action<double> to = delegate(double a) { var c = b.Background as SolidColorBrush; if (c == null || c.IsFrozen) return; c.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb((byte)(a * 255), 255, 255, 255), TimeSpan.FromMilliseconds(110))); };
        b.MouseEnter += delegate { to(over); }; b.MouseLeave += delegate { down = false; to(rest); };
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { down = true; to(over * 1.5); e.Handled = true; };
        b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (!down) return; down = false; to(over); click(); };
    }

    void ShowSettings(int g, Setting show = null)
    {
        int was = settingsGroup; settingsGroup = g; var p = panel; if (p == null) return;
        p.Title.Text = GroupNames[g]; MarkGroup(p, g, was >= 0 && p.Wide);
        var page_ = new StackPanel { Margin = new Thickness(0, 0, 0, 26) }; if (g == GroupNames.Length - 1) page_.Children.Add(Hero(p));
        foreach (var s in settings) { s.Row = null; s.Fresh = null; if (s.Group == g) page_.Children.Add(RowOf(s)); }
        TurnPage(p, page_); RefreshSettings();
        if (show != null) Soon(p.Wide ? 60 : 620, delegate { if (show.Row == null || panel != p) return; p.View.UpdateLayout(); double y = show.Row.TranslatePoint(new Point(0, 0), page_).Y; if (y + show.Row.ActualHeight > p.View.ViewportHeight - 40) p.View.Slide(y - 90, 320); Flash(show.Row); });
    }
    void MarkGroup(Panel_ p, int g, bool move)
    {
        for (int i = 0; i < p.Icons.Count; i++) { p.Icons[i].Fill = i == g ? new SolidColorBrush(Lagoon) : White_(.78); p.Names[i].Foreground = i == g ? Brushes.White : White_(.82); p.Names[i].FontWeight = i == g ? FontWeights.SemiBold : FontWeights.Normal; }
        Fade(p.Mark, g < 0 ? 0 : 1, 120, 0); if (g < 0) return;
        if (move) p.MarkAt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(g * 40, TimeSpan.FromMilliseconds(300)) { EasingFunction = new BackEase { Amplitude = .28, EasingMode = EasingMode.EaseOut } }); else { p.MarkAt.BeginAnimation(TranslateTransform.YProperty, null); p.MarkAt.Y = g * 40; }
    }
    // La pagina nuova sale e si accende, come nelle impostazioni di Windows
    static void TurnPage(Panel_ p, FrameworkElement now)
    {
        p.View.Top(); p.View.Content = now; if (!p.Wide) return; var t = new TranslateTransform(); now.RenderTransform = t; now.Opacity = 0; Fade(now, 1, 190, 0);
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(22, 0, TimeSpan.FromMilliseconds(330)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } });
    }

    List<Setting> Found(string q)
    {
        q = Plain(q.Trim()); var l = new List<KeyValuePair<double, Setting>>(); foreach (var s in settings) { double m = Match(Plain(s.Name), Plain((s.Words ?? "") + " " + (s.Note ?? "") + " " + GroupNames[s.Group]), q); if (m > 0) l.Add(new KeyValuePair<double, Setting>(m, s)); }
        l.Sort(delegate(KeyValuePair<double, Setting> a, KeyValuePair<double, Setting> b) { int c = b.Key.CompareTo(a.Key); return c != 0 ? c : settings.IndexOf(a.Value).CompareTo(settings.IndexOf(b.Value)); }); return l.ConvertAll(delegate(KeyValuePair<double, Setting> x) { return x.Value; });
    }
    // Le righe trovate si usano gia' da qui
    void ShowFound(string q)
    {
        var p = panel; if (p == null) return; var l = Found(q); var page_ = new StackPanel { Margin = new Thickness(0, 0, 0, 26) }; foreach (var s in settings) { s.Row = null; s.Fresh = null; }
        p.Title.Text = l.Count > 0 ? Lang.T("Trovate", "Results") : Lang.T("Niente con questo nome", "Nothing by that name"); foreach (var s in l) page_.Children.Add(RowOf(s)); MarkGroup(p, -1, false);
        p.View.Top(); p.View.Content = page_; RefreshSettings();
    }

    // In cima a Informazioni: la mascotte ti guarda
    FrameworkElement Hero(Panel_ p)
    {
        var g = new Grid { Height = 124, Margin = new Thickness(0, 0, 0, 10) }; var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(22, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var pet = p.Pet = new Mascot { Width = 62, Height = 80 }; pet.Look = delegate { var c = Where(); var o = pet.TranslatePoint(new Point(pet.ActualWidth / 2, pet.ActualHeight * .7), floor); return new Point(c.X - o.X, c.Y - o.Y); }; line.Children.Add(pet);
        var words = new StackPanel { Margin = new Thickness(24, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(new TextBlock { Text = "Droplet", FontFamily = (FontFamily)host.FindResource("Display"), FontSize = 30, FontWeight = FontWeights.SemiBold });
        words.Children.Add(new TextBlock { Text = Version, FontSize = 14, Foreground = new SolidColorBrush(Hushed), Margin = new Thickness(1, 1, 0, 0) }); line.Children.Add(words); g.Children.Add(line); return g;
    }

    // ---------- Le righe ----------

    FrameworkElement RowOf(Setting s)
    {
        var row = new Border { CornerRadius = new CornerRadius(14), Background = White_(.07), Margin = new Thickness(0, 0, 0, RowGap), MinHeight = s.Note == null ? 50 : 60 }; s.Row = row;
        var head = new Grid { MinHeight = s.Note == null ? 50 : 60, Background = Brushes.Transparent }; var icon = new Path { Data = Icon(s.Shape), Width = 16, Height = 16, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) }; head.Children.Add(icon); head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var words = new StackPanel { Margin = new Thickness(50, 7, 12, 8), VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(new TextBlock { Text = s.Name, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        TextBlock note = null; if (s.Note != null) { note = new TextBlock { Text = s.Note, FontSize = 12, Foreground = new SolidColorBrush(Hushed), Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }; words.Children.Add(note); } head.Children.Add(words); int kids = head.Children.Count;
        var hold = new StackPanel(); hold.Children.Add(head); row.Child = hold; Action paint = null;

        if (s.Flip != null)
        {
            var knob = new TranslateTransform(); var track = new Border { Width = 42, Height = 24, CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0), IsHitTestVisible = false, Background = White_(.18) };
            track.Child = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0), RenderTransform = knob }; head.Children.Add(track); bool? shown = null;
            paint = delegate
            {
                bool on = s.On(); if (shown == on) return; int ms = shown == null ? 0 : 220; shown = on;
                knob.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(on ? 18 : 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } });
                ((SolidColorBrush)track.Background).BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(on ? Color.FromRgb(0x2B, 0xC9, 0xA3) : Color.FromArgb(0x38, 255, 255, 255), TimeSpan.FromMilliseconds(ms)));
                icon.Fill = on ? new SolidColorBrush(Lagoon) : White_(.45);
            };
            Press(row, .07, .12, delegate { s.Flip(); RefreshSettings(); });
        }
        else if (s.Options != null)
        {
            var value = new TextBlock { FontSize = 13, Foreground = White_(.85), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 42, 1), IsHitTestVisible = false }; head.Children.Add(value);
            var turn = new RotateTransform(); head.Children.Add(new Path { Data = Geometry.Parse("M0,0 L4.5,4.5 L9,0"), Stroke = White_(.7), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 20, 0), RenderTransform = turn, RenderTransformOrigin = new Point(.5, .5), IsHitTestVisible = false });
            var list = new StackPanel { Height = 0, ClipToBounds = true, Opacity = 0 }; hold.Children.Add(list); var dots = new List<Border>(); var texts = new List<TextBlock>(); var busy = -1; bool spread_ = false; double full = s.Options.Length * 40 + 8;
            s.Spread = delegate
            {
                spread_ = !spread_; busy = -1; paint(); var d = TimeSpan.FromMilliseconds(spread_ ? 300 : 230); var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var grow = new DoubleAnimation(spread_ ? full : 0, d) { EasingFunction = ease }; if (spread_) grow.Completed += delegate { if (spread_ && panel != null && s.Row == row) { double y = row.TranslatePoint(new Point(0, row.ActualHeight), panel.View).Y; if (y > panel.View.ViewportHeight - 30) panel.View.Slide(panel.View.VerticalOffset + y - panel.View.ViewportHeight + 44, 240); } };
                list.BeginAnimation(HeightProperty, grow); Fade(list, spread_ ? 1 : 0, spread_ ? 200 : 110, spread_ ? 60 : 0); turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(spread_ ? 180 : 0, d) { EasingFunction = ease });
            };
            for (int i = 0; i < s.Options.Length; i++)
            {
                int n = i; var line = new Grid(); var ring = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1.6), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) }; dots.Add(ring); line.Children.Add(ring);
                var t = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(38, 0, 0, 1) }; texts.Add(t); line.Children.Add(t);
                var o = new Border { Height = 38, CornerRadius = new CornerRadius(11), Background = White_(0), Margin = new Thickness(40, 0, 8, 2), Child = line }; list.Children.Add(o);
                Press(o, 0, .08, delegate { if (!s.Pick(n)) { busy = n; paint(); return; } busy = -1; RefreshSettings(); if (spread_) Soon(170, delegate { if (spread_) s.Spread(); }); });
            }
            paint = delegate
            {
                int at = s.At(); value.Text = at < 0 ? Lang.T("Tasti occupati", "Keys in use") : s.Options[at]; icon.Fill = s.On == null || s.On() ? new SolidColorBrush(Lagoon) : White_(.45);
                for (int i = 0; i < dots.Count; i++) { dots[i].BorderBrush = i == at ? new SolidColorBrush(Lagoon) : White_(.35); dots[i].Child = i == at ? new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Lagoon), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null; texts[i].Text = s.Options[i] + (i == busy ? Lang.T("  li usa già un altro programma", "  already used by another app") : ""); texts[i].Foreground = i == busy ? new SolidColorBrush(Coral) : i == at ? Brushes.White : White_(.82); }
            };
            // Si apre toccando la riga, non le scelte
            Press(row, .07, .10, delegate { s.Spread(); });
        }
        else
        {
            icon.Fill = new SolidColorBrush(Lagoon); var label = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
            var b = new Border { Height = 32, MinWidth = 84, Padding = new Thickness(18, 0, 18, 0), CornerRadius = new CornerRadius(16), Background = White_(.14), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Child = label }; Press(b, .14, .24, delegate { s.Do(); RefreshSettings(); }); head.Children.Add(b);
            row.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; }; paint = delegate { label.Text = s.Button_(); };
        }
        for (int i = kids; i < head.Children.Count; i++) Grid.SetColumn(head.Children[i], 1);
        s.Fresh = delegate { paint(); if (note != null && s.Say != null) note.Text = s.Say(); }; return row;
    }

    void RefreshSettings() { if (panel != null) foreach (var s in settings) if (s.Fresh != null) s.Fresh(); }
    void Flash(Border b)
    {
        if (b == null) return; var c = b.Background as SolidColorBrush; if (c == null) return;
        c.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Color.FromArgb(0x70, 0x4D, 0xE8, 0xC2), Color.FromArgb(18, 255, 255, 255), TimeSpan.FromMilliseconds(1200)) { BeginTime = TimeSpan.FromMilliseconds(120) });
    }
}
