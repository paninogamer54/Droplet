// Muoversi in Droplet: la griglia con tutte le sezioni e le impostazioni divise in gruppi.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.Windows.Shapes.Path;

partial class NotchWindow
{
    static readonly Color Dim = Color.FromRgb(0xA3, 0xA3, 0xAA);

    // Un nome che si legge, e le parole con cui la gente potrebbe cercarla
    static string PageName(string p)
    {
        switch (p)
        {
            case "Music": return "Musica"; case "Shelf": return "Ripiano"; case "Clip": return "Appunti"; case "Capture": return "Cattura"; case "Timer": return "Timer";
            case "Controls": return "Controlli"; case "Ai": return "Chat AI"; case "Search": return "Cerca"; default: return "Impostazioni";
        }
    }
    static string PageWords(string p)
    {
        switch (p)
        {
            case "Music": return "canzone brano spotify"; case "Shelf": return "file download"; case "Clip": return "copia incolla cronologia"; case "Capture": return "screenshot foto video registra schermo testo ocr"; case "Timer": return "sveglia cronometro minuti";
            case "Controls": return "volume audio cuffie casse microfono muto"; case "Ai": return "claude gemini gpt agente assistente"; case "Settings": return "opzioni preferenze"; default: return "";
        }
    }

    // ---------- Tutte le sezioni in un colpo d'occhio ----------

    bool showingAll;

    // Il pulsante della sezione aperta, al passaggio, diventa la griglia
    void WireTab(string name)
    {
        var b = F<Button>("Tab" + name); var icon = (Path)b.Content; var own = icon.Data; var grid = (Geometry)host.FindResource("GridIcon");
        b.ToolTip = PageName(name);
        b.MouseEnter += delegate { if (page == name && icon.Data != grid) { icon.Data = grid; b.ToolTip = "Tutte le sezioni"; } };
        b.MouseLeave += delegate { icon.Data = own; b.ToolTip = PageName(name); };
        b.Click += delegate
        {
            if (page == name) { ShowAll(!showingAll); return; }
            icon.Data = own; GoTo(name);
        };
    }

    void GoTo(string name)
    {
        ShowAll(false); SelectPage(name);
        if (name == "Search") StartSearch(); else if (name == "Ai") RefreshAi();
    }

