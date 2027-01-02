// La chat con le AI e lo stato degli agenti, dentro la notch.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class NotchWindow
{
    const double ChatMax = 290; // la pillola si allunga, ma non troppo: il resto si scorre
    Ai ai; Service service; string model;
    readonly List<Turn> talk = new List<Turn>();
    readonly Dictionary<string, List<string>> modelLists = new Dictionary<string, List<string>>();
    readonly Shortcut chatKey = new Shortcut(5, "AGI");
    CancellationTokenSource asking; string question; // la domanda in attesa di risposta
    bool chatting, unread, enteringKey, checking; Service keyOwner; int keyTurn;

    bool Writing { get { return searching || chatting; } } // la notch ha la tastiera
    double ChatHeight
    {
        get
        {
            if (enteringKey) return BarH;
            if (choosing) return BarH + PickH;
            if (plan != null && passage == null) { var p = F<StackPanel>("PlanBox"); p.Measure(new Size(436, double.PositiveInfinity)); return BarH + p.DesiredSize.Height + 14; }
            if (service == null) return BarH + 22;
            if (passage != null) return EditHeight;
            if (talk.Count == 0) return BarH;
            var l = F<StackPanel>("ChatLog");
            l.Measure(new Size(436, double.PositiveInfinity));
            return BarH + Math.Min(ChatMax, l.DesiredSize.Height) + 16;
        }
    }

    void BuildChat()
    {
        ai = new Ai(testDir != null ? null : DataFile("ai.dat"));
        var saved = (prefs["ai.modello"] ?? "").Split(new[] { '|' }, 2);
        if (saved.Length == 2) { service = Service.Get(saved[0]); model = saved[1]; }
        if (service != null && !service.Local && !ai.HasKey(service.Id)) service = null;
        foreach (var n in new[] { "ChatScroll", "Brains", "Passage", "PlanBox" }) F<FrameworkElement>(n).Visibility = Visibility.Collapsed; // li accende Swap, uno alla volta
        var box = F<TextBox>("ChatBox"); var key = F<PasswordBox>("KeyBox");
        box.TextChanged += delegate { ChatGhost(); if (box.Text.Length > 0) F<Border>("ChatBack").Visibility = Visibility.Collapsed; if (passLang && passage != null) { langAt = 0; DrawLangs(); } if (choosing) { pickAt = 0; DrawModels(); } };
        box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (plan != null && (e.Key == Key.Enter || e.Key == Key.Escape)) { e.Handled = true; plan.Answer.TrySetResult(e.Key == Key.Enter); return; }
            if (PickKey(e)) return;
            if (passage != null) { EditKeys(e); return; }
            if (e.Key == Key.Enter) { e.Handled = true; AskAi(box.Text); }
            else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && asking == null && PasteShot()) e.Handled = true;
            else if (e.Key == Key.Back && shot != null && box.Text.Length == 0) { e.Handled = true; Attach(null); }
            else if (e.Key == Key.Escape) { e.Handled = true; if (asking != null) StopAsking(); else StopChat(true); }
            else if (e.Key == Key.Up && box.Text.Length == 0 && CanResume) { e.Handled = true; Resume(); }
            else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && box.Text.Length == 0 && talk.Count > 0 && undoLast != null) { e.Handled = true; undoLast(); }
            else if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; NewTalk(); }
            else if (e.Key == Key.PageDown || e.Key == Key.PageUp) { e.Handled = true; var v = F<ScrollViewer>("ChatScroll"); v.ScrollToVerticalOffset(v.VerticalOffset + (e.Key == Key.PageDown ? 180 : -180)); }
        };
        key.PasswordChanged += delegate { keyTurn++; checking = false; keyOwner = Service.OfKey(key.Password); KeyHint(null); };
        key.PreviewKeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { e.Handled = true; SaveKey(); }
            else if (e.Key == Key.Escape) { e.Handled = true; EnterKey(false); }
        };
        F<Border>("ChatChip").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Choose(!choosing); };
        BuildKeyEnd(); WireChoice(); BuildEdit(); BuildSee(); BuildPlan();
        F<Button>("UseLocal").Click += delegate { UseLocal(); };
        var free = F<Button>("UseGoogle"); lit[free] = true; free.Background = new SolidColorBrush(Color.FromArgb(0xB8, LagoonDeep.R, LagoonDeep.G, LagoonDeep.B)); ((TextBlock)((StackPanel)free.Content).Children[0]).Foreground = new SolidColorBrush(Lagoon); free.Click += delegate { FreeKey(); }; F<Border>("ChatBack").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Resume(); };
        F<Button>("UseKey").Click += delegate { EnterKey(true); };
        F<Button>("AiPill").Click += delegate { StartChat(); };
        ai.Think = prefs["ai.ragiona"] == "si";
        // Sfumatura in fondo solo se sotto c'e' davvero altro testo
        F<ScrollViewer>("ChatScroll").ScrollChanged += delegate(object s, ScrollChangedEventArgs e)
        {
            var v = (ScrollViewer)s; bool more = v.ScrollableHeight - v.VerticalOffset > 2;
            if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null;
        };
        F<Grid>("Chat").MouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; };
        foreach (var id in new[] { "openai", "mistral", "deepseek" })
        {
            var mine = Service.Get(id); var b = new TextBlock { Text = mine.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Lagoon), Cursor = Cursors.Hand, Padding = new Thickness(12, 4, 0, 4) };
            b.MouseEnter += delegate { b.TextDecorations = TextDecorations.Underline; }; b.MouseLeave += delegate { b.TextDecorations = null; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; keyOwner = mine; SaveKey(); };
            F<StackPanel>("KeyOwners").Children.Add(b);
        }
        Deactivated += delegate { if (chatting && !draggingOut) StopChat(false); };
        RefreshAi();
    }

    static readonly Brush below = Ice(new LinearGradientBrush(new GradientStopCollection { new GradientStop(Colors.Black, .86), new GradientStop(Colors.Transparent, 1) }, new Point(0, 0), new Point(0, 1)));
    static Brush Ice(Brush b) { b.Freeze(); return b; }

    // ---------- Aprire e chiudere ----------

    void StartChat()
    {
        if (TourKey("chat")) return;
        if (capturing || countdown > 0) return;
        if (chatting) { StopChat(true); return; }
        if (searching) StopSearch(false);
        chatting = true; if (passage == null) unread = false; enteringKey = false; searchTurn++; // ferma la chiusura ritardata della ricerca
        host.Height = TallH;
        var g = F<Grid>("Chat"); g.Visibility = Visibility.Visible; g.IsHitTestVisible = true; Fade(g, 1, 180, 10);
        F<Grid>("Search").Visibility = Visibility.Collapsed;
        RefreshAi();
        if (open) Retarget(); else SetOpen(true);
        var o = F<Grid>("Open"); o.IsHitTestVisible = false; Fade(o, 0, 80, 0);
        TakeKeyboard(F<TextBox>("ChatBox"));
        if (KeyWaiting && passage == null) EnterKey(true); else if (service != null) LoadModels(service);
    }

    // Come Siri: chiusa la chat, la conversazione finisce li'. Resta solo se la risposta deve ancora arrivare,
    // se si stava lavorando su un testo, o se si chiude un attimo per ritagliare lo schermo (keep)
    void StopChat(bool giveBack, bool keep = false)
    {
        if (!chatting) return;
        bool over = !keep && asking == null && passage == null;
        if (choosing) Choose(false);
        chatting = enteringKey = false; if (over) { if (talk.Count > 0 && !talk[talk.Count - 1].Failed) { lastTalk = new List<Turn>(talk); lock (ids) lastIds = new Dictionary<string, string>(ids); lastEnd = DateTime.Now; } talk.Clear(); shot = null; unread = false; lock (ids) ids.Clear(); }
        CloseEdit(); F<PasswordBox>("KeyBox").Clear();
        var g = F<Grid>("Chat"); g.IsHitTestVisible = false; Sink(g, 170);
        StepAside(.7); Retarget(); LeaveKeyboard(giveBack); RefreshAi(); RefreshCompact();
        Settle(g);
    }

    // Chiusa per sbaglio: per qualche minuto si puo' riprendere. Di suo la chat riparte sempre vuota, e su disco non resta nulla
    List<Turn> lastTalk; Dictionary<string, string> lastIds; DateTime lastEnd; const double KeepMinutes = 10;
    bool CanResume { get { if (lastTalk != null && (DateTime.Now - lastEnd).TotalMinutes > KeepMinutes) { lastTalk = null; lastIds = null; } return lastTalk != null && talk.Count == 0 && asking == null; } }
    void Resume()
    {
        if (!CanResume || !chatting || service == null) return; var old = lastTalk; lastTalk = null; lock (ids) { ids.Clear(); foreach (var p in lastIds) ids[p.Key] = p.Value; } lastIds = null;
        foreach (var t in old) { talk.Add(t); AddTurn(t); } RefreshAi(); Retarget(); if (Live) F<TextBox>("ChatBox").Focus();
    }

    bool Live { get { return testDir == null || part == "14" || part == "26" || part == "30" && Environment.GetEnvironmentVariable("DROPLET_COSA") == "l"; } } // in quasi tutte le prove la tastiera resta a chi sta lavorando
    void TakeKeyboard(UIElement field)
    {
        if (!Live) return;
        searchedFrom = Native.GetForegroundWindow(); if (chatting && passage == null) Occhi.Wake(searchedFrom);
        Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) & ~0x08000000);
        Activate(); SetForegroundWindow(hwnd);
        field.Focus(); Keyboard.Focus(field);
    }
    void LeaveKeyboard(bool giveBack)
    {
        if (!Live) return;
        Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x08000000);
        if (giveBack) SetForegroundWindow(searchedFrom);
    }
    // Finita la dissolvenza la finestra torna bassa
    void Settle(Grid g)
    {
        var t = ++searchTurn;
        Task.Delay(420).ContinueWith(delegate { Dispatcher.BeginInvoke(new Action(delegate { if (!Tall && t == searchTurn) { g.Visibility = Visibility.Collapsed; host.Height = 280; } })); });
    }

    // ---------- Domanda e risposta ----------

    async void AskAi(string text)
    {
        text = text.Trim();
        if (text.Length == 0 && shot != null) text = JustLook;
        if (text.Length == 0 || asking != null || service == null) return;
        var goal = shot == null && prefs.On("ai.strumenti") ? GuideFor(text) : null; if (goal != null) { F<TextBox>("ChatBox").Text = ""; var front = searchedFrom; StopChat(true); StartGuide(goal, front); return; }
        var seen = shot; shot = null;
        var me = asking = new CancellationTokenSource(); question = text; if (talk.Count == 0) lastTalk = null; slowAnswer = false; Patience(me); var w = work = new Work { Ask = text, Small = service.Local, Past = talk.Count > 0 ? talk[talk.Count - 1].Question + " " + talk[talk.Count - 1].Answer : "" }; var kit = prefs.On("ai.strumenti") ? MakeKit(w) : null;
        F<TextBox>("ChatBox").Text = ""; RefreshAi(); RefreshCompact();
        var s = service; var m = model; Turn turn; var sent = kit != null ? WithShelf(text) : text; if (kit != null && seen == null && AskHow(text) && AppThere) { string app, id; Front.Describe(searchedFrom, out app, out id); sent += "\n\n[Davanti l'utente ha aperto: " + (app ?? "un programma") + ". Se la domanda riguarda quello o il sito che ci sta guardando, chiama guida invece di spiegare a parole.]"; }
        try
        {
            turn = await Task.Run(async delegate
            {
                if (s.Local && !await ai.Awake(s, me.Token)) throw new AiError(s.Name + Lang.T(" non risponde: aprilo e riprova", " isn't responding: open it and try again"));
                return await ai.Ask(s, m, new List<Turn>(talk), sent, me.Token, null, seen, kit);
            });
        }
        catch (OperationCanceledException) { turn = null; }
        catch (AiError e) { turn = new Turn { Question = text, Answer = e.Message, Shot = seen, Failed = true }; }
        catch (Exception) { turn = new Turn { Question = text, Answer = Lang.T("Qualcosa è andato storto, riprova", "Something went wrong, try again"), Shot = seen, Failed = true }; }
        if (asking != me) return;
        asking = null; question = null; work = null; if (plan != null) ShowPlan(null);
        if (turn != null && !turn.Failed) { turn.Question = text; turn.Sent = sent; if (kit != null) { turn.Answer = ShowNamed(w, turn.Answer); turn.Answer = NoCodes(turn.Answer); if (w.Warn != null && w.Show.Count > 0) turn.Answer += "\n\n**" + w.Warn + "**"; } }
        if (turn != null) { turn.Files = w.Show; turn.Undo = w.Undo; if (!turn.Failed) { turn.Card = w.Card; if (w.Pick != null) { turn.CardLast = true; if (w.Pick.Length > 0) turn.Answer = w.Pick; } if (turn.Card == null && w.Searches > 0 && w.Made + w.Moved + w.Renamed == 0 && AllPhotos(w.Show)) { var pics = new List<string>(w.Show); turn.Card = delegate { return PhotosCard(pics); }; turn.InCard = true; } } }
        else if (w.Undo != null) turn = new Turn { Question = text, Answer = Lang.T("Fermata a metà: qualcosa era già stato fatto, si può annullare.", "Stopped halfway: something was already done, you can undo it."), Files = w.Show, Undo = w.Undo };
        if ((turn == null || turn.Failed) && shot == null && seen != null) shot = seen; // cosi' si riprova, magari con un altro modello
        if (turn == null) { if (F<TextBox>("ChatBox").Text.Length == 0 && text != JustLook) F<TextBox>("ChatBox").Text = text; F<TextBox>("ChatBox").CaretIndex = 9999; RefreshAi(); RefreshCompact(); return; }
        if (seenTurn != null) seenTurn(turn);
        talk.Add(turn);
        AddTurn(turn);
        // Doveva solo aprire o fotografare qualcosa: e' gia' fatto e si vede, non serve anche una risposta da leggere. Se pero' ha scritto qualcosa di vero non si butta mai
        bool plain_ = w.Led || w.Opened > 0 && !turn.Failed && w.Show.Count == 0 && w.Undo == null && w.Card == null && turn.Answer.Length < 90 && !chatting; if (plain_) { talk.Clear(); lock (ids) ids.Clear(); }
        unread = !plain_ && (!chatting || passage != null);
        RefreshAi(); RefreshCompact();
        if (chatting && !turn.Failed) pet.Cheer(); if (chatting) Retarget(); // solo adesso, a risposta completa, la pillola si allunga
    }
    void StopAsking() { if (asking != null) asking.Cancel(); }

    void NewTalk()
    {
        StopAsking(); talk.Clear(); shot = null; unread = false; lock (ids) ids.Clear();
        RefreshAi(); RefreshCompact(); if (chatting) Retarget();
    }

    void AddTurn(Turn t)
    {
        var log = F<StackPanel>("ChatLog"); if (talk.Count == 1) log.Children.Clear();
        var g = new StackPanel { Margin = new Thickness(0, log.Children.Count == 0 ? 0 : 14, 0, 0) };
        var top = new Grid { Margin = new Thickness(6, 0, 0, 3) };
        top.Children.Add(new TextBlock { Text = t.Question, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xAA)), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(t.Shot != null ? 38 : 0, 4, 66, 0) });
        if (t.Shot != null) top.Children.Add(new Border { Width = 30, Height = 20, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Background = new ImageBrush(t.Shot.Small) { Stretch = Stretch.UniformToFill } });
        if (!t.Failed)
        {
            var copy = new TextBlock { Text = Lang.T("Copia", "Copy"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Lagoon), HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand, Padding = new Thickness(10, 4, 6, 4) };
            copy.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; if (testDir == null && PutClip(new Clip { Text = t.Answer })) { ownCopy = 0; ClipboardChanged(); copy.Text = Lang.T("Copiato", "Copied"); } };
            top.Children.Add(copy);
            undoLast = null; if (t.Undo != null) top.Children.Add(UndoLink(t));
        }
        g.Children.Add(top); if (t.Card != null && !t.CardLast) g.Children.Add(t.Card());
        g.Children.Add(t.Failed ? (UIElement)new TextBlock { Text = t.Answer, FontSize = 14, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Coral), Margin = new Thickness(6, 0, 6, 4) } : Reply(t));
        if (t.Card != null && t.CardLast) g.Children.Add(t.Card()); // le scelte stanno sotto la domanda
        if (t.Files != null && !t.InCard) foreach (var p in t.Files.GetRange(0, Math.Min(8, t.Files.Count))) g.Children.Add(FileRow(p));
        log.Children.Add(g);
        if (shown.Contains(F<ScrollViewer>("ChatScroll"))) Arrive(g, 180, 0); // la prima entra gia' insieme alla pillola che si allunga
        log.UpdateLayout();
        // Si parte dall'inizio della risposta nuova, non dalla fine
        Dispatcher.BeginInvoke(new Action(delegate { var v = F<ScrollViewer>("ChatScroll"); if (log.Children.Contains(g)) v.ScrollToVerticalOffset(g.TranslatePoint(new Point(0, 0), log).Y); }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // ---------- Aspetto ----------

    static string Short(string m)
    {
        if (m == null) return "";
        m = m.Substring(m.LastIndexOf('/') + 1);
        if (m.StartsWith("claude-")) { var p = m.Substring(7).Split('-'); return "Claude " + char.ToUpper(p[0][0]) + p[0].Substring(1) + (p.Length > 1 ? " " + string.Join(".", p, 1, Math.Min(2, p.Length - 1)) : ""); }
        return m.Length > 22 ? m.Substring(0, 21) + "…" : m;
    }

    void RefreshAi()
    {
        bool wait = asking != null, setup = service == null && !enteringKey && !choosing;
        bool edit = passage != null && !enteringKey && !setup && !choosing, ask = plan != null && passage == null && !enteringKey && !setup && !choosing, read = passage == null && !ask && !enteringKey && !setup && !choosing && talk.Count > 0;
        Swap(F<ScrollViewer>("ChatScroll"), read, setup || edit || choosing); Swap(F<Grid>("Brains"), choosing, read || edit || setup); Swap(F<StackPanel>("Passage"), edit, read || setup || choosing);
        Swap(F<StackPanel>("PlanBox"), ask, read || edit || setup || choosing);
        F<TextBlock>("SetupNote").Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        F<Border>("ChatBack").Visibility = CanResume && service != null && !enteringKey && !choosing && passage == null && !wait && shot == null && F<TextBox>("ChatBox").Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DrawEdit();
        F<TextBox>("ChatBox").Visibility = enteringKey || service == null ? Visibility.Collapsed : Visibility.Visible;
        F<TextBox>("ChatBox").IsReadOnly = passage != null ? passing != null : wait;
        F<PasswordBox>("KeyBox").Visibility = F<StackPanel>("KeySide").Visibility = enteringKey ? Visibility.Visible : Visibility.Collapsed;
        F<ScrollViewer>("ChatScroll").MaxHeight = ChatMax;
        F<Border>("ChatChip").Visibility = enteringKey || service == null ? Visibility.Collapsed : Visibility.Visible;
        F<TextBlock>("ChatChipText").Text = Short(model);
        bool busy = chatting && (passage != null ? passing != null : wait) || chatting && checking;
        bool held = shot != null && passage == null && !enteringKey && service != null && !busy;
        F<Border>("ChatShot").Visibility = held ? Visibility.Visible : Visibility.Collapsed;
        F<Border>("ChatSee").Visibility = service != null && !enteringKey && !choosing && passage == null && !wait && shot == null ? Visibility.Visible : Visibility.Collapsed;
        F<System.Windows.Shapes.Path>("ChatSpark").Visibility = Visibility.Collapsed; pet.Visibility = held ? Visibility.Collapsed : Visibility.Visible; PetMood(busy, enteringKey); // la mascotte sta dove c'era l'icona
        F<StackPanel>("ChatDots").Visibility = Visibility.Collapsed;
        ChatGhost();
        F<TextBlock>("AiPillText").Text = KeyWaiting ? Lang.T("Aspetto la chiave", "Waiting for the key") : plan != null ? Lang.T("Aspetta il tuo sì", "Waiting for your yes") : wait ? Lang.T("Sta rispondendo…", "Answering…") : unread ? Lang.T("Risposta pronta", "Answer ready") : Lang.T("Chiedi qualcosa", "Ask anything");
        F<TextBlock>("AiPillText").Foreground = new SolidColorBrush(unread ? Lagoon : Color.FromRgb(0xA3, 0xA3, 0xAA));
        F<TextBlock>("AiPillModel").Text = service == null ? "" : Short(model);
        DrawAgent();
    }

    // Cio' che esce sfuma mentre la pillola gli si chiude sopra: sparendo di colpo lascerebbe una pancia nera vuota
    readonly HashSet<FrameworkElement> shown = new HashSet<FrameworkElement>();
    DateTime left; // quando e' uscito l'ultimo
    void Swap(FrameworkElement e, bool on, bool replaced)
    {
        if (on == shown.Contains(e)) return;
        e.IsHitTestVisible = on;
        if (on) { bool over = shown.Count > 0 || (DateTime.Now - left).TotalMilliseconds < 60; shown.Add(e); if (e.Visibility != Visibility.Visible) { e.BeginAnimation(OpacityProperty, null); e.Opacity = 0; e.Visibility = Visibility.Visible; } Fade(e, 1, over ? 190 : 150, over ? 50 : 0); return; }
        shown.Remove(e); left = DateTime.Now;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(replaced ? 80 : 320)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        a.Completed += delegate { if (!shown.Contains(e)) e.Visibility = Visibility.Collapsed; };
        e.BeginAnimation(OpacityProperty, a);
    }

    void ChatGhost()
    {
        var g = F<TextBlock>("ChatGhost"); bool none = F<TextBox>("ChatBox").Text.Length == 0;
        g.Text = enteringKey ? Lang.T("Incolla la chiave: Claude, OpenAI, Gemini…", "Paste the key: Claude, OpenAI, Gemini…") : service == null || choosing ? Lang.T("Chi deve risponderti?", "Who should answer?") : passage != null ? passing != null ? passDoing : passLang ? Lang.T("In che lingua?", "Which language?") : passResult == null ? Lang.T("O scrivi cosa farne", "Or write what to do") : Lang.T("Cambia ancora qualcosa", "Change something else") : plan != null ? plan.Ask : work != null && work.Doing != null && !slowAnswer ? work.Doing : question != null && slowAnswer ? Lang.T("Ci sta mettendo un po'… Esc la ferma", "Taking a while… Esc stops it") : question ?? (shot != null ? Lang.T("Invio la spiega, o chiedi", "Enter explains it, or ask") : talk.Count == 0 ? Lang.T("Chiedi qualcosa", "Ask anything") : Lang.T("Continua…", "Keep going…"));
        g.Visibility = (enteringKey ? F<PasswordBox>("KeyBox").Password.Length == 0 : none) ? Visibility.Visible : Visibility.Collapsed;
        g.Foreground = new SolidColorBrush(question != null && passage == null || passing != null ? Color.FromRgb(0xA3, 0xA3, 0xAA) : Color.FromRgb(0x5A, 0x5A, 0x60));
    }

    bool dotting;
    void Dots(bool on)
    {
        if (on == dotting) return;
        dotting = on; int i = 0;
        foreach (UIElement e in F<StackPanel>("ChatDots").Children)
        {
            var t = new TranslateTransform(); e.RenderTransform = t;
            if (on)
            {
                var a = new DoubleAnimation(2.5, -2.5, TimeSpan.FromMilliseconds(420)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromMilliseconds(i++ * 140), EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(a, 60); t.BeginAnimation(TranslateTransform.YProperty, a);
            }
        }
    }

    // ---------- Scegliere chi risponde ----------

    void Use(Service s, string m)
    {
        service = s; model = m; prefs["ai.modello"] = s.Id + "|" + m;
        RefreshAi(); if (chatting) { Retarget(); F<TextBox>("ChatBox").Focus(); }
    }

    async void LoadModels(Service s)
    {
        try { var l = await Task.Run(delegate { return ai.Models(s, null, CancellationToken.None); }); if (l.Count == 0) return; modelLists[s.Id] = l; if (service == s && !l.Contains(model)) Use(s, Ai.Default(s, l)); } catch { }
    }

    async void UseLocal()
    {
        var text = F<TextBlock>("UseLocalText"); text.Text = Lang.T("Lo sto cercando…", "Looking for it…"); F<Button>("UseLocal").IsEnabled = false;
        try
        {
            foreach (var id in new[] { "ollama", "lmstudio" })
            {
                var s = Service.Get(id);
                var l = await Task.Run(async delegate { return await ai.Awake(s, CancellationToken.None) ? await ai.Models(s, null, CancellationToken.None) : new List<string>(); });
                if (l.Count == 0) continue;
                modelLists[id] = l; Use(s, Ai.Default(s, l)); text.Text = Lang.T("LM Studio o Ollama", "LM Studio or Ollama"); return;
            }
            text.Text = Lang.T("Installa LM Studio o Ollama", "Install LM Studio or Ollama");
        }
        catch { text.Text = Lang.T("Non risponde, riprova", "No response, try again"); }
        finally { F<Button>("UseLocal").IsEnabled = true; }
    }

    // ---------- Chiave ----------

    void EnterKey(bool on)
    {
        if (!on) WaitKey(false); // ci ha ripensato
        enteringKey = on; keyOwner = null; F<PasswordBox>("KeyBox").Clear(); KeyHint(null); RefreshAi(); Retarget();
        if (testDir == null) (on ? (UIElement)F<PasswordBox>("KeyBox") : F<TextBox>("ChatBox")).Focus();
    }

    // Chi non ha una chiave la crea su Google AI Studio: appena la copia, la notch si riapre con la chiave gia' dentro
    const string KeyPage = "https://aistudio.google.com/apikey"; DateTime keyWait; Button keyGo, keyBack; System.Windows.Threading.DispatcherTimer keyEnd;
    bool KeyWaiting { get { return DateTime.Now < keyWait; } }
    void BuildKeyEnd()
    {
        keyGo = DropButton(Lang.T("Crea una chiave con Google", "Create a key with Google")); keyBack = DropButton(Lang.T("Indietro", "Back")); keyBack.Margin = new Thickness(8, 0, 0, 0); F<StackPanel>("KeyEnd").Children.Add(keyGo); F<StackPanel>("KeyEnd").Children.Add(keyBack);
        keyGo.Click += delegate { if (!enteringKey) return; if (keyOwner != null) { SaveKey(); return; } FreeKey(); };
        keyBack.Click += delegate { if (enteringKey && !checking) EnterKey(false); };
    }
    // Un accesso puo' essere lungo (password, codice sul telefono, account nuovo): la pillola resta li' e lo dice, fino a un'ora
    void FreeKey() { if (!chatting) return; WaitKey(true); StopChat(false); try { launch(KeyPage, ""); } catch { Fail(Lang.T("Non si apre il browser", "The browser won't open")); } }
    void WaitKey(bool on)
    {
        if (!on && keyWait == DateTime.MinValue) return;
        keyWait = on ? DateTime.Now.AddHours(1) : DateTime.MinValue; if (on) RunKeyGuide(); else EndKeyGuide(); if (keyEnd != null) keyEnd.Stop(); keyEnd = null;
        if (on) { keyEnd = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(60.1) }; keyEnd.Tick += delegate { WaitKey(false); }; keyEnd.Start(); }
        RefreshAi(); RefreshCompact();
    }
    void KeyArrived(string k)
    {
        if (offering && !fetching) CloseOffer(); if (capturing || Recording || countdown > 0 || touring) return; WaitKey(false);
        if (!chatting) StartChat(); if (!chatting) return; if (!enteringKey) EnterKey(true); F<PasswordBox>("KeyBox").Password = k.Trim();
    }

    void KeyHint(string error)
    {
        var k = F<PasswordBox>("KeyBox").Password.Trim(); bool ask = error == null && k.Length > 12 && keyOwner == null;
        F<StackPanel>("KeyOwners").Visibility = ask ? Visibility.Visible : Visibility.Collapsed;
        F<Grid>("KeyVerdict").Visibility = error != null ? Visibility.Visible : Visibility.Collapsed;
        if (error != null) Verdict(F<Grid>("KeyVerdict"), false);
        ((TextBlock)keyGo.Content).Text = keyOwner != null ? Lang.T("Usa questa chiave", "Use this key") : Lang.T("Crea una chiave con Google", "Create a key with Google"); Lit(keyGo, true, false); Lit(keyBack, false, false);
        KeySays(error ?? (keyOwner != null ? keyOwner.Name + Lang.T(", premi Invio", ", press Enter") : ask ? Lang.T("Di chi è?", "Whose is it?") : ""), error != null ? Coral : keyOwner != null ? Lagoon : Color.FromRgb(0xA3, 0xA3, 0xAA));
        RefreshAi();
    }
    void KeySays(string t, Color c) { var x = F<TextBlock>("KeyText"); x.Text = t; x.Foreground = new SolidColorBrush(c); x.ToolTip = t.Length > 30 ? t : null; }

    async void SaveKey()
    {
        var box = F<PasswordBox>("KeyBox"); var k = box.Password.Trim(); var s = keyOwner;
        if (k.Length == 0 || s == null || checking) return;
        int turn = keyTurn; string error = null; List<string> l = null;
        KeyHint(null); checking = true; KeySays(Lang.T("Controllo…", "Checking…"), Color.FromRgb(0xA3, 0xA3, 0xAA)); RefreshAi();
        try
        {
            for (int i = 0; ; i++)
            {
                try { l = await Task.Run(delegate { return ai.Models(s, k, CancellationToken.None); }); break; }
                catch (AiError e) { if (!NewKey(s, k) || i >= WakeTries || !e.Message.EndsWith(Lang.T("non valida", "not valid"))) throw; }
                if (turn == keyTurn) KeySays(Lang.T("Google la attiva…", "Google is activating it…"), Color.FromRgb(0xA3, 0xA3, 0xAA)); await Task.Delay(wakeWait); if (turn != keyTurn && chatting) return;
            }
            if (l.Count == 0) error = Lang.T("Nessun modello per chattare", "No chat models found");
        }
        catch (AiError e) { error = e.Message; }
        catch { error = Lang.T("Non riesco a controllarla", "Can't check it"); }
        // Chiave cambiata o annullata nel frattempo. Se invece hai solo chiuso la chat, il controllo vale lo stesso
        if (turn != keyTurn && chatting) return;
        checking = false;
        if (error != null) { KeyHint(error); box.SelectAll(); return; }
        ai.SetKey(s.Id, k); modelLists[s.Id] = l; WaitKey(false);
        clips.RemoveAll(delegate(Clip c) { return c.Text != null && c.Text.Trim() == k; }); RefreshClips(); // non deve restare negli appunti
        if (chatting && enteringKey)
        {
            checking = true; // finche' si vede la spunta Invio non rifa' il controllo
            KeySays(s.Name, Lagoon); F<Grid>("KeyVerdict").Visibility = Visibility.Visible; Verdict(F<Grid>("KeyVerdict"), true);
            pet.Cheer();
            await Task.Delay(1150);
            if (turn == keyTurn) { enteringKey = false; box.Clear(); }
        }
        Use(s, Ai.Default(s, l));
    }

    async void ChatKeyPressed() { await Task.Yield(); StartChat(); }

    // ---------- Agenti al lavoro ----------

    string agentSeen = "";
    Agents agents; Agent[] working = new Agent[0]; bool agentInFront;
    Agent Busy { get { return agentInFront || working.Length == 0 ? null : working[0]; } }

    void WatchAgents()
    {
        if (agents != null) { agents.Dispose(); agents = null; working = new Agent[0]; RefreshAi(); RefreshCompact(); }
        if (testDir != null || !prefs.On("agenti")) return;
        agents = new Agents(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), delegate(Agent[] a, Agent end) { Dispatcher.BeginInvoke(new Action(delegate { ShowAgents(a, end); })); });
    }

    void ShowAgents(Agent[] a, Agent end)
    {
        bool same = working.Length > 0 == a.Length > 0;
        working = a; DrawAgent();
        if (end != null && !AgentFront(end) && !fullscreen && !open && !capturing && !Recording && flight == null && !ShotOn) Notice(null, end.Name + Lang.T(" ha finito", " is done"), "SparkIcon");
        else
        {
            // Si ridisegna solo se cambia cio' che si vede, non a ogni riga del diario
            var b = Busy; var see = b == null ? "" : b.Name + "|" + b.Doing + "|" + b.Waiting;
            if (see != agentSeen || !same) { agentSeen = see; RefreshCompact(); }
        }
        UpdateSecondTimer();
    }

    // Se hai gia' davanti l'agente, non serve ripetertelo
    bool AgentFront(Agent a)
    {
        var n = (frontName ?? "").ToLowerInvariant();
        return a.Terminal ? n == "windowsterminal" || n == "cmd" || n == "powershell" || n == "pwsh" || n == "conhost" : n == a.Kind || a.Kind == "codex" && n == "chatgpt";
    }
    void WatchAgentApp(IntPtr fg)
    {
        if (working.Length == 0) return;
        if (fg != frontWindow && fg != IntPtr.Zero && fg != hwnd) { frontWindow = fg; Front.Describe(fg, out frontName, out frontId); }
        bool front = AgentFront(working[0]);
        if (front != agentInFront) { agentInFront = front; RefreshCompact(); }
    }
    static string Long(Agent a) { var t = DateTime.UtcNow - a.Since; return Fmt(t < TimeSpan.Zero ? TimeSpan.Zero : t); }

    void DrawAgent()
    {
        var a = working.Length > 0 ? working[0] : null; var dim = Color.FromRgb(0xA3, 0xA3, 0xAA);
        F<TextBlock>("AgentName").Text = a == null ? Lang.T("Nessun agente al lavoro", "No agents at work") : a.Name + (working.Length > 1 ? Lang.T(" e altri ", " and ") + (working.Length - 1) : "");
        F<TextBlock>("AgentDoing").Text = a == null ? Lang.T("Qui vedi cosa fanno Claude Code e Codex", "See what Claude Code and Codex are doing") : a.Doing;
        F<TextBlock>("AgentDoing").Foreground = new SolidColorBrush(a != null && a.Waiting ? Amber : dim);
        F<TextBlock>("AgentTime").Text = a == null ? "" : Long(a);
        F<System.Windows.Shapes.Path>("AgentIcon").Fill = new SolidColorBrush(a == null ? Color.FromRgb(0x5A, 0x5A, 0x60) : a.Waiting ? Amber : Lagoon);
    }
    void TickAgent()
    {
        if (open && page == "Ai") DrawAgent();
        if (rightAct == "agent" && !ShotOn && !HudOn && Busy != null && !Busy.Waiting) F<TextBlock>("CText").Text = Long(Busy);
    }
}

