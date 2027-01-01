// Prove del vetro (--test <cartella> 23): finestre vere in alto a sinistra sullo schermo, per qualche secondo.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

partial class NotchWindow
{
    static UIElement Page_(bool dark)
    {
        var c = new StackPanel { Background = dark ? new SolidColorBrush(Color.FromRgb(0x1E, 0x1F, 0x24)) : Brushes.White }; c.Children.Add(new Border { Height = 74, Background = new SolidColorBrush(dark ? Color.FromRgb(0x2A, 0x2C, 0x33) : Color.FromRgb(0xE9, 0xEE, 0xF6)) });
        for (int i = 0; i < 22; i++) c.Children.Add(new TextBlock { Margin = new Thickness(40, i == 0 ? 20 : 5, 0, 0), FontSize = i % 7 == 0 ? 22 : 14, Foreground = i % 7 == 0 ? new SolidColorBrush(Color.FromRgb(0x1A, 0x5F, 0xD0)) : dark ? Brushes.LightGray : Brushes.Black, Text = "Una pagina qualsiasi con del testo scritto sopra, per vedere se dietro al vetro disturba la lettura delle parole." });
        return c;
    }
    // "Fai uno screenshot e dimmi cosa devo fare" (con falsi24.js)
    async Task TestLook()
    {
        cursor = delegate { return new Point(0, 270); }; var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); if (fake == null) return;
        foreach (var n in new[] { "claude", "openai", "groq" }) { Service.Get(n).Url = fake + "/" + n; ai.SetKey(n, "finta"); }
        foreach (var n in new[] { "claude", "openai", "groq" })
        {
            service = Service.Get(n); model = n == "claude" ? "claude-opus-5-6" : "finto"; modelLists[n] = new System.Collections.Generic.List<string> { model }; RefreshAi(); StartChat(); await Task.Delay(500); bool stayed = true;
            AskAi("ok, vabbè, fai uno screenshot e dimmi cosa devo fare"); var t0 = DateTime.Now; while (asking != null && (DateTime.Now - t0).TotalSeconds < 15) { stayed &= chatting && open; await Task.Delay(20); }
            await Task.Delay(600); Check(n + ": la chat resta aperta mentre guarda", stayed); Check(n + ": e la risposta si legge: " + (talk.Count > 0 ? talk[0].Answer : "(niente)"), chatting && talk.Count == 1 && talk[0].Answer.StartsWith("Vedo lo schermo") && h.X == ChatHeight && h.X > BarH + 40); Check(n + ": la notch torna visibile alle catture", !capturing && !hidden); Shot("k-" + n, 420);
            StopChat(true); await Task.Delay(800);
        }
        service = Service.Get("claude"); model = "claude-opus-5-6"; StartChat(); await Task.Delay(400); AskAi("guarda e aiutami"); await Task.Delay(300); StopChat(true); await Until(delegate { return asking == null; }, 9000); await Task.Delay(300); Check("chiusa da te mentre guarda: la risposta ti aspetta", unread && talk.Count == 1);
        StartChat(); await Task.Delay(500); Check("e riaprendo c'e'", talk.Count == 1 && h.X > BarH + 40); StopChat(true); await Task.Delay(700);
        files.Clear(); visiting.Clear(); StartChat(); await Task.Delay(400); AskAi("fai uno screenshot"); await Until(delegate { return asking == null; }, 9000); await Task.Delay(300); Check("solo screenshot: come prima, lo fa e basta", !chatting && talk.Count == 0 && !unread); await Until(delegate { return flight == null; }, 3000); await Task.Delay(300); Check("ed e' nel ripiano", files.Count == 1); await Task.Delay(2600);
    }

    void ShowStepForTest() { OpenTour(5); }
    async Task TestGlass()
    {
        cursor = delegate { return new Point(0, 470); }; Left = 20; Top = 0;
        var stage = new Grid(); var bg = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Left = 0, Top = 0, Width = 760, Height = 540, Content = stage, Background = Brushes.Black };
        bg.Show(); SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); SetWindowPos(new WindowInteropHelper(bg).Handle, hwnd, 0, 0, 0, 0, 0x13);
        var wall = Environment.GetEnvironmentVariable("DROPLET_SFONDO"); var img = new BitmapImage(); img.BeginInit(); img.StreamSource = new MemoryStream(File.ReadAllBytes(wall)); img.EndInit();
        Func<string, Task> snap = async delegate(string n) { await Task.Delay(120); var b = Grab.Image(new Int32Rect(0, 0, 760, 540)); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path_(testDir, n + ".png"))) e.Save(f); };
        foreach (var n in new[] { "claude", "lmstudio" }) Service.Get(n).Url = "http://127.0.0.1:9";
        service = Service.Get("claude"); model = "claude-opus-5-6"; modelLists["claude"] = new System.Collections.Generic.List<string> { model, "claude-sonnet-5-6", "claude-haiku-5-5" }; RefreshAi();
        RefreshSettings(); AddFiles(new[] { wall });
        var what_ = Environment.GetEnvironmentVariable("DROPLET_VETRO") ?? "abc"; 
        if (what_.Contains("g") || what_.Contains("k"))
        {
            // La presentazione del primo avvio, usata davvero
            bool white = what_.Contains("2"); string tag = white ? "b" : "a"; stage.Children.Add(white ? Page_(false) : (UIElement)new Image { Source = img, Stretch = Stretch.UniformToFill }); files.Clear(); visiting.Clear(); RefreshShelf(); service = null; RefreshAi();
            Action<Button> press = delegate(Button b) { b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
            Action<int> spin = delegate(int d) { F<Grid>("Tour").RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120 * d) { RoutedEvent = UIElement.MouseWheelEvent }); };
            if (what_.Contains("g")) {
            StartTour(); await Task.Delay(1000); await snap(tag + "g0"); Check("si presenta", touring && open && h.X == TourH && dripping == F<StackPanel>("TourEnd") && prefs["benvenuto"] == "da finire"); await Task.Delay(700); Check("non si chiude se il mouse e' altrove", open);
            press(tourGo); await Task.Delay(900); await snap(tag + "g1"); Check("poi si chiude e aspetta il mouse", !open && tourWait && h.X == 30 && hinting);
            cursor = delegate { return new Point(360, 5); }; Enter(); await Until(delegate { return open; }, 2000); await Task.Delay(900); await snap(tag + "g2"); cursor = delegate { return new Point(0, 470); }; Check("passandoci sopra va avanti", touring && tourAt == 1 && !hinting && F<TextBlock>("CHintText").Text.StartsWith("Seleziona"));
            for (int i = 0; i < 4; i++) { spin(1); await Task.Delay(140); } spin(-1); await Task.Delay(500); await snap(tag + "g3"); Check("la rotellina gira le sezioni: " + tourText.Text, tourPage == 3 && tourText.Text.Contains("Cattura") && page != "Capture");
            press(tourGo); await Task.Delay(600); await snap(tag + "g4"); StartSearch(); await Task.Delay(60); StartChat(); Check("i tasti si accendono e non aprono nulla", !searching && !chatting && (string)tourKeys["cerca"].Tag == "visto"); await Task.Delay(400); await snap(tag + "g5"); EditKeyPressed(); await Task.Delay(400); await snap(tag + "g6"); Check("tutti e tre: " + tourText.Text, tourText.Text.StartsWith("Perfetto"));
            press(tourGo); await Task.Delay(1400); await snap(tag + "g7"); AddFiles(new[] { wall }); TourDropped(1); await Task.Delay(700); await snap(tag + "g8"); Check("il file resta nel ripiano", files.Count == 1);
            press(tourGo); await Task.Delay(1300); await snap(tag + "g9"); press(tourSkip); await Task.Delay(1500); await snap(tag + "gA"); Check("ultimo passo", tourAt == 5 && ((TextBlock)tourGo.Content).Text == "Collega l'AI");
            press(tourGo); await Task.Delay(1000); await snap(tag + "gB"); Check("apre la scelta dell'AI", chatting && !touring && dripping == F<StackPanel>("ChatSetup") && prefs["benvenuto"] == "fatto"); StopChat(false); await Task.Delay(1000);
            Check("poi tutto torna com'era", h.X == 30 && !glassOn && dripping == null && !animating && host.Height == 280);
            StartTour(); await Task.Delay(500); press(tourSkip); await Task.Delay(1000); Check("saltata subito: chiusa e pulita", !touring && !open && typing == null && h.X == 30 && host.Height == 280); ShowStepForTest(); await Task.Delay(800); press(tourSkip); await Task.Delay(500); await snap(tag + "gC"); Check("alla fine saluta", ShotOn && note == "Tutto pronto"); await Until(delegate { return !ShotOn && !animating; }, 6000); Check("e poi si ferma: " + animating + " " + ShotOn + " " + h.X, !ShotOn && !animating && h.X == 30);
            StartTour(); await Task.Delay(300); press(tourGo); await Task.Delay(700); StartSearch(); await Task.Delay(400); Check("se ignori l'invito i tasti funzionano lo stesso", searching && !tourWait && !hinting); StopSearch(false); await Task.Delay(700);
            }
            Service.Get("gemini").Url = "http://127.0.0.1:9"; string gone = null; launch = delegate(string f, string x) { gone = f; }; service = null; StartChat(); await Task.Delay(500); EnterKey(true); await Task.Delay(900); await snap(tag + "gD"); Check("sotto la chiave ci sono i due pulsanti", dripping == F<StackPanel>("KeyEnd") && drip.X == 1 && dripping.Opacity > .9);
            press(keyGo); await Task.Delay(700); Check("apre la pagina delle chiavi di Google e si toglie di mezzo: " + gone, gone == KeyPage && !chatting && !open && KeyWaiting);
            files.Clear(); RefreshShelf(); await Task.Delay(600); await snap(tag + "gF"); Check("la pillola resta li' e lo dice: " + F<TextBlock>("CText").Text, leftAct == "key" && F<TextBlock>("CText").Text == "Aspetto la chiave" && h.X == 30 && !animating);
            foreach (var typed in new[] { "mario.rossi@gmail.com", "Passw0rd!lunga", "482913" }) await Remember(new DataObject(DataFormats.UnicodeText, typed)); fullscreen = true; Retarget(); await Task.Delay(300); fullscreen = false; Retarget(); keyWait = keyWait.AddMinutes(-50);
            cursor = delegate { return new Point(360, 5); }; Enter(); await Until(delegate { return open; }, 2000); await Task.Delay(600); Check("passandoci sopra si apre senza prendere la tastiera: " + F<TextBlock>("AiPillText").Text, open && !chatting && page == "Ai" && F<TextBlock>("AiPillText").Text == "Aspetto la chiave"); cursor = delegate { return new Point(0, 470); }; await Until(delegate { return !open && !animating; }, 3000);
            title = "Brano"; playing = true; RefreshMusic(); await Task.Delay(900); await snap(tag + "gG"); Check("con la musica si stacca lei", leftAct == "music" && bubbles[0].Activity == "key"); playing = false; RefreshMusic(); await Task.Delay(700);
            Check("dopo un accesso di 50 minuti aspetta ancora", KeyWaiting && leftAct == "key"); StartChat(); await Task.Delay(700); Check("aprendola si trova il posto per la chiave", enteringKey && chatting); StopChat(false); await Task.Delay(700); Check("richiusa, continua ad aspettare", KeyWaiting && leftAct == "key"); clips.Clear();
            await Remember(new DataObject(DataFormats.UnicodeText, "testo qualsiasi")); Check("un testo normale non la riapre", !chatting && clips.Count == 1); await Remember(new DataObject(DataFormats.UnicodeText, "AIzaSyFINTA_solo_per_la_prova_000000000")); await Task.Delay(900); await snap(tag + "gE");
            Check("copiata la chiave si riapre con la chiave dentro", chatting && enteringKey && keyOwner == Service.Get("gemini") && !KeyWaiting && ((TextBlock)keyGo.Content).Text == "Usa questa chiave" && clips.Count == 1); press(keyBack); await Task.Delay(300); await Until(delegate { return !animating; }, 2500); Check("indietro", !KeyWaiting && !enteringKey && dripping == F<StackPanel>("ChatSetup") && drip.X == 1 && dripping.Opacity > .9); StopChat(false); await Task.Delay(700);
            await Remember(new DataObject(DataFormats.UnicodeText, "AIzaSyFINTA_solo_per_la_prova_000000000")); Check("fuori da quel momento una chiave copiata non fa nulla", !chatting && clips.Count == 1);
            Check("Gemini parte dal 3.1 Flash Lite", Ai.Default(Service.Get("gemini"), new System.Collections.Generic.List<string> { "gemini-3.8-flash", "gemini-3.1-flash-lite-preview" }) == "gemini-3.1-flash-lite-preview");
            bg.Close(); return;
        }
        if (what_.Contains("s"))
        {
            stage.Children.Add(Page_(false)); F<Grid>("Notch").IsHitTestVisible = false; int bad = 0; var had = service;
            for (int i = 0; i < 16; i++)
            {
                int wait = new[] { 20, 60, 110, 160, 220, 300, 420, 700 }[i % 8];
                if (i % 4 == 3) { service = null; StartChat(); } else { StartEdit("ciao marco", IntPtr.Zero, false); await Task.Delay(wait); passResult = "Ciao Marco, a domani."; RefreshAi(); Retarget(); }
                await Task.Delay(wait); if (i % 5 == 4) { Choose(true); await Task.Delay(wait); Choose(false); await Task.Delay(wait); }
                StopChat(false); if (i % 3 == 2) { await Task.Delay(90); StartChat(); await Task.Delay(wait); StopChat(false); } service = had; await Task.Delay(1000);
                bool ok = h.X == 30 && !glassOn && dripping == null && !animating && host.Height == 280 && drip.X == 0 && glass.Visibility != Visibility.Visible; if (!ok) { bad++; log.AppendLine("giro " + i + ": alta " + h.X + "/" + h.Target + " vetro " + glassOn + " gocce " + (dripping != null) + " " + drip.X + " si muove " + animating + " finestra " + host.Height); }
            }
            Check("16 chiusure interrotte a meta': torna sempre com'era", bad == 0); bg.Close(); return;
        }
        if (what_.Contains("f"))
        {
            // Lo stacco, un passo alla volta: 240 immagini per ogni secondo vero
            foreach (var look in new[] { "sfondo", "bianco" }) if (!what_.Contains("1") && !what_.Contains("2") || what_.Contains(look == "sfondo" ? "1" : "2"))
            {
                stage.Children.Clear(); stage.Children.Add(look == "sfondo" ? (UIElement)new Image { Source = img, Stretch = Stretch.UniformToFill } : Page_(false)); await Task.Delay(250);
                var dir = Path_(testDir, "film-" + look); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); int shot_ = 0;
                                Func<int, Task> roll = async delegate(int n)
                {
                    CompositionTarget.Rendering -= Frame; animating = true;
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 30 == 0) SetWindowPos(new WindowInteropHelper(bg).Handle, hwnd, 0, 0, 0, 0, 0x13); Advance(1 / 240.0); await Dispatcher.InvokeAsync(delegate { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); Grab.DwmFlush(); Grab.DwmFlush();
                        var b = Grab.Image(new Int32Rect(110, 0, 540, 230)); var e = new BmpBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path_(dir, (shot_++).ToString("000") + ".bmp"))) e.Save(f);
                    }
                    animating = false;
                };
                if (what_.Contains("t"))
                {
                    StartEdit("ciao marco, domani nn riesco", IntPtr.Zero, false); await Task.Delay(1100); var one = passJobs[0]; var two = passJobs[1]; Func<double, Point> over = delegate(double x) { return new Point(x, h.X + 30); };
                    await roll(8); passAt = 0; DrawEdit(); Touch(one, 1, over(165)); await roll(30); Touch(one, 2, over(165)); await roll(26); await snap("t1-" + look); Touch(one, 1, over(165)); await roll(50);
                    for (int i = 0; i <= 12; i++) { finger = over(165 + i * 8); await roll(3); } Touch(one, 2, over(262)); await roll(26); Touch(one, 1, over(262)); await roll(46);
                    Touch(two, 1, over(308)); Touch(one, 0, over(308)); passAt = 1; DrawEdit(); await roll(14); for (int i = 0; i <= 14; i++) { finger = over(308 + i * 7); await roll(4); } await snap("t2-" + look); Touch(two, 2, over(406)); await roll(26); await snap("t3-" + look); Touch(two, 1, over(406)); await roll(54); Touch(two, 0, over(406)); await roll(34);
                    await snap("t-" + look); StopChat(false); Wake(); await Task.Delay(900); continue;
                }
                StartEdit("ciao marco, domani nn riesco", IntPtr.Zero, false); await roll(170); await snap("f1-" + look); passResult = "Ciao Marco, volevo dirti che domani non riesco a venire perché ho un impegno. Facciamo giovedì?"; RefreshAi(); Retarget(); await roll(190); await snap("f2-" + look); StopChat(false); await roll(70); Wake(); await Task.Delay(700);
                var had = service; service = null; StartChat(); await roll(150); await snap("f3-" + look); StopChat(false); await roll(50); service = had; Wake(); await Task.Delay(900);
            }
            bg.Close(); return;
        }
        foreach (var back in new[] { "a-sfondo", "b-bianco", "c-scuro" }) if (what_.Contains(back.Substring(0, 1)))
        {
            stage.Children.Clear(); stage.Children.Add(back[0] == 'a' ? (UIElement)new Image { Source = img, Stretch = Stretch.UniformToFill } : Page_(back[0] == 'c')); await Task.Delay(250);
            cursor = delegate { return new Point(360, 60); }; SelectPage("Music"); F<TextBlock>("Title").Text = "Aura Farming"; F<TextBlock>("Artist").Text = "Una canzone"; F<Border>("Art").Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill }; F<Luce>("Light").Show(img, true, false); SetOpen(true); await Task.Delay(900); await snap(back + "0-musica"); SelectPage("Controls"); await Task.Delay(500); await snap(back + "1-controlli"); SelectPage("Ai"); await Task.Delay(400); await snap(back + "2-ai"); SelectPage("Settings"); await Task.Delay(400); await snap(back + "3-impostazioni"); SelectPage("Timer"); await Task.Delay(400); await snap(back + "3b-timer"); SelectPage("Shelf"); await Task.Delay(400); await snap(back + "3c-ripiano"); cursor = delegate { return new Point(0, 470); }; SetOpen(false); await Task.Delay(600);
            StartSearch(); await Task.Delay(450); await snap(back + "4-cerca"); F<TextBox>("SearchBox").Text = "co"; await Task.Delay(800); await snap(back + "5-risultati"); StopSearch(false); await Task.Delay(800);
            talk.Clear(); F<StackPanel>("ChatLog").Children.Clear(); var t = new Turn { Question = "come faccio un backup del telefono?", Answer = "Ci sono **tre modi** semplici:\n\n- **Con il cavo**: collega il telefono, apri `Foto` e importa tutto.\n- **Con OneDrive**: si copia da solo quando sei in Wi-Fi.\n- **Su un disco**: trascina la cartella *DCIM* dove vuoi.\n\nSe lo fai ogni mese, scegli OneDrive: non ci devi più pensare.", From = "claude" }; talk.Add(t); AddTurn(t); RefreshAi();
            StartChat(); await Task.Delay(900); await snap(back + "6-chat"); Choose(true); await Task.Delay(500); await snap(back + "7-modelli"); Choose(false); await Task.Delay(300); StopChat(false); await Task.Delay(800);
            StartEdit("ciao marco, domani nn riesco", IntPtr.Zero, false); passResult = "Ciao Marco, volevo dirti che domani non riesco a venire perché ho un impegno. Facciamo giovedì?"; RefreshAi(); Retarget();
            if (back[0] == 'a') for (int i = 0; i < 9; i++) { await Task.Delay(45); await snap("z-goccia" + i); }
            await Task.Delay(900); await snap(back + "8-gocce"); Check("le gocce sono ferme e staccate", dripping != null && drip.X == 1 && !animating); StopChat(false); await Task.Delay(900); log.AppendLine("stato: alta " + h.X + "/" + h.Target + ", vetro " + glassOn + ", gocce " + (dripping != null) + ", si muove " + animating + ", finestra " + host.Height + ", mouse sopra " + hover + " " + F<Grid>("Notch").IsMouseOver); Check("poi tutto torna com'era", h.X == 30 && !glassOn && dripping == null && !animating && host.Height == 280);
        }
        if (lente != null) Check("la lente funziona", !lente.Failed);
        if (!what_.Contains("$")) { bg.Close(); return; }
        // Quanto costa
        if (stage.Children.Count == 0) { stage.Children.Add(Page_(false)); cursor = delegate { return new Point(360, 60); }; SetOpen(true); await Task.Delay(700); cursor = delegate { return new Point(0, 470); }; SetOpen(false); await Task.Delay(700); }
        var me = System.Diagnostics.Process.GetCurrentProcess(); Func<string, int, Task> cost = async delegate(string what, int ms) { me.Refresh(); var c0 = me.TotalProcessorTime; int r0 = lente.Reads, k0 = lente.Changes; double l0 = lente.Cost; var sw = System.Diagnostics.Stopwatch.StartNew(); await Task.Delay(ms); me.Refresh(); double s = sw.Elapsed.TotalSeconds; int n = lente.Reads - r0; log.AppendLine(what + ": processore " + ((me.TotalProcessorTime - c0).TotalMilliseconds / s / 10 / Environment.ProcessorCount).ToString("0.00") + "% del totale, letture/s " + (n / s).ToString("0") + ", cambi/s " + ((lente.Changes - k0) / s).ToString("0") + ", ms a lettura " + (n == 0 ? 0 : (lente.Cost - l0) / n).ToString("0.0") + ", memoria " + me.WorkingSet64 / 1048576 + " MB"); };
        Func<Turn> long_ = delegate { return new Turn { Question = "x", Answer = string.Join("\n\n", System.Linq.Enumerable.Repeat("Una riga di risposta abbastanza lunga da riempire la notch fino in fondo.", 9)) }; }; Action tall = delegate { talk.Clear(); F<StackPanel>("ChatLog").Children.Clear(); talk.Add(long_()); AddTurn(talk[0]); StartChat(); }; await cost("chiusa", 3000); tall(); await Task.Delay(1500); await cost("aperta, dietro tutto fermo", 3000);
        var strip = new Border { Width = 200, Background = new LinearGradientBrush(Colors.Orange, Colors.DeepPink, 30), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform() }; stage.Children.Add(strip); strip.RenderTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, 560, TimeSpan.FromSeconds(1.5)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        await Task.Delay(300); await cost("aperta, dietro si muove", 3000); await snap("y-movimento"); StopChat(false); await Task.Delay(900); await cost("chiusa, dietro si muove (e' lo sfondo di prova a costare)", 3000);
        foreach (bool withGlass in new[] { true, false })
        {
            glassBlocked = !withGlass; var gaps = new System.Collections.Generic.List<double>(); TimeSpan p = TimeSpan.Zero; EventHandler f = delegate(object s, EventArgs e) { var at = ((RenderingEventArgs)e).RenderingTime; if (at == p) return; if (p != TimeSpan.Zero) gaps.Add((at - p).TotalMilliseconds); p = at; };
            for (int i = 0; i < 4; i++) { p = TimeSpan.Zero; CompositionTarget.Rendering += f; tall(); await Task.Delay(500); CompositionTarget.Rendering -= f; StopChat(false); await Task.Delay(700); }
            gaps.Sort(); log.AppendLine((withGlass ? "con" : "senza") + " vetro: fotogrammi " + gaps.Count + ", mediana " + gaps[gaps.Count / 2].ToString("0.0") + " ms, 95% " + gaps[gaps.Count * 95 / 100].ToString("0.0") + ", peggiore " + gaps[gaps.Count - 1].ToString("0.0"));
        }
        bg.Close();
    }
}
