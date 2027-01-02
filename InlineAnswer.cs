// La risposta accanto al testo: scelto cosa farne, la goccia scende vicino a quello che avevi selezionato e li' scrive il risultato.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Point = System.Windows.Point;

partial class NotchWindow
{
    int seeks; Rect passSpot = Rect.Empty; // dov'era la selezione, in pixel. Si cerca mentre scegli cosa farne
    async void SeekSpot(IntPtr from) { int me = ++seeks; seeking = true; var r = await Occhi.Selection(from, 1500); if (me == seeks && Occhi.Lines.Count == 0) { var q = await Occhi.InPage(from, 2200); if (!q.IsEmpty) r = q; } if (me == seeks) { passSpot = r; seeking = false; } }
    bool seeking;
    Accanto beside;
    bool BesideOn { get { return prefs.On("testi.accanto") && (testDir == null || part == "26" || part == "25"); } }

    sealed class Accanto
    {
        public Goccia Drop; public string Source, Result, Error, Done; public IntPtr From; public bool OnlyCopy, CopyFirst; public Rect Spot; public bool Below = true; public double Edge, X;
        public CancellationTokenSource Running; public TextBlock Text, Head; public TextBox Box; public StackPanel Dots, Inside; public ScrollViewer Scroll; public Button Put, Take; public double W, H; public Job Last; public int Run;
    }

    static string DoneWord(Job j) { return j.Doing.StartsWith(Lang.T("Correggo", "Fixing")) ? Lang.T("Corretto", "Fixed") : j.Doing.StartsWith(Lang.T("Traduco", "Translating")) ? Lang.T("Tradotto", "Translated") : j.Doing.StartsWith(Lang.T("Riassumo", "Summarizing")) ? Lang.T("Riassunto", "Summarized") : Lang.T("Fatto", "Done"); }

