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
            case "Music": return Lang.T("Musica", "Music"); case "Shelf": return Lang.T("Ripiano", "Shelf"); case "Clip": return Lang.T("Appunti", "Clipboard"); case "Capture": return Lang.T("Cattura", "Capture"); case "Timer": return "Timer";
            case "Controls": return Lang.T("Controlli", "Controls"); case "Ai": return Lang.T("Chat AI", "AI chat"); case "Search": return Lang.T("Cerca", "Search"); default: return Lang.T("Impostazioni", "Settings");
        }
    }
    static string PageWords(string p)
    {
        switch (p)
        {
            case "Music": return Lang.T("canzone brano spotify", "song track spotify canzone"); case "Shelf": return Lang.T("file download", "files download ripiano"); case "Clip": return Lang.T("copia incolla cronologia", "copy paste history appunti"); case "Capture": return Lang.T("screenshot foto video registra schermo testo ocr", "screenshot photo video record screen text ocr"); case "Timer": return Lang.T("sveglia cronometro minuti", "alarm countdown minutes");
            case "Controls": return Lang.T("volume audio cuffie casse microfono muto", "volume audio headphones speakers microphone mute"); case "Ai": return Lang.T("claude gemini gpt agente assistente", "claude gemini gpt agent assistant"); case "Settings": return Lang.T("opzioni preferenze", "options preferences"); default: return "";
        }
    }

    // ---------- Tutte le sezioni in un colpo d'occhio ----------

    bool showingAll;

    // Il pulsante della sezione aperta, al passaggio, diventa la griglia
    void WireTab(string name)
    {
        var b = F<Button>("Tab" + name); var icon = (Path)b.Content; var own = icon.Data; var grid = (Geometry)host.FindResource("GridIcon");
        b.ToolTip = PageName(name);
        b.MouseEnter += delegate { if (page == name && icon.Data != grid) { icon.Data = grid; b.ToolTip = Lang.T("Tutte le sezioni", "All sections"); } };
        b.MouseLeave += delegate { icon.Data = own; b.ToolTip = PageName(name); };
        b.Click += delegate
        {
            if (page == name) { ShowAll(!showingAll); return; }
            icon.Data = own; GoTo(name);
        };
    }

    void GoTo(string name)
    {
        ShowAll(false); if (name == "Settings") { OpenSettings(-1); return; } SelectPage(name);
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

    // Una riga: un interruttore (Flip), una scelta tra piu' cose (Options) o un pulsante (Do)
    class Setting
    {
        public string Name, Note, Words, Shape; public int Group; public Func<bool> On; public Func<string> Say; public Action Flip, Do; public Func<string> Button_;
        public string[] Options; public Func<int> At; public Func<int, bool> Pick; // Pick: falso se quei tasti sono gia' di un altro programma
        public Border Row; public Action Fresh, Spread; // solo mentre la riga si vede
    }

    static readonly string[] GroupNames = { "Notch", Lang.T("Avvisi", "Alerts"), Lang.T("Cattura", "Capture"), Lang.T("File e appunti", "Files & clips"), Lang.T("Cerca e AI", "Search & AI"), Lang.T("Sezioni", "Sections"), Lang.T("Informazioni", "About") };
    static readonly string[] GroupIcons = { "WindowIcon", "BellIcon", "CameraIcon", "FolderIcon", "SearchIcon", "GridIcon", "DropTile" };
    readonly List<Setting> settings = new List<Setting>();
    IntPtr hwnd;
    int settingsGroup = -1; // l'ultimo guardato

    // Per aggiungerne una basta una riga qui: compare nel suo gruppo e si trova anche dalla ricerca
    void Switch(int group, string shape, string name, string note, Func<bool> on, Action flip, string words = null) { settings.Add(new Setting { Group = group, Shape = shape, Name = name, Note = note, On = on, Flip = flip, Words = words }); }
    void Choice(int group, string shape, string name, string note, string[] options, Func<int> at, Func<int, bool> pick, Func<bool> on = null, string words = null) { settings.Add(new Setting { Group = group, Shape = shape, Name = name, Note = note, Options = options, At = at, Pick = pick, On = on, Words = words }); }
    void Push(int group, string shape, string name, string note, Func<string> button, Action go, string words = null, Func<string> say = null) { settings.Add(new Setting { Group = group, Shape = shape, Name = name, Note = note, Button_ = button, Do = go, Words = words, Say = say }); }
    // Due modi di fare la stessa cosa, salvati in una sola voce
    void Either(int group, string shape, string name, string note, string first, string second, Func<bool> isSecond, Action<bool> set, string words = null) { Choice(group, shape, name, note, new[] { first, second }, delegate { return isSecond() ? 1 : 0; }, delegate(int i) { if (isSecond() != (i == 1)) set(i == 1); return true; }, null, words); }
    void Keys(int group, string shape, string name, string note, Shortcut key, string saved, Action then = null)
    {
        var all = new List<string>(key.Names) { Lang.T("Spenta", "Off") }; int off = key.Names.Length;
        Choice(group, shape, name, note, all.ToArray(), delegate { return key.Name != null ? Array.IndexOf(key.Names, key.Name) : prefs[saved] == "no" || testDir != null ? off : -1; },
            delegate(int i) { if (!key.Only(i == off ? -1 : i)) return false; prefs[saved] = key.Name ?? "no"; if (then != null) then(); return true; }, delegate { return key.Name != null; }, Lang.T("scorciatoia tasti tastiera", "shortcut keys keyboard hotkey"));
    }

    void BuildSettings()
    {
        F<Button>("SettingsEnter").Click += delegate { OpenSettings(-1); };

        Switch(0, "StartIcon", Lang.T("Apri insieme a Windows", "Open with Windows"), null, delegate { return AutoStartOn; }, delegate { AutoStart = !AutoStart; }, Lang.T("avvio accensione", "startup boot"));
        Choice(0, "GlobeIcon", "Lingua / Language", null, new[] { "Italiano", "English" }, delegate { return Lang.En ? 1 : 0; }, delegate(int i) { if (Lang.En != (i == 1)) ChangeLanguage(); return true; }, null, "inglese italiano english italian");
        Choice(0, "PointerIcon", Lang.T("Come si apre", "How it opens"), null, new[] { Lang.T("Al passaggio del mouse", "On hover"), Lang.T("Subito, appena la tocchi", "Right away"), Lang.T("Solo con un clic", "Only on click") }, delegate { return prefs["apertura"] == "rapida" ? 1 : prefs["apertura"] == "clic" ? 2 : 0; }, delegate(int i) { prefs["apertura"] = i == 1 ? "rapida" : i == 2 ? "clic" : null; return true; }, null, Lang.T("apertura mouse passaggio", "opening mouse hover"));
        Switch(0, "WindowIcon", Lang.T("Si assottiglia", "Gets thinner"), Lang.T("Quando una finestra è a tutto schermo", "When a window is maximized"), delegate { return prefs.On("assottiglia"); }, delegate { Flip("assottiglia"); Retarget(); }, Lang.T("finestre grandi sottile", "large windows thin"));

        var mics = new List<string>(KeyNames) { Lang.T("Spento", "Off") };
        Choice(1, "KeysIcon", Lang.T("Muto rapido", "Quick mute"), Lang.T("Il microfono, da qualsiasi programma", "Your microphone, from any app"), mics.ToArray(), delegate { return hotkey != null ? Array.IndexOf(KeyNames, hotkey) : prefs["scorciatoia"] == "no" || testDir != null ? KeyNames.Length : -1; }, PickMute, delegate { return hotkey != null; }, Lang.T("scorciatoia tasti microfono", "shortcut keys microphone"));
        Switch(1, "MicOffIcon", Lang.T("Avviso muto nei giochi", "Mute alert in games"), Lang.T("Anche a schermo intero", "In full screen too"), delegate { return prefs.On("muto.schermointero"); }, delegate { Flip("muto.schermointero"); Retarget(); }, Lang.T("microfono", "microphone"));
        Switch(1, "TimerIcon", Lang.T("Suono a fine timer", "Sound when time's up"), null, delegate { return prefs.On("suono"); }, delegate { Flip("suono"); });
        Switch(1, "SparkIcon", Lang.T("Agenti AI al lavoro", "AI agents at work"), Lang.T("Ti dice quando hanno finito", "Tells you when they're done"), delegate { return prefs.On("agenti"); }, delegate { Flip("agenti"); WatchAgents(); }, "claude code codex");

        Keys(2, "CameraIcon", Lang.T("Foto rapida", "Quick photo"), null, shotKey, "scorciatoia.foto");
        Keys(2, "TextIcon", Lang.T("Testo rapido", "Quick text"), Lang.T("Copia le scritte che vedi", "Copies the text you see"), textKey, "scorciatoia.testo");
        Switch(2, "MicIcon", Lang.T("Voce nei video", "Voice in videos"), Lang.T("Registra anche il microfono", "Records your microphone too"), delegate { return prefs["video.voce"] == "si"; }, delegate { prefs["video.voce"] = prefs["video.voce"] == "si" ? null : "si"; });
        Switch(2, "TimerIcon", Lang.T("Conto alla rovescia", "Countdown"), Lang.T("3, 2, 1 prima di un video", "3, 2, 1 before a video"), delegate { return prefs.On("video.conto"); }, delegate { Flip("video.conto"); });
        Switch(2, "DownIcon", Lang.T("Salva le foto", "Save photos"), Lang.T("Nella cartella Immagini", "In your Pictures folder"), delegate { return prefs.On("foto.salva"); }, delegate { Flip("foto.salva"); });
        settings[settings.Count - 1].Say = delegate { return prefs.On("foto.salva") ? Lang.T("Nella cartella Immagini", "In your Pictures folder") : Lang.T("Restano solo negli appunti", "They stay on the clipboard only"); };
        Push(2, "FolderIcon", Lang.T("Le tue catture", "Your captures"), null, delegate { return Lang.T("Apri la cartella", "Open folder"); }, delegate { if (testDir == null) OpenCaptures(); });

        Switch(3, "DownIcon", Lang.T("Download nel ripiano", "Downloads on the shelf"), null, delegate { return prefs.On("download"); }, delegate { Flip("download"); WatchDownloads(); });
        Switch(3, "SparkIcon", Lang.T("File pronto", "File ready"), Lang.T("Te lo porge quando devi allegare", "Hands it to you when you attach"), delegate { return ReadyOn; }, delegate { Flip("file.pronto"); prefs["file.abitudini"] = null; }); // riaccendendola si riparte da capo
        Either(3, "ClipIcon", Lang.T("Clic su un appunto", "Clicking a clip"), null, Lang.T("Incolla subito", "Pastes right away"), Lang.T("Copia soltanto", "Copies only"), delegate { return prefs["appunti.clic"] == "copia"; }, delegate(bool b) { prefs["appunti.clic"] = b ? "copia" : null; RefreshClips(); });

        Keys(4, "SearchIcon", Lang.T("Apri Cerca", "Open Search"), null, searchKey, "scorciatoia.cerca", SearchHint);
        Keys(4, "ChatIcon", Lang.T("Apri la chat", "Open the chat"), null, chatKey, "scorciatoia.ai");
        Choice(4, "PenIcon", Lang.T("AI sul testo", "AI on text"), Lang.T("Selezionalo e premi", "Select it and press"), new[] { Lang.T("Ctrl due volte", "Ctrl twice"), "Ctrl+Alt+R", Lang.T("Spenta", "Off") }, delegate { var p = prefs["scorciatoia.testi"]; return p == null || p == "doppio" ? 0 : p == "no" ? 2 : 1; }, PickEdit, delegate { return prefs["scorciatoia.testi"] != "no"; }, Lang.T("scorciatoia tasti correggi traduci", "shortcut keys fix translate"));
        Either(4, "TextIcon", Lang.T("Dove appare il testo corretto", "Where fixed text shows up"), null, Lang.T("Accanto al testo", "Next to the text"), Lang.T("Nella notch", "In the notch"), delegate { return !prefs.On("testi.accanto"); }, delegate(bool b) { Flip("testi.accanto"); });
        Push(4, "KeyIcon", Lang.T("Chiave per l'AI", "AI key"), null, delegate { return Lang.T("Gestisci", "Manage"); }, delegate { CloseSettings(); if (testDir == null) Soon(420, delegate { StartChat(); EnterKey(true); }); }, "claude gemini gpt api");

        foreach (var n in AllPages)
        {
            if (n == "Settings") continue; var name = n;
            settings.Add(new Setting { Group = 5, Shape = SectionShape(name), Name = PageName(name), Words = Lang.T("sezione visibile nascondi mostra", "section visible hide show"), On = delegate { return prefs.On("sezione." + name); }, Flip = delegate { Flip("sezione." + name); ApplySections(); } });
        }

        Push(6, "DropTile", Lang.T("Aggiornamento", "Update"), Lang.T("Hai la ", "You have ") + Version, delegate { return newer != null ? Lang.T("Installa la ", "Install ") + newer.Number : Lang.T("Controlla", "Check"); }, delegate { if (newer != null) { CloseSettings(); Soon(420, Offer); } else if (testDir == null) CheckNow(); }, Lang.T("versione aggiorna", "version update"), delegate { return Lang.T("Hai la ", "You have ") + Version + checkSaid; });
        Switch(6, "BellIcon", Lang.T("Avvisami delle nuove versioni", "Tell me about new versions"), null, delegate { return UpdatesOn; }, delegate { Flip("aggiornamenti"); });
        Push(6, "SparkIcon", Lang.T("Cosa c'è di nuovo", "What's new"), null, delegate { return Lang.T("Leggi", "Read"); }, delegate { CloseSettings(); Soon(420, delegate { TellNews(true); }); }, Lang.T("novità", "news changelog"));
        Push(6, "GlobeIcon", Lang.T("Pagina su GitHub", "GitHub page"), null, delegate { return Lang.T("Apri", "Open"); }, delegate { if (testDir == null) launch("https://github.com/paninogamer54/Droplet", ""); });
    }
    static string SectionShape(string p) { switch (p) { case "Music": return "NoteIcon"; case "Shelf": return "FolderIcon"; case "Clip": return "ClipIcon"; case "Capture": return "CameraIcon"; case "Timer": return "TimerIcon"; case "Controls": return "ControlsIcon"; case "Ai": return "ChatIcon"; default: return "SearchIcon"; } }

    bool PickMute(int i)
    {
        if (i == KeyNames.Length) { if (hotkey != null && hwnd != IntPtr.Zero) Native.UnregisterHotKey(hwnd, 1); hotkey = null; prefs["scorciatoia"] = "no"; return true; }
        if (testDir != null || hwnd == IntPtr.Zero) { hotkey = KeyNames[i]; return true; } if (hotkey == KeyNames[i]) return true;
        int was = Array.IndexOf(KeyNames, hotkey); if (was >= 0) Native.UnregisterHotKey(hwnd, 1); hotkey = null;
        if (!TryHotkey(i)) { if (was >= 0) TryHotkey(was); return false; } prefs["scorciatoia"] = hotkey; return true;
    }
    bool PickEdit(int i)
    {
        var was = prefs["scorciatoia.testi"]; prefs["scorciatoia.testi"] = i == 0 ? "doppio" : i == 2 ? "no" : "Ctrl+Alt+R"; if (testDir != null) return true; LoadEditKey();
        if (i != 1 || editKey.Name == "Ctrl+Alt+R") return true; prefs["scorciatoia.testi"] = was; LoadEditKey(); return false;
    }

    // Le scritte nascono con la finestra: Droplet si chiude e torna subito, gia' nell'altra lingua
    void ChangeLanguage()
    {
        prefs["lingua"] = Lang.En ? "it" : "en"; prefs["testi.lingue"] = null; if (prefs["scorciatoia.cerca"] != null) prefs["scorciatoia.cerca"] = Lang.En ? prefs["scorciatoia.cerca"].Replace("Space", "Spazio") : prefs["scorciatoia.cerca"].Replace("Spazio", "Space"); if (testDir != null) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(typeof(NotchWindow).Assembly.Location, "--riapri") { UseShellExecute = false }); Close();
    }

    void Flip(string key) { prefs.Set(key, !prefs.On(key)); }
    void FlipThink() { ai.Think = !ai.Think; prefs["ai.ragiona"] = ai.Think ? "si" : null; }
    bool AutoStartOn { get { return testDir == null && AutoStart; } }
    string OpenLabel() { return prefs["apertura"] == "clic" ? Lang.T("Solo con un clic", "Only on click") : prefs["apertura"] == "rapida" ? Lang.T("Subito", "Right away") : Lang.T("Al passaggio", "On hover"); }
    double OpenDelay { get { return prefs["apertura"] == "clic" ? double.MaxValue : prefs["apertura"] == "rapida" ? 90 : 260; } }

    static TextBlock Text(string s, double size, FontWeight weight)
    {
        return new TextBlock { Text = s, FontSize = size, FontWeight = weight };
    }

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
            if (s > 0) l.Add(new Hit { Name = PageName(p), Path = "droplet:" + p, Where = Lang.T("Sezione di Droplet", "Droplet section"), Own = IconOf(p), Score = s + 1, Go = delegate { if (name != "Settings") OpenPage(name); GoTo(name); } });
        }
        foreach (var a in Doable)
        {
            var one = a; double s = Match(Plain(a[0]), a[1], q);
            if (s > 0) l.Add(new Hit { Name = a[0], Path = "droplet:fai:" + a[0], Where = Lang.T("Azione di Droplet", "Droplet action"), Own = Icon(a[2]), Score = s + .5, Go = delegate { if (one[2] == "InkIcon") PickColor(); else SeeScreen(); } });
        }
        foreach (var x in settings)
        {
            var one = x; double s = Match(Plain(x.Name), Plain(x.Words ?? ""), q);
            if (s > 0) l.Add(new Hit { Name = x.Name, Path = "droplet:imp:" + x.Name, Where = Lang.T("Impostazioni di Droplet › ", "Droplet settings › ") + GroupNames[x.Group], Own = Icon(x.Shape), Score = s, Go = delegate { OpenSettings(one.Group, one); } });
        }
        l.Sort(delegate(Hit a, Hit b) { return b.Score.CompareTo(a.Score); });
        return l.Count > 2 ? l.GetRange(0, 2) : l;
    }
    static readonly string[][] Doable = { new[] { Lang.T("Contagocce", "Color picker"), Lang.T("colore colori pipetta hex", "color colors eyedropper hex"), "InkIcon" }, new[] { Lang.T("Chiedi sullo schermo", "Ask about the screen"), Lang.T("vedi immagine domanda ai", "see image question ai"), "AreaIcon" } };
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
}