    void ShowAll(bool on)
    {
        if (on == showingAll) return;
        showingAll = on;
        var all = F<Grid>("AllSections"); var now = F<Grid>("Page" + page);
        if (on)
        {
            var cells = F<System.Windows.Controls.Primitives.UniformGrid>("SectionCells"); cells.Children.Clear();
            cells.Columns = Pages.Length > 10 ? 6 : 5;
            // Ordine fisso, uguale alla rotella: dopo due volte la mano sa gia' dove andare
            foreach (var p in Pages) { var name = p; cells.Children.Add(Cell(((Path)F<Button>("Tab" + p).Content), PageName(p), p == page, delegate { if (name == page) ShowAll(false); else GoTo(name); })); }
            all.Visibility = Visibility.Visible; all.IsHitTestVisible = true;
        }
        else all.IsHitTestVisible = false;
        // Prima esce la vecchia, poi entra la nuova: insieme si leggerebbero una sull'altra
        if (on) Arrive(all, 160, 40); else Fade(all, 0, 70, 0);
        Fade(now, on ? 0 : 1, on ? 70 : 180, on ? 0 : 50); now.IsHitTestVisible = !on;
        if (on)
        {
            var s = new ScaleTransform(.94, .94); all.RenderTransformOrigin = new Point(1, .5); all.RenderTransform = s;
            var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
    }

    UIElement Cell(Path like, string name, bool current, Action click)
    {
        var data = like.Data == host.FindResource("GridIcon") ? IconOf(page) : like.Data;
        var sp = new StackPanel();
        sp.Children.Add(new Path { Data = data, Width = 16, Height = 16, Fill = new SolidColorBrush(current ? Lagoon : Colors.White), HorizontalAlignment = HorizontalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = name, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(current ? Lagoon : Color.FromRgb(0xC7, 0xC7, 0xCC)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
        var b = new Button { Style = (Style)host.FindResource("Soft"), Width = double.NaN, Height = 50, Margin = new Thickness(3, 2, 3, 2), Content = sp, Background = current ? new SolidColorBrush(LagoonDeep) : (Brush)host.FindResource("Card") };
        b.Click += delegate { click(); };
        return b;
    }
    Geometry IconOf(string p)
    {
        switch (p) { case "Music": return Icon("NoteIcon"); case "Shelf": return Icon("FolderIcon"); case "Clip": return Icon("ClipIcon"); case "Capture": return Icon("CameraIcon"); case "Timer": return Icon("TimerIcon"); case "Controls": return Icon("ControlsIcon"); case "Ai": return Icon("ChatIcon"); case "Search": return Icon("SearchIcon"); default: return Icon("GearIcon"); }
    }
    Geometry Icon(string key) { return (Geometry)host.FindResource(key); }

    // ---------- Impostazioni ----------

    class Setting { public string Name, Shape; public int Group; public Button Tile; }

    static readonly string[] GroupNames = { "Notch", "Avvisi", "Cattura", "File e appunti", "Cerca e AI", "Sezioni" };
    static readonly string[] GroupIcons = { "WindowIcon", "BellIcon", "CameraIcon", "FolderIcon", "SearchIcon", "GridIcon" };
    readonly List<Action> settingTiles = new List<Action>();
    readonly List<Setting> settings = new List<Setting>();
    readonly Grid[] groups = new Grid[6]; readonly ScrollViewer[] views = new ScrollViewer[6];
    IntPtr hwnd;
    int settingsGroup = -1; // -1: l'elenco dei gruppi

    void BuildSettings()
    {
        var index = F<System.Windows.Controls.Primitives.UniformGrid>("Groups");
        for (int i = 0; i < 6; i++)
        {
            int g = i;
            index.Children.Add(GroupCard(g));
            groups[g] = new Grid(); var v = views[g] = new ScrollViewer { Content = groups[g], Visibility = Visibility.Collapsed, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; F<Grid>("GroupPages").Children.Add(v);
            v.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { if (v.ScrollableHeight <= 1 || (e.Delta < 0 ? v.VerticalOffset >= v.ScrollableHeight - 1 : v.VerticalOffset <= 1)) return; e.Handled = true; lastStep = DateTime.Now; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .6); };
            v.ScrollChanged += delegate { bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; };
        }
        F<Button>("SettingsBack").Click += delegate { ShowSettings(-1); };

        Tile(0, 0, "StartIcon", "Avvio", delegate { return AutoStartOn; }, delegate { return AutoStartOn ? "Insieme a Windows" : "Lo apri tu"; }, delegate { AutoStart = !AutoStart; });
        Tile(0, 1, "PointerIcon", "Apertura", delegate { return true; }, OpenLabel, delegate
        {
            prefs["apertura"] = prefs["apertura"] == null ? "clic" : prefs["apertura"] == "clic" ? "rapida" : null;
        });
        Tile(0, 2, "WindowIcon", "Finestre grandi", delegate { return prefs.On("assottiglia"); }, delegate { return prefs.On("assottiglia") ? "Si assottiglia" : "Resta uguale"; }, delegate { Flip("assottiglia"); Retarget(); });
        Tile(0, 3, "DropTile", "Droplet " + Version, delegate { return true; }, delegate { return newer != null ? "Aggiorna alla " + newer.Number : "Pagina su GitHub"; }, delegate { if (newer != null) Offer(); else if (testDir == null) launch("https://github.com/paninogamer54/Droplet", ""); });

        Tile(0, 4, "DownIcon", "Nuove versioni", delegate { return UpdatesOn; }, delegate { return UpdatesOn ? "Te lo dico io" : "Non controllo"; }, delegate { Flip("aggiornamenti"); });
        Tile(0, 5, "SparkIcon", "Cosa c'è di nuovo", delegate { return true; }, delegate { return "Nella " + Version; }, delegate { TellNews(true); });
        Tile(1, 0, "KeysIcon", "Muto rapido", delegate { return hotkey != null; }, delegate { return hotkey ?? (prefs["scorciatoia"] == "no" ? "Spento" : "Tasti occupati"); }, NextHotkey);
        Tile(1, 1, "MicOffIcon", "Avviso muto", delegate { return prefs.On("muto.schermointero"); }, delegate { return prefs.On("muto.schermointero") ? "Anche nei giochi" : "Non nei giochi"; }, delegate { Flip("muto.schermointero"); Retarget(); });
        Tile(1, 2, "TimerIcon", "Fine timer", delegate { return prefs.On("suono"); }, delegate { return prefs.On("suono") ? "Con suono" : "In silenzio"; }, delegate { Flip("suono"); });
        Tile(1, 3, "SparkIcon", "Agenti al lavoro", delegate { return prefs.On("agenti"); }, delegate { return prefs.On("agenti") ? "Nella notch" : "Nascosti"; }, delegate { Flip("agenti"); WatchAgents(); });

        Tile(2, 0, "CameraIcon", "Foto rapida", delegate { return shotKey.Name != null; }, delegate { return shotKey.Label(prefs["scorciatoia.foto"]); }, delegate { prefs["scorciatoia.foto"] = shotKey.Next(); });
        Tile(2, 1, "TextIcon", "Testo rapido", delegate { return textKey.Name != null; }, delegate { return textKey.Label(prefs["scorciatoia.testo"]); }, delegate { prefs["scorciatoia.testo"] = textKey.Next(); });
        Tile(2, 2, "MicIcon", "Voce nei video", delegate { return prefs["video.voce"] == "si"; }, delegate { return prefs["video.voce"] == "si" ? "PC e microfono" : "Solo suoni del PC"; }, delegate { prefs["video.voce"] = prefs["video.voce"] == "si" ? null : "si"; });
        Tile(2, 3, "TimerIcon", "Prima del video", delegate { return prefs.On("video.conto"); }, delegate { return prefs.On("video.conto") ? "Conta 3, 2, 1" : "Parte subito"; }, delegate { Flip("video.conto"); });

        Tile(3, 0, "DownIcon", "Download", delegate { return prefs.On("download"); }, delegate { return prefs.On("download") ? "Vanno nel ripiano" : "Ignorati"; }, delegate { Flip("download"); WatchDownloads(); });
        Tile(3, 1, "ClipIcon", "Clic sugli appunti", delegate { return true; }, delegate { return prefs["appunti.clic"] == "copia" ? "Copia soltanto" : "Incolla subito"; }, delegate { prefs["appunti.clic"] = prefs["appunti.clic"] == "copia" ? null : "copia"; RefreshClips(); });
        Tile(3, 2, "CameraIcon", "Salva le foto", delegate { return prefs.On("foto.salva"); }, delegate { return prefs.On("foto.salva") ? "In Immagini" : "Solo negli appunti"; }, delegate { Flip("foto.salva"); });
        Tile(3, 3, "FolderIcon", "Le tue catture", delegate { return true; }, delegate { return "Apri la cartella"; }, OpenCaptures);

        Tile(4, 0, "SearchIcon", "Tasti per cercare", delegate { return searchKey.Name != null; }, delegate { return searchKey.Label(prefs["scorciatoia.cerca"]); }, delegate { prefs["scorciatoia.cerca"] = searchKey.Next(); SearchHint(); });
        Tile(4, 1, "ChatIcon", "Tasti per la chat", delegate { return chatKey.Name != null; }, delegate { return chatKey.Label(prefs["scorciatoia.ai"]); }, delegate { prefs["scorciatoia.ai"] = chatKey.Next(); });
        Tile(4, 2, "PenIcon", "AI sul testo", delegate { return prefs["scorciatoia.testi"] != "no"; }, delegate { return EditKeyLabel; }, NextEditKey);
        Tile(4, 3, "KeyIcon", "Chiave per l'AI", delegate { return true; }, delegate { return "Aggiungine una"; }, delegate { if (testDir == null) { StartChat(); EnterKey(true); } });
        Tile(3, 4, "SparkIcon", "File pronto", delegate { return ReadyOn; }, delegate { return ReadyOn ? "Quando devi allegare" : "Spento"; }, delegate { Flip("file.pronto"); prefs["file.abitudini"] = null; }); // riaccendendola si riparte da capo
        Tile(4, 4, "PenIcon", "Testo corretto", delegate { return true; }, delegate { return prefs.On("testi.accanto") ? "Accanto al testo" : "Nella notch"; }, delegate { Flip("testi.accanto"); });
        SectionsTile();
        ShowSettings(-1);
    }

    Button GroupCard(int g)
    {
        var sp = new StackPanel { Margin = new Thickness(13, 0, 6, 0), Orientation = Orientation.Horizontal };
        sp.Children.Add(new Path { Data = Icon(GroupIcons[g]), Width = 16, Height = 16, Fill = new SolidColorBrush(Lagoon), VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = GroupNames[g], FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(9, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Style = (Style)host.FindResource("Soft"), Width = double.NaN, Height = 50, Margin = new Thickness(3, 2, 3, 2), Content = sp, Background = (Brush)host.FindResource("Card"), HorizontalContentAlignment = HorizontalAlignment.Left };
        b.Click += delegate { ShowSettings(g); };
        return b;
    }

    void ShowSettings(int g)
    {
        bool deeper = g > settingsGroup; settingsGroup = g;
        F<System.Windows.Controls.Primitives.UniformGrid>("Groups").Visibility = g < 0 ? Visibility.Visible : Visibility.Collapsed;
        F<Grid>("GroupView").Visibility = g < 0 ? Visibility.Collapsed : Visibility.Visible;
        for (int i = 0; i < 6; i++) views[i].Visibility = i == g ? Visibility.Visible : Visibility.Collapsed;
        if (g >= 0) F<Button>("SettingsBack").ToolTip = "Torna ai gruppi";
        FrameworkElement now = g < 0 ? (FrameworkElement)F<System.Windows.Controls.Primitives.UniformGrid>("Groups") : F<Grid>("GroupView");
        var t = new TranslateTransform(); now.RenderTransform = t; now.Opacity = 0; Fade(now, 1, 170, 0);
        t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(deeper ? 16 : -16, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        RefreshSettings();
    }

    void Flip(string key) { prefs.Set(key, !prefs.On(key)); }
    void FlipThink() { ai.Think = !ai.Think; prefs["ai.ragiona"] = ai.Think ? "si" : null; }
    bool AutoStartOn { get { return testDir == null && AutoStart; } }
    string OpenLabel() { return prefs["apertura"] == "clic" ? "Solo con un clic" : prefs["apertura"] == "rapida" ? "Subito" : "Al passaggio"; }
    double OpenDelay { get { return prefs["apertura"] == "clic" ? double.MaxValue : prefs["apertura"] == "rapida" ? 90 : 260; } }

    static TextBlock Text(string s, double size, FontWeight weight)
    {
        return new TextBlock { Text = s, FontSize = size, FontWeight = weight };
    }

    // Per aggiungerne una basta una riga in BuildSettings: compare nel suo gruppo e si trova anche dalla ricerca
    void Tile(int group, int slot, string shape, string name, Func<bool> on, Func<string> state, Action click)
    {
        var icon = new Path { Width = 16, Height = 16, Data = Icon(shape), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var value = Text("", 12, FontWeights.Normal);
        value.Foreground = new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x9F)); value.TextTrimming = TextTrimming.CharacterEllipsis;
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(40, 0, 6, 1) };
        words.Children.Add(Text(name, 13, FontWeights.SemiBold));
        words.Children.Add(value);
        var g = new Grid();
        g.Children.Add(icon); g.Children.Add(words);
        var b = new Button { Style = (Style)host.FindResource("Soft"), Width = 171, Height = 50, Content = g, Background = (Brush)host.FindResource("Card"), HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, HorizontalAlignment = slot % 2 == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, slot / 2 * 58, 0, 0) };
        b.Click += delegate { click(); RefreshSettings(); };
        groups[group].Children.Add(b);
        settings.Add(new Setting { Name = name, Shape = shape, Group = group, Tile = b });
        settingTiles.Add(delegate
        {
            icon.Fill = new SolidColorBrush(on() ? Lagoon : Color.FromRgb(0x6A, 0x6A, 0x70));
            value.Text = state();
        });
    }

    // Quali sezioni si vedono: quelle spente spariscono dalla rotella e dalla griglia
    void SectionsTile()
    {
        var cells = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(-3, -2, -3, -2) };
        groups[5].Children.Add(cells);
        foreach (var n in AllPages)
        {
            if (n == "Settings") continue;
            var name = n;
            var icon = new Path { Width = 16, Height = 16, Data = IconOf(name), HorizontalAlignment = HorizontalAlignment.Center };
            var label = new TextBlock { Text = PageName(name), FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            var sp = new StackPanel(); sp.Children.Add(icon); sp.Children.Add(label);
            var b = new Button { Style = (Style)host.FindResource("Soft"), Width = double.NaN, Height = 50, Margin = new Thickness(3, 2, 3, 2), Content = sp };
            b.Click += delegate { Flip("sezione." + name); ApplySections(); ShowSettings(5); };
            cells.Children.Add(b);
            settingTiles.Add(delegate
            {
                bool on = prefs.On("sezione." + name);
                b.Background = on ? new SolidColorBrush(LagoonDeep) : (Brush)host.FindResource("Card");
                icon.Fill = label.Foreground = new SolidColorBrush(on ? Lagoon : Color.FromRgb(0x6A, 0x6A, 0x70));
                b.ToolTip = on ? "Visibile: clicca per nasconderla" : "Nascosta: clicca per mostrarla";
            });
        }
        settings.Add(new Setting { Name = "Sezioni visibili", Shape = "GridIcon", Group = 5 });
    }

    void RefreshSettings() { if (ai != null) foreach (var r in settingTiles) r(); }

    // ---------- Sezioni e impostazioni dalla ricerca ----------

    // "voce" porta a "Voce nei video": si apre il gruppo giusto e il riquadro lampeggia
    List<Hit> OwnHits(string q)
    {
        var l = new List<Hit>(); q = Plain(q);
        if (q.Length < 2) return l;
        foreach (var p in Pages)
        {
            if (p == "Search") continue;
            var name = p; double s = Match(Plain(PageName(p)), Plain(PageWords(p)), q);
            if (s > 0) l.Add(new Hit { Name = PageName(p), Path = "droplet:" + p, Where = "Sezione di Droplet", Own = IconOf(p), Score = s + 1, Go = delegate { OpenPage(name); GoTo(name); } });
        }
        foreach (var a in Doable)
        {
            var one = a; double s = Match(Plain(a[0]), a[1], q);
            if (s > 0) l.Add(new Hit { Name = a[0], Path = "droplet:fai:" + a[0], Where = "Azione di Droplet", Own = Icon(a[2]), Score = s + .5, Go = delegate { if (one[2] == "InkIcon") PickColor(); else SeeScreen(); } });
        }
        foreach (var x in settings)
        {
            var one = x; double s = Match(Plain(x.Name), "", q);
            if (s > 0) l.Add(new Hit { Name = x.Name, Path = "droplet:imp:" + x.Name, Where = "Impostazioni di Droplet › " + GroupNames[x.Group], Own = Icon(x.Shape), Score = s, Go = delegate { OpenPage("Settings"); GoTo("Settings"); ShowSettings(one.Group); Flash(one.Tile); } });
        }
        l.Sort(delegate(Hit a, Hit b) { return b.Score.CompareTo(a.Score); });
        return l.Count > 2 ? l.GetRange(0, 2) : l;
    }
    static readonly string[][] Doable = { new[] { "Contagocce", "colore colori pipetta hex", "InkIcon" }, new[] { "Chiedi sullo schermo", "vedi immagine domanda ai", "AreaIcon" } };
    static string Plain(string s)
    {
        var b = new System.Text.StringBuilder();
        foreach (var c in s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)) if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) b.Append(c);
        return b.ToString();
    }
    // Ogni parola scritta deve essere l'inizio di una parola del nome (o di un suo sinonimo)
    static double Match(string name, string words, string q)
    {
        double s = 0; var w = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var x in w)
        {
            if (name.StartsWith(x)) s += 60; else if ((" " + name).Contains(" " + x)) s += 45; else if (x.Length > 2 && (" " + words).Contains(" " + x)) s += 30; else return 0;
        }
        return w.Length == 0 ? 0 : s / w.Length;
    }
    void OpenPage(string p) { holdUntil = DateTime.Now.AddSeconds(4); SetOpen(true); }
    void Flash(Button b)
    {
        if (b == null) return;
        var from = new SolidColorBrush(Color.FromRgb(0x1F, 0x6B, 0x5A)); b.Background = from;
        from.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(((SolidColorBrush)host.FindResource("Card")).Color, TimeSpan.FromMilliseconds(1100)) { BeginTime = TimeSpan.FromMilliseconds(350) });
    }
}