// Dal testo con i segni dei modelli (**grassetto**, elenchi, codice) a un testo vero, che si puo' selezionare
static class Written
{
    static readonly Brush Soft = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xED)), Code = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E)), Mint = new SolidColorBrush(Color.FromRgb(0x4D, 0xE8, 0xC2));
    static readonly FontFamily Mono = new FontFamily("Cascadia Mono, Consolas");

    public static RichTextBox View(string text)
    {
        var d = new FlowDocument { PagePadding = new Thickness(0), FontSize = 14, LineHeight = 20, TextAlignment = TextAlignment.Left, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), Foreground = Soft };
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var l = lines[i]; var t = l.TrimStart();
            if (t.StartsWith("```"))
            {
                var code = new List<string>(); for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```"); i++) code.Add(lines[i]);
                d.Blocks.Add(new Paragraph(new Run(string.Join("\n", code))) { FontFamily = Mono, FontSize = 12.5, LineHeight = 17, Background = Code, Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 4, 0, 8) });
                continue;
            }
            if (t.Length == 0) continue;
            int pad = l.Length - t.Length; var p = new Paragraph { Margin = new Thickness(0, 0, 0, 6) };
            if (t[0] == '#') { p.FontWeight = FontWeights.SemiBold; p.FontSize = 15; p.Margin = new Thickness(0, 4, 0, 4); t = t.TrimStart('#').Trim(); }
            else if (t == "---" || t == "***") continue;
            else if ((t[0] == '-' || t[0] == '*' || t[0] == '•') && t.Length > 1 && t[1] == ' ') { Bullet(p, "•", pad); t = t.Substring(2).Trim(); }
            else
            {
                int n = 0; while (n < t.Length && char.IsDigit(t[n])) n++;
                if (n > 0 && n < 3 && n + 1 < t.Length && t[n] == '.' && t[n + 1] == ' ') { Bullet(p, t.Substring(0, n + 1), pad); t = t.Substring(n + 2); }
            }
            Inline(p.Inlines, t);
            d.Blocks.Add(p);
        }
        return new RichTextBox(d) { IsReadOnly = true, IsDocumentEnabled = true, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), Margin = new Thickness(1, 0, 4, 0), SelectionBrush = Mint, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, FocusVisualStyle = null };
    }

    static void Bullet(Paragraph p, string mark, int pad)
    {
        double left = 20 + Math.Min(3, pad / 2) * 16;
        p.Margin = new Thickness(left, 0, 0, 3); p.TextIndent = -18;
        p.Inlines.Add(new Run(mark + (mark == "•" ? "   " : "  ")) { Foreground = Mint });
    }

    static void Inline(InlineCollection to, string t)
    {
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(t, @"\*\*(.+?)\*\*|`([^`]+)`|\*([^\s*][^*]*)\*|\[([^\]]+)\]\((https?://[^)\s]+)\)|([^*`\[]+|.)"))
        {
            if (m.Groups[1].Success) to.Add(new Run(m.Groups[1].Value.Replace("`", "")) { FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            else if (m.Groups[2].Success) to.Add(new Run(m.Groups[2].Value) { FontFamily = Mono, FontSize = 12.5, Foreground = Mint });
            else if (m.Groups[3].Success) to.Add(new Run(m.Groups[3].Value) { FontStyle = FontStyles.Italic });
            else if (m.Groups[4].Success)
            {
                var url = m.Groups[5].Value; var h = new Hyperlink(new Run(m.Groups[4].Value)) { Foreground = Mint, ToolTip = url };
                h.Click += delegate { try { System.Diagnostics.Process.Start(url); } catch { } };
                to.Add(h);
            }
            else to.Add(new Run(m.Value));
        }
    }
}
