// L'AI sul testo selezionato: lo legge da qualsiasi app, lo corregge, traduce o riassume, e lo rimette al suo posto.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

partial class NotchWindow
{
    class Job { public string Name, Doing, How; public bool Copy; }
    static readonly Job[] Jobs =
    {
        new Job { Name = Lang.T("Correggi", "Fix"), Doing = Lang.T("Correggo…", "Fixing…"), How = Lang.T("Correggi ortografia, grammatica e punteggiatura. Non cambiare lo stile né il significato, e non aggiungere nulla.", "Fix spelling, grammar and punctuation. Don't change the style or the meaning, and don't add anything.") },
        new Job { Name = Lang.T("Traduci", "Translate"), Doing = Lang.T("Traduco…", "Translating…") },
        new Job { Name = Lang.T("Riassumi", "Summarize"), Doing = Lang.T("Riassumo…", "Summarizing…"), How = Lang.T("Riassumi il testo in poche frasi chiare, nella sua stessa lingua.", "Summarize the text in a few clear sentences, in its own language."), Copy = true }
    };
    static readonly string[] Tongues =
    {
        Lang.T("Inglese", "English"), Lang.T("Italiano", "Italian"), Lang.T("Spagnolo", "Spanish"), Lang.T("Francese", "French"), Lang.T("Tedesco", "German"), Lang.T("Portoghese", "Portuguese"), Lang.T("Portoghese brasiliano", "Brazilian Portuguese"), Lang.T("Russo", "Russian"), Lang.T("Ucraino", "Ukrainian"), Lang.T("Cinese", "Chinese"), Lang.T("Cinese tradizionale", "Traditional Chinese"), Lang.T("Giapponese", "Japanese"), Lang.T("Coreano", "Korean"), Lang.T("Arabo", "Arabic"), "Hindi", Lang.T("Turco", "Turkish"), Lang.T("Polacco", "Polish"), Lang.T("Olandese", "Dutch"), Lang.T("Rumeno", "Romanian"), Lang.T("Greco", "Greek"),
        Lang.T("Albanese", "Albanian"), Lang.T("Armeno", "Armenian"), Lang.T("Azero", "Azerbaijani"), Lang.T("Basco", "Basque"), Lang.T("Bengalese", "Bengali"), Lang.T("Bielorusso", "Belarusian"), Lang.T("Bosniaco", "Bosnian"), Lang.T("Bulgaro", "Bulgarian"), Lang.T("Catalano", "Catalan"), Lang.T("Ceco", "Czech"), Lang.T("Croato", "Croatian"), Lang.T("Danese", "Danish"), Lang.T("Ebraico", "Hebrew"), "Esperanto", Lang.T("Estone", "Estonian"), "Filippino", Lang.T("Finlandese", "Finnish"), Lang.T("Gallese", "Welsh"), Lang.T("Georgiano", "Georgian"), Lang.T("Indonesiano", "Indonesian"), Lang.T("Irlandese", "Irish"), Lang.T("Islandese", "Icelandic"), Lang.T("Kazako", "Kazakh"), Lang.T("Latino", "Latin"), Lang.T("Lettone", "Latvian"), Lang.T("Lituano", "Lithuanian"), Lang.T("Macedone", "Macedonian"), Lang.T("Malese", "Malay"), Lang.T("Maltese", "Maltese"), Lang.T("Mongolo", "Mongolian"), Lang.T("Norvegese", "Norwegian"), Lang.T("Persiano", "Persian"), "Punjabi", Lang.T("Serbo", "Serbian"), Lang.T("Slovacco", "Slovak"), Lang.T("Sloveno", "Slovenian"), Lang.T("Svedese", "Swedish"), "Swahili", "Tamil", Lang.T("Thailandese", "Thai"), Lang.T("Ungherese", "Hungarian"), "Urdu", Lang.T("Vietnamita", "Vietnamese")
    };
    bool passLang; int langAt; readonly List<string> langs = new List<string>();
    const int MaxPassage = 20000;
    readonly Shortcut editKey = new Shortcut(6, "RWU"); // solo per chi la preferisce: su alcune tastiere Ctrl+Alt+lettera scrive un simbolo
    DoubleCtrl twice;
    // Ctrl due volte, oppure Ctrl+Alt+R, oppure niente
    void LoadEditKey()
    {
        if (twice == null) twice = new DoubleCtrl(delegate { if (!grabbing && !fullscreen) EditKeyPressed(); });
        var p = prefs["scorciatoia.testi"]; twice.Set(hwnd, p == null || p == "doppio");
        editKey.Set(99); if (p != null && p.StartsWith("Ctrl+")) editKey.Load(p);
    }
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);

    string passage, passResult, passError, passDoing, passDraft; // passage: il testo selezionato, null = chat normale
    bool passCopy, passOnlyCopy, grabbing; IntPtr passFrom; int passAt; CancellationTokenSource passing;
    readonly List<Button> passJobs = new List<Button>(); Button passPut, passTake;

    void BuildEdit()
    {
        F<ScrollViewer>("LangScroll").PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; var v = (ScrollViewer)s; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .5); };
        F<ScrollViewer>("LangScroll").ScrollChanged += delegate(object s, ScrollChangedEventArgs e) { var v = (ScrollViewer)s; bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; };
        F<Button>("AiText").Click += delegate { EditKeyPressed(); };
        for (int i = 0; i < Jobs.Length; i++)
        {
            var job = Jobs[i]; int n = i; var b = DropButton(job.Name); b.Width = 140; b.Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0);
            b.Click += delegate { passAt = n; if (passResult == null) Learned(passApp, n); if (job.Name == Lang.T("Traduci", "Translate")) Languages(true); else RunEdit(job); };
            b.MouseEnter += delegate { if (passing == null) { passAt = n; DrawEdit(); } };
            passJobs.Add(b); F<StackPanel>("PassJobs").Children.Add(b);
        }
        passPut = DropButton(Lang.T("Sostituisci", "Replace")); passPut.Click += delegate { PutPassage(); };
        passTake = DropButton(Lang.T("Copia", "Copy")); passTake.Click += delegate { TakePassage(); };
        F<StackPanel>("PassEnd").Children.Add(passPut); F<StackPanel>("PassEnd").Children.Add(passTake);
        F<ScrollViewer>("PassScroll").ScrollChanged += delegate(object s, ScrollChangedEventArgs e) { var v = (ScrollViewer)s; bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; };
        F<ScrollViewer>("PassScroll").PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e) { e.Handled = true; var v = (ScrollViewer)s; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .5); };
    }
    const double RowW = 436, Half = (RowW - 8) / 2; // due pulsanti: meta' e meta', da bordo a bordo
    Button PassButton(string text, double width)
    {
        return new Button { Style = (Style)host.FindResource("Soft"), Width = width, Height = 40, Focusable = false, Content = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center } };
    }

    Button DropButton(string text) { var b = PassButton(text, Half); b.Style = (Style)host.FindResource("Goccia"); return b; } // sta in una goccia di vetro sotto la notch

    double EditHeight { get { var p = F<StackPanel>("Passage"); DrawEdit(); p.UpdateLayout(); p.Measure(new Size(452, double.PositiveInfinity)); return BarH + p.DesiredSize.Height + 14; } }

    void DrawEdit()
    {
        if (passage == null) return; // mentre si chiude resta com'era
        bool done = passResult != null, wait = passing != null;
        var snip = F<TextBlock>("PassSnip"); snip.Visibility = done && passError == null || passLang ? Visibility.Collapsed : Visibility.Visible;
        snip.Text = passError ?? "“" + System.Text.RegularExpressions.Regex.Replace(passage.Trim(), @"\s+", " ") + "”";
        snip.Foreground = new SolidColorBrush(passError != null ? Coral : Dim);
        F<ScrollViewer>("LangScroll").Visibility = passLang ? Visibility.Visible : Visibility.Collapsed;
        F<ScrollViewer>("PassScroll").Visibility = done ? Visibility.Visible : Visibility.Collapsed;
        if (done) { var t = F<TextBlock>("PassText"); t.Text = passResult.Trim(); t.FlowDirection = System.Text.RegularExpressions.Regex.IsMatch(t.Text, @"^\P{L}*[\u0590-\u08FF]") ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; }
        for (int i = 0; i < passJobs.Count; i++) Lit(passJobs[i], i == passAt, wait && i != passAt);
        passPut.Visibility = passOnlyCopy ? Visibility.Collapsed : Visibility.Visible;
        bool copy = passCopy || passOnlyCopy;
        passPut.Width = Half; passTake.Width = Half;
        // Il primo pulsante e' quello che fa Invio
        var end = F<StackPanel>("PassEnd"); var first = copy ? passTake : passPut;
        if (end.Children[0] != first) { end.Children.Remove(first); end.Children.Insert(0, first); }
        passPut.Margin = new Thickness(copy ? 8 : 0, 0, 0, 0); passTake.Margin = new Thickness(copy ? 0 : 8, 0, 0, 0);
        Lit(passPut, !copy, wait); Lit(passTake, copy, wait);
        F<ScrollViewer>("PassScroll").Opacity = wait ? .45 : 1;
    }
    readonly Dictionary<Button, bool> lit = new Dictionary<Button, bool>();
    void Lit(Button b, bool on, bool dim)
    {
        b.Opacity = dim ? .4 : 1; bool was, known = lit.TryGetValue(b, out was); if (known && was == on) return;
        lit[b] = on; if (glassOn) Wake(); var text = (TextBlock)b.Content; // il colore sfuma da un pulsante all'altro
        b.Background = Blend(b.Background, on ? Color.FromArgb(0xB8, LagoonDeep.R, LagoonDeep.G, LagoonDeep.B) : ((SolidColorBrush)host.FindResource("Card")).Color, known);
        text.Foreground = Blend(text.Foreground, on ? Lagoon : Colors.White, known);
    }
    static Brush Blend(Brush from, Color to, bool soft)
    {
        var f = from as SolidColorBrush; var b = new SolidColorBrush(to); if (!soft || f == null) return b;
        b.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(f.Color, to, TimeSpan.FromMilliseconds(170)) { EasingFunction = new System.Windows.Media.Animation.QuadraticEase() }); return b;
    }

    // ---------- Lingue ----------

    void Languages(bool on)
    {
        if (passing != null) return;
        passLang = on; langAt = 0; F<TextBox>("ChatBox").Text = "";
        if (on) { DrawLangs(); F<ScrollViewer>("LangScroll").ScrollToTop(); }
        RefreshAi(); Retarget();
        if (testDir == null) F<TextBox>("ChatBox").Focus();
    }

    // Le ultime usate per prime; scrivendo si filtra. Una lingua che non c'e' si puo' scrivere lo stesso
    void DrawLangs()
    {
        var q = Plain(F<TextBox>("ChatBox").Text.Trim()); langs.Clear();
        var all = new List<string>((prefs["testi.lingue"] ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); if (passForeign) { var mine = MyTongue(); all.Remove(mine); all.Insert(0, mine); } foreach (var t in Tongues) if (!all.Contains(t)) all.Add(t);
        foreach (var t in all) if (Plain(t).StartsWith(q) || Plain(t).Contains(" " + q)) langs.Add(t);
        bool own = langs.Count == 0; if (own) { var w = F<TextBox>("ChatBox").Text.Trim(); langs.Add(char.ToUpper(w[0]) + w.Substring(1)); }
        langAt = Math.Max(0, Math.Min(langs.Count - 1, langAt));
        var list = F<WrapPanel>("LangList"); list.Children.Clear();
        for (int i = 0; i < langs.Count; i++)
        {
            int n = i; var name = langs[i]; var b = Row(32, 11); b.Width = own ? 436 : 145;
            b.Child = new TextBlock { Text = own ? Lang.T("Traduci in “", "Translate into “") + name + "”" : name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 6, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            b.MouseEnter += delegate { langAt = n; LightLang(false); };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Translate(name); };
            list.Children.Add(b);
        }
        F<ScrollViewer>("LangScroll").Height = Math.Min(5, own ? 1 : (langs.Count + 2) / 3) * 32 + 4; if (chatting) Retarget();
        LightLang(false);
    }
    void LightLang(bool show)
    {
        var l = F<WrapPanel>("LangList").Children;
        for (int i = 0; i < l.Count; i++)
        {
            var b = (Border)l[i]; bool on = i == langAt; b.Background = on ? new SolidColorBrush(LagoonDeep) : (Brush)Brushes.Transparent;
            ((TextBlock)b.Child).Foreground = new SolidColorBrush(on ? Lagoon : Colors.White); if (on && show) b.BringIntoView();
        }
    }
    void Translate(string to)
    {
        var used = new List<string>((prefs["testi.lingue"] ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); used.Remove(to); used.Insert(0, to); if (used.Count > 3) used.RemoveRange(3, used.Count - 3);
        prefs["testi.lingue"] = string.Join("|", used.ToArray()); passLang = false;
        RunEdit(new Job { Doing = Lang.T("Traduco in ", "Translating into ") + to.ToLower() + "…", How = Lang.T("Traduci il testo in questa lingua: ", "Translate the text into this language: ") + to + Lang.T(". Deve suonare naturale per chi la parla, con lo stesso tono dell'originale.", ". It must sound natural to its speakers, with the same tone as the original.") });
    }
    bool LangKeys(KeyEventArgs e)
    {
        int step = e.Key == Key.Down ? 3 : e.Key == Key.Up ? -3 : e.Key == Key.Right || e.Key == Key.Tab ? 1 : e.Key == Key.Left ? -1 : 0;
        if (e.Key == Key.Escape) Languages(false);
        else if (e.Key == Key.Enter) Translate(langs[langAt]);
        else if (step != 0) { if (langAt + step >= 0 && langAt + step < langs.Count) langAt += step; LightLang(true); }
        else return false;
        return true;
    }

    // ---------- Prendere il testo ----------

    // Nei terminali Ctrl+C interrompe il programma in corso, e incollare piu' righe le eseguirebbe
    static readonly HashSet<string> Terminals = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "WindowsTerminal", "OpenConsole", "conhost", "cmd", "powershell", "pwsh", "mintty", "wezterm-gui", "alacritty", "putty", "kitty", "Tabby", "Hyper", "wsl", "bash" };
    static readonly HashSet<string> Mixed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Code", "Code - Insiders", "Cursor", "Windsurf", "VSCodium" }; // editor con un terminale dentro

    async void EditKeyPressed()
    {
        if (TourKey("testo")) return;
        if (chatting && passage != null) { StopChat(true); return; }
        if (chatting || searching || capturing || countdown > 0 || grabbing) return;
        var from = Native.GetForegroundWindow(); if (from == IntPtr.Zero || from == hwnd) return;
        if (beside != null) EndBeside(false); passSpot = Rect.Empty; if (BesideOn) SeekSpot(from);
        string app, id; Front.Describe(from, out app, out id);
        bool hintSaid = false, terminal = Terminals.Contains(app ?? "") && part != "26"; string why = null, text = null;
        grabbing = true; HintSoon();
        try
        {
            if (await KeysUp() && Native.GetForegroundWindow() == from)
            {
                var old = Keep(); uint seq = GetClipboardSequenceNumber();
                Press(terminal || Mixed.Contains(app ?? "") ? 0x2D : 0x43);
                // Quasi tutte le app rispondono subito. Dopo un attimo lo si dice, ma si resta in ascolto per quelle lente
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 900 && GetClipboardSequenceNumber() == seq)
                {
                    if (!hintSaid && clock.ElapsedMilliseconds > 320) { hintSaid = true; SayHint(); }
                    await Task.Delay(15);
                }
                if (GetClipboardSequenceNumber() != seq)
                {
                    await Task.Delay(40);
                    for (int i = 0; i < 6; i++)
                        try
                        {
                            var d = Clipboard.GetDataObject();
                            if (d != null && Private(d)) why = Lang.T("È un testo protetto", "That's protected text");
                            else if (d != null && d.GetDataPresent(DataFormats.UnicodeText)) text = d.GetData(DataFormats.UnicodeText) as string;
                            break;
                        }
                        catch { }
                    Restore(old);
                    await Task.Delay(80); // l'avviso degli appunti arriva dopo: non va ricordato
                }
            }
        }
        finally { grabbing = false; }
        if (text != null && Service.LooksLikeKey(text)) { text = null; why = Lang.T("È una chiave: non la mando", "That's a key: I won't send it"); }
        if (text != null && text.Length > MaxPassage) { text = null; why = Lang.T("Troppo lungo: selezionane meno", "Too long: select less"); }
        if (string.IsNullOrWhiteSpace(text))
        {
            if (why != null) { EndHint(); Fail(why); } else if (!hintSaid) SayHint();
            return;
        }
        EndHint();
        StartEdit(text, from, terminal);
    }

    void StartEdit(string text, IntPtr from, bool onlyCopy)
    {
        var box = F<TextBox>("ChatBox"); passDraft = box.Text; box.Text = "";
        passage = text; passResult = passError = null; passFrom = from; passOnlyCopy = onlyCopy; passCopy = passLang = false; passApp = AppOf(from); passForeign = ForeignText(text); passAt = passForeign ? 1 : UsualJob(passApp);
        F<ScrollViewer>("PassScroll").ScrollToTop();
        StartChat();
        if (!chatting) CloseEdit();
    }
    void CloseEdit()
    {
        if (passage == null) return;
        if (passing != null) { passing.Cancel(); passing = null; }
        passage = null; passLang = false; F<TextBox>("ChatBox").Text = passDraft ?? ""; passDraft = null;
    }

    // Finche' i tasti della scorciatoia sono premuti, Ctrl+C arriverebbe sbagliato
    static async Task<bool> KeysUp()
    {
        for (int i = 0; i < 80; i++)
        {
            bool down = false; foreach (var k in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 0x0D, 1, 'R', 'W', 'U' }) down |= (GetAsyncKeyState(k) & 0x8000) != 0;
            if (!down) return true;
            await Task.Delay(25);
        }
        return false;
    }
    static void Press(int key)
    {
        int ext = key == 0x2D ? 1 : 0;
        keybd_event(0x11, 0, 0, UIntPtr.Zero); keybd_event((byte)key, 0, ext, UIntPtr.Zero);
        keybd_event((byte)key, 0, ext | 2, UIntPtr.Zero); keybd_event(0x11, 0, 2, UIntPtr.Zero);
    }

    // Gli appunti tornano com'erano, compreso l'eventuale "non ricordarmi" dei gestori di password
    static readonly string[] Formats = { DataFormats.UnicodeText, DataFormats.Html, DataFormats.Rtf, DataFormats.FileDrop, DataFormats.Dib, "PNG", "Preferred DropEffect", "ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" };
    static DataObject KeepNow()
    {
        var d = Clipboard.GetDataObject(); if (d == null) return null;
        var o = new DataObject(); bool any = false;
        foreach (var f in Formats)
            try { if (d.GetDataPresent(f, false)) { var v = d.GetData(f, false); if (v != null) { o.SetData(f, v, false); any = true; } } } catch { }
        return any ? o : null;
    }
    static DataObject Keep() { for (int i = 0; i < 4; i++) try { return KeepNow(); } catch { Thread.Sleep(25); } return null; }
    void Restore(DataObject old)
    {
        for (int i = 0; i < 6; i++)
            try { if (old == null) Clipboard.Clear(); else Clipboard.SetDataObject(old, true); ownCopy = GetClipboardSequenceNumber(); return; }
            catch { Thread.Sleep(30); }
    }

    // ---------- Farlo elaborare ----------

    async void RunEdit(Job job)
    {
        if (passage == null || passing != null || service == null) return;
        if (passResult == null && BesideOn && GlassAllowed()) { StartBeside(job); return; }
        var me = passing = new CancellationTokenSource(); passDoing = job.Doing; passError = null;
        passLang = false; F<TextBox>("ChatBox").Text = ""; RefreshAi(); Retarget(); Patience(me);
        var s = service; var m = model; var source = passResult ?? passage; string result = null, error = null;
        try
        {
            result = await Task.Run(async delegate
            {
                if (s.Local && !await ai.Awake(s, me.Token)) throw new AiError(s.Name + Lang.T(" non risponde: aprilo e riprova", " isn't responding: open it and try again"));
                return await ai.Edit(s, m, source, job.How, me.Token);
            });
        }
        catch (OperationCanceledException) { }
        catch (AiError e) { error = e.Message; }
        catch (Exception) { error = Lang.T("Qualcosa è andato storto, riprova", "Something went wrong, try again"); }
        if (passing != me) return; // chiusa o annullata nel frattempo
        passing = null; passError = error;
        if (result != null) { passResult = result; passCopy = job.Copy || passCopy; F<ScrollViewer>("PassScroll").ScrollToTop(); }
        RefreshAi(); Retarget();
        if (result != null) { var p = F<ScrollViewer>("PassScroll"); p.BeginAnimation(OpacityProperty, null); p.Opacity = 1; var t = F<TextBlock>("PassText"); t.UpdateLayout(); Unveil(t, Math.Max(60, t.ActualWidth), Math.Min(236, t.ActualHeight)); }
    }

    // Se ci mette tanto lo si dice, insieme a come fermarla
    async void Patience(CancellationTokenSource me)
    {
        await Task.Delay(9000);
        if (passing == me) { passDoing = Lang.T("Ci sta mettendo un po'… Esc la ferma", "Taking a while… Esc stops it"); ChatGhost(); }
        else if (asking == me && passage == null) { slowAnswer = true; ChatGhost(); }
    }
    bool slowAnswer;

    // ---------- Usarlo ----------

    void TakePassage()
    {
        if (passResult == null || passing != null) return;
        var t = passResult; StopChat(true); CopyOut(t);
    }
    void CopyOut(string t)
    {
        bool ok = testDir != null && part != "14" || PutClip(new Clip { Text = t });
        if (ok && testDir == null) { ownCopy = 0; ClipboardChanged(); } // questo si', si ritrova negli appunti
        if (ok) Notice(null, Lang.T("Copiato", "Copied"), "PenIcon"); else Fail(Lang.T("Appunti occupati, riprova", "Clipboard busy, try again"));
    }

    string passSteps = ""; // per le prove: cosa e' successo rimettendo il testo
    async void PutPassage()
    {
        if (passResult == null || passing != null) return;
        if (passOnlyCopy) { TakePassage(); return; }
        var text = passResult; var from = passFrom;
        await KeysUp(); // un Invio ancora premuto finirebbe nell'altra app, al posto della selezione
        if (passage == null) return;
        StopChat(true); await PasteInto(text, from);
    }
    async Task PasteInto(string text, IntPtr from)
    {
        if (testDir != null && part != "14" && part != "26") { Notice(null, Lang.T("Sostituito", "Replaced"), "PenIcon"); return; }
        grabbing = true;
        try
        {
            int tries = 0; for (; tries < 40 && Native.GetForegroundWindow() != from; tries++) await Task.Delay(25);
            bool there = Native.GetForegroundWindow() == from; passSteps = "tornata dopo " + tries + ": " + there; var old = there ? Keep() : null;
            if (!there) EndGlow(false);
            if (!PutClip(new Clip { Text = text })) { EndGlow(false); Fail(Lang.T("Appunti occupati, riprova", "Clipboard busy, try again")); return; }
            if (!there) { Notice(null, Lang.T("Copiato, incollalo tu", "Copied, paste it yourself"), "PenIcon"); return; }
            var mine = ownCopy; await Task.Delay(60);
            Press(0x56); LandGlow(text);
            Notice(null, Lang.T("Sostituito", "Replaced"), "PenIcon");
            await Task.Delay(1000); // le app lente leggono gli appunti con calma
            if (GetClipboardSequenceNumber() == mine) { Restore(old); await Task.Delay(80); }
        }
        finally { grabbing = false; }
    }

    // Con la casella vuota: frecce per scegliere, Invio per fare. Scrivendo si chiede altro.
    void EditKeys(KeyEventArgs e)
    {
        if (passLang) { if (LangKeys(e)) e.Handled = true; return; }
        var text = F<TextBox>("ChatBox").Text.Trim(); bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        if (e.Key == Key.Escape) { if (passing != null) { passing.Cancel(); passing = null; RefreshAi(); } else StopChat(true); }
        else if (e.Key == Key.Enter) EnterEdit(text);
        else if (text.Length == 0 && passResult == null && passing == null && (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Tab)) { passAt = (passAt + (e.Key == Key.Left ? Jobs.Length - 1 : 1)) % Jobs.Length; DrawEdit(); }
        else if (ctrl && e.Key == Key.C && F<TextBox>("ChatBox").SelectionLength == 0 && passResult != null) TakePassage();
        else if (passResult != null && (e.Key == Key.PageDown || e.Key == Key.PageUp)) { var v = F<ScrollViewer>("PassScroll"); v.ScrollToVerticalOffset(v.VerticalOffset + (e.Key == Key.PageDown ? 150 : -150)); }
        else if (!(ctrl && e.Key == Key.N)) return;
        e.Handled = true;
    }
    void EnterEdit(string text)
    {
        if (passing != null) return;
        if (text.Length > 0) RunEdit(new Job { Doing = Lang.T("Ci penso…", "Thinking…"), How = text });
        else if (passResult == null) { if (Jobs[passAt].Name == Lang.T("Traduci", "Translate")) Languages(true); else RunEdit(Jobs[passAt]); }
        else if (passCopy) TakePassage(); else PutPassage();
    }
}
