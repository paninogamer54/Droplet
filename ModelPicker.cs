// Il selettore di chi risponde nella chat: sta dentro la barra. Scrivendo si filtrano i modelli.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;

partial class NotchWindow
{
    bool choosing; Service looking; string draft = "", pickError; int pickTurn, pickAt;
    readonly List<string> picks = new List<string>();
    // Alto quanto serve, da due a cinque righe; mentre filtri non balla
    double PickH
    {
        get { List<string> l; int n = looking != null && modelLists.TryGetValue(looking.Id, out l) ? l.Count : 1; return Math.Max(2, Math.Min(5, Math.Max(n, Ready().Count + 1))) * 30 + 46; }
    }

    // I servizi che puoi usare: quelli con la chiave e quelli sul PC
    List<Service> Ready()
    {
        return new List<Service>(Array.FindAll(Service.All, delegate(Service s) { return s.Local ? modelLists.ContainsKey(s.Id) || s == service || s.Id == "lmstudio" && (Ai.HasLmStudio || testDir != null) : ai.HasKey(s.Id); }));
    }

    void Choose(bool on)
    {
        if (on == choosing || on && asking != null) return;
        if (on && passing != null) return;
        choosing = on; var box = F<TextBox>("ChatBox");
        if (on) { draft = box.Text; looking = service; box.Text = ""; Look(service); }
        else { box.Text = draft; box.CaretIndex = draft.Length; }
        F<System.Windows.Media.RotateTransform>("ChipTurn").BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(on ? 180 : 0, TimeSpan.FromMilliseconds(200)));
        RefreshAi(); Retarget();
        if (testDir == null) box.Focus();
    }

    async void Look(Service s)
    {
        looking = s; pickError = null; pickAt = 0; DrawBrains(); DrawModels();
        if (s == null || modelLists.ContainsKey(s.Id)) return;
        int turn = ++pickTurn;
        try
        {
            var l = await Task.Run(async delegate { if (s.Local && !await ai.Awake(s, CancellationToken.None)) throw new AiError(s.Name + Lang.T(" non risponde", " isn't responding")); return await ai.Models(s, null, CancellationToken.None); });
            modelLists[s.Id] = l;
        }
        catch (AiError e) { if (turn == pickTurn) pickError = e.Message; }
        catch { if (turn == pickTurn) pickError = Lang.T("Non riesco a leggere i modelli", "Can't read the models"); }
        if (turn == pickTurn && choosing) { DrawBrains(); DrawModels(); }
    }

    static Border Row(double h, double r) { return new Border { Height = h, CornerRadius = new CornerRadius(r), Background = Brushes.Transparent, Cursor = Cursors.Hand }; }
    static void Lights(Border b, Func<bool> on)
    {
        b.MouseEnter += delegate { if (!on()) b.Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)); };
        b.MouseLeave += delegate { if (!on()) b.Background = Brushes.Transparent; };
    }

    void DrawBrains()
    {
        F<Grid>("Brains").Height = PickH - 12; if (chatting && choosing) Retarget();
        var list = F<StackPanel>("BrainList"); list.Children.Clear();
        foreach (var x in Ready())
        {
            var s = x; bool on = s == looking; var b = Row(30, 10);
            var g = new Grid { Margin = new Thickness(11, 0, 8, 0) };
            g.Children.Add(new TextBlock { Text = s.Name, FontSize = 13, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = new SolidColorBrush(on ? Colors.White : Color.FromRgb(0xB0, 0xB0, 0xB6)), VerticalAlignment = VerticalAlignment.Center });
            if (s.Local) g.Children.Add(new TextBlock { Text = "PC", FontSize = 10.5, Foreground = new SolidColorBrush(Color.FromRgb(0x6A, 0x6A, 0x70)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
            b.Child = g; if (on) b.Background = (Brush)host.FindResource("Card");
            Lights(b, delegate { return s == looking; });
            b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; F<TextBox>("ChatBox").Text = ""; Look(s); if (testDir == null) F<TextBox>("ChatBox").Focus(); };
            list.Children.Add(b);
        }
        var add = Row(30, 10); add.Child = new TextBlock { Text = Lang.T("+  Chiave", "+  Key"), FontSize = 13, Foreground = new SolidColorBrush(Lagoon), Margin = new Thickness(11, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        Lights(add, delegate { return false; }); add.ToolTip = Lang.T("Claude, OpenAI, Gemini, OpenRouter, Groq, Grok, Mistral o DeepSeek", "Claude, OpenAI, Gemini, OpenRouter, Groq, Grok, Mistral or DeepSeek");
        add.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Choose(false); EnterKey(true); };
        list.Children.Add(add);

        // In fondo: le poche cose che riguardano la conversazione
        F<TextBlock>("ThinkText").Visibility = looking != null && looking.Local ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("ThinkText").Text = ai.Think ? Lang.T("Ragiona: sì", "Reasoning: on") : Lang.T("Ragiona: no", "Reasoning: off");
        F<TextBlock>("ThinkText").Foreground = new SolidColorBrush(ai.Think ? Lagoon : Dim);
        F<TextBlock>("DropKey").Visibility = looking != null && !looking.Local ? Visibility.Visible : Visibility.Collapsed;
        F<TextBlock>("FreshTalk").Visibility = talk.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void DrawModels()
    {
        var list = F<StackPanel>("ModelList"); list.Children.Clear(); picks.Clear();
        List<string> all; string q = F<TextBox>("ChatBox").Text.Trim();
        if (looking == null) return;
        if (!modelLists.TryGetValue(looking.Id, out all)) { list.Children.Add(Quiet(pickError ?? Lang.T("Leggo i modelli…", "Reading the models…"), pickError != null)); return; }
        foreach (var m in all)
        {
            if (!Array.TrueForAll(q.Split(' '), delegate(string w) { return m.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0 || Short(m).IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0; })) continue;
            picks.Add(m); if (picks.Count == 60) break;
        }
        if (picks.Count == 0) { list.Children.Add(Quiet(Lang.T("Nessun modello con questo nome", "No model with this name"), false)); return; }
        if (q.Length == 0 && looking == service) pickAt = Math.Max(0, picks.IndexOf(model));
        pickAt = Math.Max(0, Math.Min(picks.Count - 1, pickAt));
        for (int i = 0; i < picks.Count; i++)
        {
            int n = i; var m = picks[i]; bool now = looking == service && m == model; var b = Row(30, 10);
            var g = new Grid { Margin = new Thickness(11, 0, 10, 0) };
            g.Children.Add(new TextBlock { Text = Short(m), FontSize = 13, Foreground = new SolidColorBrush(now ? Lagoon : Colors.White), FontWeight = now ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 22, 0) });
            if (now) g.Children.Add(new Path { Data = Geometry.Parse("M0,4 L3.2,7.2 L9.5,0.5"), Stroke = new SolidColorBrush(Lagoon), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center });
            b.Child = g; b.ToolTip = m; if (i == pickAt) b.Background = new SolidColorBrush(LagoonDeep);
            Lights(b, delegate { return n == pickAt; });
            b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Take(m); };
            list.Children.Add(b);
        }
        list.UpdateLayout();
        if (pickAt < list.Children.Count) ((FrameworkElement)list.Children[pickAt]).BringIntoView();
    }
    static TextBlock Quiet(string t, bool bad) { return new TextBlock { Text = t, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(11, 6, 8, 0), Foreground = new SolidColorBrush(bad ? Coral : Dim) }; }

    void Take(string m) { var s = looking; Choose(false); Use(s, m); }

    // Tastiera: frecce per scegliere, Tab per cambiare servizio, Invio per confermare
    bool PickKey(KeyEventArgs e)
    {
        if (!choosing) return false;
        if (e.Key == Key.Escape) Choose(false);
        else if (e.Key == Key.Enter) { if (pickAt < picks.Count) Take(picks[pickAt]); }
        else if (e.Key == Key.Down || e.Key == Key.Up) { pickAt += e.Key == Key.Down ? 1 : -1; int keep = pickAt; var q = F<TextBox>("ChatBox").Text; pickAt = Math.Max(0, Math.Min(picks.Count - 1, keep)); Move(); }
        else if (e.Key == Key.Tab) { var r = Ready(); if (r.Count > 0) Look(r[(r.IndexOf(looking) + 1) % r.Count]); }
        else return false;
        e.Handled = true; return true;
    }
    void Move()
    {
        var l = F<StackPanel>("ModelList").Children;
        for (int i = 0; i < l.Count; i++) { var b = l[i] as Border; if (b == null) return; b.Background = i == pickAt ? new SolidColorBrush(LagoonDeep) : (Brush)Brushes.Transparent; if (i == pickAt) b.BringIntoView(); }
    }

    void WireChoice()
    {
        F<TextBlock>("ThinkText").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; FlipThink(); DrawBrains(); };
        F<TextBlock>("FreshTalk").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Choose(false); NewTalk(); };
        F<TextBlock>("DropKey").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            e.Handled = true; var gone = looking; if (gone == null) return;
            ai.SetKey(gone.Id, null); modelLists.Remove(gone.Id);
            if (service == gone) { service = null; prefs["ai.modello"] = null; draft = ""; Choose(false); Retarget(); return; }
            Look(service);
        };
        F<ScrollViewer>("ModelScroll").PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; var v = (ScrollViewer)s; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .5); };
        F<ScrollViewer>("ModelScroll").ScrollChanged += delegate(object s, ScrollChangedEventArgs e) { var v = (ScrollViewer)s; bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; };
    }
}