    void StartBeside(Job job)
    {
        var a = new Accanto { Source = passage, From = passFrom, OnlyCopy = passOnlyCopy, CopyFirst = job.Copy || passOnlyCopy, Last = job }; double k = PxPerDip;
        StopChat(false); if (beside != null) EndBeside(false);
        // Senza un posto preciso si va dove si stava guardando: vicino al mouse
        if (passSpot.IsEmpty) { var m = Where(); a.Spot = new Rect(m.X - 10, m.Y - 12, 20, 24); } else a.Spot = new Rect(passSpot.X / k, passSpot.Y / k, passSpot.Width / k, passSpot.Height / k);
        StartGlow(a.From); beside = a; a.Drop = Born(delegate { }); a.Drop.Shade = .12; a.Drop.Veil = .8;
        a.Dots = Thinker(new Thickness(-3, 0, 9, 0));
        a.Head = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xC9, 0xCF)), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
        a.Box = new TextBox { FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, CaretBrush = new SolidColorBrush(Lagoon), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(-2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FocusVisualStyle = null };
        a.Text = new TextBlock { FontSize = 15, LineHeight = 21, TextWrapping = TextWrapping.Wrap };
        a.Scroll = new ScrollViewer { Content = a.Text, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(0, 5, 0, 0), MaxHeight = 232, Focusable = false };
        a.Scroll.ScrollChanged += delegate { bool more = a.Scroll.ScrollableHeight - a.Scroll.VerticalOffset > 2; if (more != (a.Scroll.OpacityMask != null)) a.Scroll.OpacityMask = more ? below : null; };
        var line = new Grid { Height = 20 }; line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition()); Grid.SetColumn(a.Head, 1); Grid.SetColumn(a.Box, 1); line.Children.Add(a.Dots); line.Children.Add(a.Head); line.Children.Add(a.Box);
        a.Inside = new StackPanel { Margin = new Thickness(20, 13, 20, 12) }; a.Inside.Children.Add(line); a.Inside.Children.Add(a.Scroll); // mai piu' alto della pillola piccola: altrimenti la goccia verrebbe ritagliata
        var face = new Grid { Background = Brushes.Transparent }; face.Children.Add(a.Inside);
        face.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (e.GetPosition(a.Inside).Y > 22) a.Drop.Hold(Where()); }; // si puo' spostare, se copre qualcosa
        a.Put = DropButton(Lang.T("Sostituisci", "Replace")); a.Put.Click += delegate { UseBeside(false); }; a.Take = DropButton(Lang.T("Copia", "Copy")); a.Take.Click += delegate { UseBeside(true); };
        a.Box.TextChanged += delegate { BesideHead(a); };
        a.Box.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (BesideKey(a, e.Key, Keyboard.Modifiers == ModifierKeys.Control)) e.Handled = true; };
        a.Drop.Put(a.Drop.Body, face, 0, 0); RunBeside(job); GiveKeys(a.Drop, a.Box, delegate { if (beside == a) EndBeside(false); });
    }
    bool BesideKey(Accanto a, Key key, bool ctrl)
    {
        if (a != beside) return false; var typed = a.Box.Text.Trim();
        if (key == Key.Escape) { if (a.Running != null && a.Result != null) { a.Running.Cancel(); a.Running = null; ShowBeside(a); } else EndBeside(true); }
        else if (key == Key.Enter) { if (a.Running != null) return true; if (typed.Length > 0) RunBeside(new Job { Doing = Lang.T("Ci penso…", "Thinking…"), How = typed }); else if (a.Result == null) RunBeside(a.Last); else UseBeside(a.CopyFirst); }
        else if (ctrl && key == Key.C && a.Box.SelectionLength == 0 && a.Result != null) UseBeside(true);
        else return false;
        return true;
    }

    void BesideHead(Accanto a)
    {
        bool busy = a.Running != null; a.Box.IsReadOnly = busy; a.Box.CaretBrush = a.Box.Text.Length > 0 ? new SolidColorBrush(Lagoon) : (Brush)Brushes.Transparent; // vuota, il cursore sembrerebbe una lineetta davanti alla scritta
        a.Head.Text = busy ? a.Last.Doing : a.Error != null ? Lang.T("Invio per riprovare, Esc per chiudere", "Enter to retry, Esc to close") : a.Done + Lang.T("  ·  scrivi per cambiare ancora", "  ·  type to change it again"); a.Head.Visibility = a.Box.Text.Length > 0 && !busy ? Visibility.Hidden : Visibility.Visible; a.Box.Visibility = busy ? Visibility.Hidden : Visibility.Visible;
        if (!busy && Live && keyed == a.Drop) a.Box.Focus();
    }

    // Quanto e' grande e dove sta: sotto la selezione se c'e' posto, altrimenti sopra. Mai sul testo
    void PlaceBeside(Accanto a, bool first)
    {
        bool small = a.Result == null && a.Error == null; double max = 440; a.Scroll.Visibility = small ? Visibility.Collapsed : Visibility.Visible; a.Text.Text = a.Error ?? (a.Result ?? "").Trim(); a.Text.Foreground = new SolidColorBrush(a.Error != null ? Coral : Colors.White);
        a.Text.TextWrapping = TextWrapping.NoWrap; a.Text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); double wide = small ? 190 : Math.Max(300, Math.Min(max, Math.Ceiling(a.Text.DesiredSize.Width) + 2)); a.Text.TextWrapping = TextWrapping.Wrap;
        a.Scroll.InvalidateMeasure(); a.Inside.Width = wide; a.Inside.Measure(new Size(wide + 40, double.PositiveInfinity)); a.W = wide + 40; a.H = small ? 46 : Math.Ceiling(a.Inside.DesiredSize.Height) + 2; var face = a.Drop.Body.Face; face.Width = a.W; face.Height = a.H; a.Drop.Body.FaceW = a.W; a.Drop.Body.FaceH = a.H;
        double bottom = small || a.Error != null ? 0 : 50, full = a.H + bottom, need = Math.Max(full, 190);
        if (first) { a.Below = a.Spot.Bottom + 14 + need < Floor.Height - 50 || a.Spot.Top - 14 - need < 44; a.Edge = a.Below ? Math.Min(a.Spot.Bottom + 14, Floor.Height - 60 - need) : a.Spot.Top - 14; a.X = a.Spot.X - 12; }
        double x = Math.Max(a.W / 2 + 12, Math.Min(Floor.Width - a.W / 2 - 12, a.X + a.W / 2)), y = a.Below ? a.Edge + a.H / 2 : a.Edge - bottom - a.H / 2;
        if (first) a.Drop.Body.Go(x, y, 95, 16); else if (!a.Drop.Held) a.Drop.Body.Go(x, y, 160, 21);
        a.Drop.Body.Size(a.W, a.H, small ? 23 : 26); Flow();
    }

    async void RunBeside(Job job)
    {
        var a = beside; if (a == null || a.Running != null) return; var me = a.Running = new CancellationTokenSource(); bool first = a.Run++ == 0; a.Last = job; a.Error = null; a.Box.Text = ""; if (glowing != null) glowing.Go(TextGlow.Phase.Work); a.Scroll.Opacity = .45;
        BesideHead(a); Think(a.Dots, true); if (first) PlaceBeside(a, true); foreach (var b in new[] { a.Put, a.Take }) b.IsEnabled = false;
        var s = service; var m = model; var source = a.Result ?? a.Source; string result = null, error = null; Late(a, me);
        try
        {
            result = await Task.Run(async delegate { if (s.Local && !await ai.Awake(s, me.Token)) throw new AiError(s.Name + Lang.T(" non risponde: aprilo e riprova", " isn't responding: open it and try again")); return await ai.Edit(s, m, source, job.How, me.Token); });
        }
        catch (OperationCanceledException) { } catch (AiError e) { error = e.Message; } catch (Exception) { error = Lang.T("Qualcosa è andato storto", "Something went wrong"); }
        if (a.Running != me || beside != a) return;
        a.Running = null; a.Error = error; if (result != null) { a.Result = result; a.Done = DoneWord(job); if (job.Copy) a.CopyFirst = true; }
        if (glowing != null) glowing.Go(TextGlow.Phase.Wait);
        ShowBeside(a); if (result != null) ((Mascot)a.Dots.Children[0]).Cheer(); if (result != null) Unveil(a.Text, a.Inside.Width, Math.Min(232, a.Text.DesiredSize.Height));
    }
    async void Late(Accanto a, CancellationTokenSource me) { await Task.Delay(9000); if (beside == a && a.Running == me) a.Head.Text = Lang.T("Ci mette un po'… Esc la ferma", "Taking a while… Esc stops it"); }

    async void ShowBeside(Accanto a)
    {
        foreach (var b in new[] { a.Put, a.Take }) b.IsEnabled = true; a.Scroll.Opacity = 1; Think(a.Dots, false); BesideHead(a); a.Scroll.ScrollToTop(); PlaceBeside(a, false); Fade(a.Inside, 1, 200, 60);
        var g = a.Drop; bool want = a.Result != null && a.Error == null; if (!want) { if (g.Left.On) g.DropButtons(); return; }
        double half = (a.W - 8) / 2, x = g.Body.X.Target, y = g.Body.Y.Target + a.H / 2 + 30; var one = a.CopyFirst ? a.Take : a.Put; var two = a.CopyFirst ? a.Put : a.Take; bool alone = a.OnlyCopy;
        g.Each = delegate
        {
            // I pulsanti seguono il corpo, anche se lo si trascina
            double bx = g.Held ? g.Body.X.X : g.Body.X.Target, by = (g.Held ? g.Body.Y.X : g.Body.Y.Target) + a.H / 2 + 30; if (g.Home || !g.Left.On) return;
            if (g.Left.W.Target > 30) { double d = alone ? 0 : half / 2 + 4; g.Left.X.Target = bx - d; g.Left.Y.Target = by; g.Right.X.Target = bx + d; g.Right.Y.Target = by; if (g.Held) foreach (var p in new[] { g.Left, g.Right }) { p.Stiff = 620; p.Drag = 44; } else foreach (var p in new[] { g.Left, g.Right }) { p.Stiff = 190; p.Drag = 19; } }
        };
        if (g.Left.On) { SizeButtons(a, half, alone); Flow(); return; }
        await Task.Delay(testSlow > 0 ? testSlow : 170); if (beside != a || g.Home || a.Running != null) return;
        Lit(one, true, false); if (!alone) Lit(two, false, false); g.Left.Ink = 1; g.Right.Ink = 0; x = g.Body.X.Target; y = g.Body.Y.Target + a.H / 2 + 30; double off = half / 2 + 4;
        g.Bud(g.Left, one, x - (alone ? 0 : off), x - (alone ? 0 : off), y, alone ? a.W : half, 40); if (!alone) g.Bud(g.Right, two, x + off, x + off, y, half, 40); Flow();
        await Task.Delay(testSlow > 0 ? testSlow : 210); if (beside != a || g.Home) return; g.Part(); SizeButtons(a, half, alone); Flow();
    }
    int testSlow;
    static void SizeButtons(Accanto a, double half, bool alone) { var g = a.Drop; foreach (var p in new[] { g.Left, g.Right }) if (p.On) { double w = alone ? a.W : half; p.Size(w, 40, 20); p.Face.Width = p.FaceW = w; } }

    async void UseBeside(bool copy)
    {
        var a = beside; if (a == null || a.Result == null || a.Running != null) return;
        if (!copy) { await KeysUp(); if (beside != a) return; }
        if (!copy && !a.OnlyCopy && glowing != null) glowing.Go(TextGlow.Phase.Cover); EndBeside(true); if (copy || a.OnlyCopy) CopyOut(a.Result); else await PasteInto(a.Result, a.From);
    }
    void EndBeside(bool giveBack)
    {
        var a = beside; if (a == null) return; beside = null; if (a.Running != null) { a.Running.Cancel(); a.Running = null; } Think(a.Dots, false); TakeKeysBack(giveBack ? a.From : IntPtr.Zero); a.Drop.Return(); if (glowing != null && glowing.Now != TextGlow.Phase.Cover) EndGlow(false);
    }
}
