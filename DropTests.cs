// Prove delle gocce (--test <cartella> 25): vere sullo schermo ma con un mouse finto. La 26 usa anche tastiera e finestre vere di un programmino (TestApp.ps1, da copiare nella cartella delle prove come app.ps1).
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;

partial class NotchWindow
{
    async Task TestDrops()
    {
        var what = Environment.GetEnvironmentVariable("DROPLET_GOCCE") ?? "abc"; var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); var wall = Environment.GetEnvironmentVariable("DROPLET_SFONDO");
        cursor = delegate { return new Point(0, 270); }; Left = 640 - HostW / 2; Top = 0; var mouse = new Point(640, 500); bool down = false; where = delegate { return mouse; }; pressed = delegate { return down; };
        if (fake != null) { Service.Get("claude").Url = fake + "/claude"; ai.SetKey("claude", "finta"); } service = Service.Get("claude"); model = "claude-opus-5-6"; RefreshAi();
        var tail = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = Brushes.White, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1.5), IsHitTestVisible = false };
        Window bg = null; if (part == "25")
        {
            var img = new BitmapImage(); img.BeginInit(); img.StreamSource = new MemoryStream(File.ReadAllBytes(wall)); img.EndInit(); var g0 = new Grid(); if (what.Contains("w")) g0.Children.Add(Page_(false)); else g0.Children.Add(new Image { Source = img, Stretch = Stretch.UniformToFill });
            g0.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(12), Width = 620, Height = 330, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(90, 60, 0, 0), Child = new TextBlock { Margin = new Thickness(30), FontSize = 17, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Black, Text = "Grazie per l'acquisto!\n\nCodice di attivazione\nRX77-41KQ-92LM-05TB\n\nciao marco domani nn riesco a venire, facciamo giovedi?" } });
            bg = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Left = 0, Top = 0, Width = 1280, Height = 720, Content = g0, Background = Brushes.Black }; bg.Show(); SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); SetWindowPos(new WindowInteropHelper(bg).Handle, hwnd, 0, 0, 0, 0, 0x13); await Task.Delay(300);
        }
        var full = new Int32Rect(0, 0, 1280, 720); Func<string, Task> snap = async delegate(string n) { var b = await Task.Run(delegate { Grab.DwmFlush(); return Grab.Image(full); }); await Task.Run(delegate { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path_(testDir, n + ".png"))) e.Save(f); }); };
        Func<Point, int, Task> go = async delegate(Point to, int ms) { var from = mouse; var sw = System.Diagnostics.Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { double t = sw.ElapsedMilliseconds / (double)ms; t = t * t * (3 - 2 * t); mouse = from + (to - from) * t; await Task.Delay(8); } mouse = to; };
        Func<Task> rest = async delegate { await Until(delegate { return !flowing; }, 4000); };
        try
        {
            if (what.Contains("a"))
            {
                var area = new Int32Rect(110, 120, 360, 120); var pic = Grab.Image(area); cursor = delegate { return new Point(mouse.X - Left, mouse.Y); }; mouse = new Point(300, 300); Drink(pic, area); Fresh(pic); await Until(delegate { return flight == null; }, 2000); await Task.Delay(500); await snap("a1-check"); Check("il ritaglio si puo' tirare", Tuggable);
                await go(new Point(650, 16), 300); hover = true; poll.Start(); await Task.Delay(2200); Check("sotto il mouse aspetta e non si apre", Tuggable && !open && belly.X > 5); await snap("a2-sporge");
                tugAt = mouse; tugging = true; down = true; mouse = new Point(650, 26); Tug(mouse); Check("tirato: e' una goccia", floating.Count == 1 && floating[0].Held && !ShotOn); var g = floating[0];
                var walk = go(new Point(900, 330), 520); for (int i = 0; i < 9; i++) { await Task.Delay(40); await snap("a3-" + i); } await walk; await Task.Delay(300); down = false; await rest(); await snap("a4-galla"); log.AppendLine("posto " + g.Body.X.X.ToString("0") + "," + g.Body.Y.X.ToString("0") + " misura " + g.Body.W.X * 2 + "x" + g.Body.H.X * 2);
                Check("resta dove l'hai lasciata, ferma", !g.Held && !flowing && Math.Abs(g.Body.Y.X - 330) < 40); Check("il mouse ce l'ha sotto", solid && g.Over); mouse = new Point(900, 560); await Task.Delay(120); Check("e accanto il foglio si lascia attraversare", !solid && !g.Over); mouse = new Point(900, 330); await Task.Delay(300); await snap("a5-crocetta");
                double was = g.Body.W.Target; for (int i = 0; i < 4; i++) { g.Body.Face.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = UIElement.MouseWheelEvent }); await Task.Delay(50); } await rest(); await snap("a6-grande"); Check("la rotellina la ingrandisce: " + was + " > " + g.Body.W.X, g.Body.W.X > was * 1.3);
                int f0 = flowed; var me = System.Diagnostics.Process.GetCurrentProcess(); me.Refresh(); var c0 = me.TotalProcessorTime; await Task.Delay(2500); me.Refresh(); Check("da ferma non ridisegna", flowed == f0); log.AppendLine("da ferma: processore " + ((me.TotalProcessorTime - c0).TotalMilliseconds / 2500 * 100 / Environment.ProcessorCount).ToString("0.00") + "%");
                var gaps = new List<double>(); TimeSpan p0 = TimeSpan.Zero; EventHandler tick = delegate(object s, EventArgs e) { var at = ((RenderingEventArgs)e).RenderingTime; if (at == p0) return; if (p0 != TimeSpan.Zero) gaps.Add((at - p0).TotalMilliseconds); p0 = at; }; CompositionTarget.Rendering += tick; down = true; g.Hold(mouse); me.Refresh(); c0 = me.TotalProcessorTime; var sw1 = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 3; i++) { await go(new Point(1000, 480), 350); await go(new Point(420, 400), 350); } me.Refresh(); CompositionTarget.Rendering -= tick; gaps.Sort();
                log.AppendLine("trascinata: fotogrammi mediana " + gaps[gaps.Count / 2].ToString("0.0") + " ms, 95% " + gaps[gaps.Count * 95 / 100].ToString("0.0") + ", peggiore " + gaps[gaps.Count - 1].ToString("0.0") + ", processore " + ((me.TotalProcessorTime - c0).TotalMilliseconds / sw1.ElapsedMilliseconds * 100 / Environment.ProcessorCount).ToString("0.0") + "%");
                await snap("a7-in-corsa"); await go(new Point(700, 420), 200); var up = go(new Point(660, 120), 110); await Task.Delay(95); down = false; await up; for (int i = 0; i < 6; i++) { await snap("a8-" + i); await Task.Delay(25); } await Until(delegate { return gocce.Count == 0; }, 2500); Check("lanciata in alto torna nella notch e sparisce", gocce.Count == 0 && floating.Count == 0 && stage.Visibility != Visibility.Visible); await Until(delegate { return !animating; }, 2000); Check("e la notch e' ferma", !animating && h.X == 30);
                for (int i = 0; i < 5; i++) { var q = Float(pic, new Point(640, 40)); down = true; mouse = new Point(200 + i * 200, 300 + i * 50); await Task.Delay(260); down = false; await Task.Delay(120); } await Task.Delay(1500); await snap("a9-tante"); Check("al massimo quattro: " + floating.Count, floating.Count == MaxFloating); foreach (var q in floating.ToArray()) q.Return(); await Until(delegate { return gocce.Count == 0; }, 3000); Check("tutte a casa", gocce.Count == 0);
                cursor = delegate { return new Point(0, 270); }; mouse = new Point(640, 500); await Task.Delay(900);
            }
            if (what.Contains("n"))
            {
                // Come succede davvero: con la goccia nascosta alle foto, e accanto il caso normale
                foreach (var hide in new[] { false, true, false, true }) foreach (var big in new[] { false, true }) { guiding = hide; var g = Born(delegate { }); g.Body.Size(big ? 400 : 200, big ? 120 : 42, 21); g.Body.Go(400, 300, 110, 16); HideFromCapture(); await Task.Delay(1100); log.AppendLine((hide ? "nascosta " : "normale  ") + (big ? "grande " : "piccola ") + stageAway + ": " + g.State()); g.Return(); await Until(delegate { return gocce.Count == 0; }, 2500); } guiding = false; HideFromCapture();
                bothLenses = true; for (int r = 0; r < 3; r++)
                {
                    StartEdit("ciao marco domani nn riesco", IntPtr.Zero, false); await Task.Delay(900); log.AppendLine("notch con vetro: " + glassOn + " " + glassReady + " " + glassIn); StopChat(false); var two = new List<Goccia>(); for (int i = 0; i < 3; i++) { var g = Born(delegate { }); g.Body.Size(200, 60, 21); g.Body.Go(300 + i * 260, 300, 110, 16); two.Add(g); } await Task.Delay(1100);
                    foreach (var g in two) { log.AppendLine("  con la notch: " + g.State()); g.Return(); } if (r == 0) await snap("n-insieme"); await Until(delegate { return gocce.Count == 0; }, 2500); await Task.Delay(500);
                }
                bothLenses = false;
            }
            if (what.Contains("h"))
            {
                foreach (var q in new[] { "dove clicco per tracciare un pacco?", "mostrami come si prenota", "puoi farmi vedere dove sta il carrello", "non trovo il pulsante per uscire", "come faccio a pagare su questo sito?", "guidami: voglio fare lo spid" }) Check("parte subito: " + q, Guides.IsMatch(q));
                foreach (var q in new[] { "fammi vedere le foto di agosto", "mostrami il meteo", "dove si trova Parigi?", "come stai?", "trova la bolletta" }) Check("non parte: " + q, !Guides.IsMatch(q));
                foreach (var q in new[] { "mostramelo", "ok mostramelo tu", "fammelo vedere", "no dai, fammi vedere", "dove?" }) Check("vale per la domanda di prima: " + q, ShowIt.IsMatch(q)); Check("ma non: fammi vedere le foto", !ShowIt.IsMatch("fammi vedere le foto"));
                foreach (var q in new[] { "come cambio la lingua?", "come si fa una ricarica?", "dove trovo le ricevute?", "mi dici come prenoto un appuntamento?" }) Check("e' un come si fa: " + q, AskHow(q)); foreach (var q in new[] { "come sposto le foto dal telefono?", "come stai?", "quanto costa un Rolex?" }) Check("non lo e': " + q, !AskHow(q));
                searchedFrom = new WindowInteropHelper(bg).Handle; bool ok_ = true; guideEye = delegate { return Grab.Image(full); }; guideThings = delegate { return Task.FromResult(ok_ ? new List<Cosa> { new Cosa { Id = "e1", Kind = "pulsante", Name = "Impostazioni", Box = new Rect(800, 300, 120, 36) } } : new List<Cosa>()); };
                StartChat(); await Task.Delay(400); AskAi("come cambio la lingua?"); await Until(delegate { return ringWindow != null; }, 9000); Check("dice di farlo a mano: la guida parte da sola", ringWindow != null && tour_ != null && !chatting && !unread); if (tour_ != null) log.AppendLine("   vetro della guida: " + tour_.Drop.State()); await snap("h-guida"); StopGuide(); await Until(delegate { return gocce.Count == 0 && asking == null; }, 3000); await Task.Delay(300); Check("e la chat non lascia risposte in sospeso", !unread && talk.Count == 0);
                ok_ = false; StartChat(); await Task.Delay(400); AskAi("come cambio la lingua?"); await Until(delegate { return unread; }, 9000); Check("se da li' non ci arriva, la risposta scritta ti aspetta", unread && talk.Count == 1 && talk[0].Answer.Contains("a mano") && tour_ == null); ok_ = true;
                StartChat(); await Task.Delay(500); AskAi("ok mostramelo"); await Task.Delay(300); Check("mostramelo riprende la domanda: " + (tour_ == null ? "" : tour_.Ask), tour_ != null && tour_.Ask == "come cambio la lingua?"); StopGuide(); await Until(delegate { return gocce.Count == 0; }, 3000);
                talk.Clear(); unread = false; StartChat(); await Task.Delay(400); AskAi("come funziona un motore a scoppio?"); await Until(delegate { return asking == null; }, 9000); await Task.Delay(300); Check("una spiegazione normale resta in chat", chatting && talk.Count == 1 && tour_ == null); StopChat(false); await Task.Delay(600); guideEye = null; guideThings = null; searchedFrom = IntPtr.Zero;
            }
            if (what.Contains("v"))
            {
                // Com'e' il vetro su sfondi diversi
                int n = 0; double k = PxPerDip; part_ = true;
                foreach (var r in new[] { new Rect(820, 150, 110, 36), new Rect(760, 400, 110, 36), new Rect(880, 560, 110, 36), new Rect(400, 250, 110, 36), new Rect(600, 480, 110, 36) })
                {
                    var at = new Rect(r.X * k, r.Y * k, r.Width * k, r.Height * k); guideEye = delegate { return Grab.Image(Grab.Screen); }; guideThings = delegate { return Task.FromResult(new List<Cosa> { new Cosa { Id = "e1", Kind = "pulsante", Name = "Impostazioni", Box = at } }); };
                    StartGuide("prova", hwnd); await Until(delegate { return ringWindow != null; }, 6000); await rest(); await Task.Delay(300); await snap("v" + n++); StopGuide(); await Until(delegate { return gocce.Count == 0; }, 3000);
                }
                part_ = false; guideEye = null; guideThings = null;
            }
            if (what.Contains("b"))
            {
                foreach (var spot in new[] { new Rect(120, 366, 430, 26), new Rect(700, 640, 300, 24) })
                {
                    bool low = spot.Y > 400; var t = low ? "b2-" : "b1-"; double k = PxPerDip; passSpot = new Rect(spot.X * k, spot.Y * k, spot.Width * k, spot.Height * k); if (low) passSpot = new Rect(spot.X * k, (Floor_() - 90) * k, spot.Width * k, spot.Height * k);
                    StartEdit("ciao marco domani nn riesco a venire, facciamo giovedi?", IntPtr.Zero, false); await Task.Delay(600); await snap(t + "0"); passAt = 0; RunEdit(Jobs[0]); Check("la notch si chiude e scende la goccia", !chatting && beside != null && gocce.Count == 1); var a = beside;
                    for (int i = 0; i < 6; i++) { await Task.Delay(60); await snap(t + "1" + i); } await Until(delegate { return a.Result != null; }, 4000); for (int i = 0; i < 9; i++) { await snap(t + "2" + i); await Task.Delay(30); } await rest(); await snap(t + "3-fine"); var g = a.Drop;
                    log.AppendLine("corpo " + g.Body.X.X + "," + g.Body.Y.X + " " + a.W + "x" + a.H + " sotto " + a.Below); double y0 = g.Body.Y.X - g.Body.H.X, y1 = g.Left.Y.X + g.Left.H.X, sy = passSpot.Y / k; Check("non copre il testo: " + y0 + "-" + y1, a.Below ? y0 >= sy + spot.Height : y1 <= sy); Check("risultato e due pulsanti larghi uguali", a.Text.Text.StartsWith("Ciao Marco") && g.Left.On && g.Right.On && g.Left.W.X == g.Right.W.X);
                    if (!low) { a.Box.Text = "più formale"; await Task.Delay(80); await snap(t + "4-scrivo"); BesideKey(a, Key.Enter, false); await Task.Delay(500); await snap(t + "5-ripensa"); Check("mentre ripensa il testo resta", a.Running != null && a.Text.Text.StartsWith("Ciao")); await Until(delegate { return a.Running == null; }, 4000); await Task.Delay(700); await snap(t + "6-formale"); Check("si puo' cambiare ancora", a.Text.Text.StartsWith("Gentile")); mouse = new Point(g.Left.X.X, g.Left.Y.X); await Task.Delay(80); }
                    if (low) BesideKey(a, Key.Escape, false); else UseBeside(false); for (int i = 0; i < 5; i++) { await Task.Delay(40); await snap(t + "7" + i); } await Until(delegate { return gocce.Count == 0; }, 3000); Check(low ? "Esc la manda via" : "sostituito e via", gocce.Count == 0 && beside == null && (low || note == "Sostituito")); await Task.Delay(2600);
                }
            }
            if (what.Contains("m"))
            {
                // Il bagliore sul testo, in una finestra vera di Edge con un profilo suo e una mail finta
                bool film = what.Contains("x"); var fl = Path_(testDir, "gira.txt"); var edge = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe", "--app=\"file:///" + Path_(testDir, what.Contains("n") ? "scura.html" : "mail.html").Replace('\\', '/') + "\" --user-data-dir=\"" + Path_(testDir, "edge") + "\" --window-position=0,0 --window-size=1280,720 --no-first-run --no-default-browser-check --disable-sync --disable-features=msEdgeSidebarV2") { UseShellExecute = false });
                IntPtr win = IntPtr.Zero; await Until(delegate { win = FindWindowT(null, "Posta di prova"); return win != IntPtr.Zero; }, 12000); await Task.Delay(2600); SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13);
                try
                {
                    SetWindowPos(win, IntPtr.Zero, 0, 0, 1280, 720, 0x14); await Front_(win); await Task.Delay(500); if (win == IntPtr.Zero || Native.GetForegroundWindow() != win) { Check("la finestra di prova e' davanti: altrimenti ci si ferma", false); return; }
                    mouse = new Point(1100, 640); if (film) { File.WriteAllText(fl, "x"); await Task.Delay(1300); }
                    for (int turn = 0; turn < 2; turn++)
                    {
                        if (Native.GetForegroundWindow() != win) { Check("la finestra e' ancora davanti", false); return; }
                        if (turn == 1) { Press(0x41); await Task.Delay(700); }
                        EditKeyPressed(); await Until(delegate { return chatting; }, 4000); await Until(delegate { return !passSpot.IsEmpty; }, 2500); if (!film) { log.AppendLine("selezione " + passSpot + " righe " + Occhi.Lines.Count + " " + Occhi.Error); Check("giro " + turn + ": trovate le righe", passage != null && Occhi.Lines.Count >= 2); } else await Task.Delay(700);
                        if (!chatting) { Check("letto il testo", false); return; }
                        if (turn == 0) RunEdit(Jobs[0]); else Translate("Inglese"); var a = beside; var g = glowing; if (!film) { Check("   la luce parte", g != null); for (int i = 0; i < 6; i++) { await Task.Delay(i < 3 ? 110 : 260); await snap("m" + turn + "a" + i); } }
                        await Until(delegate { return a.Result != null; }, 6000); if (!film) { for (int i = 0; i < 5; i++) { await Task.Delay(50); await snap("m" + turn + "b" + i); } } await Task.Delay(film ? 1900 : 1300); if (!film) { await snap("m" + turn + "c"); Check("   scritta bianca alla fine", a.Text.Foreground == Brushes.White); Check("   aspetta con una luce fioca e ferma", glowing == g && g.Now == TextGlow.Phase.Wait && g.Seen); log.AppendLine("pagina di un colore: " + g.Plain); log.AppendLine("un passo: " + (g.Cost / Math.Max(1, g.Frames)).ToString("0.00") + " ms su " + g.Frames); }
                        UseBeside(false); if (!film) for (int i = 0; i < 24; i++) { await Task.Delay(20); await snap("m" + turn + "d" + i.ToString("00")); } await Until(delegate { return glowing == null; }, 5000); if (!film) { await snap("m" + turn + "e"); Check("   testo nuovo trovato: righe " + landed + " [" + passSteps + "] " + Occhi.Error, landed >= 2); Check("   poi la luce se ne va", glowing == null); } await Task.Delay(film ? 1700 : 1500);
                    }
                    if (film) { File.Delete(fl); await Task.Delay(500); } else { await Until(delegate { return gocce.Count == 0; }, 2000); Check("resta tutto pulito", stage.Visibility != Visibility.Visible && !flowing); }
                }
                finally { if (win != IntPtr.Zero) PostMessageT(win, 0x10, IntPtr.Zero, IntPtr.Zero); File.Delete(fl); }
                return;
            }
            if (what.Contains("g") || what.Contains("f") || what.Contains("t"))
            {
                // Un programma vero, in un altro processo
                foreach (var n in new[] { "pronta", "chiudi", "apri", "leggi", "testo", "scelto" }) File.Delete(Path_(testDir, n + ".txt")); var app = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -STA -ExecutionPolicy Bypass -File \"" + Path_(testDir, "app.ps1") + "\" \"" + testDir + "\"") { UseShellExecute = false, CreateNoWindow = true });
                await Until(delegate { return File.Exists(Path_(testDir, "pronta.txt")); }, 12000); await Task.Delay(900); var win = new IntPtr(long.Parse(File.ReadAllText(Path_(testDir, "pronta.txt")))); SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); await Front_(win); if (Native.GetForegroundWindow() != win) { Check("il programma e' davanti: altrimenti ci si ferma, non si tocca niente d'altro", false); File.WriteAllText(Path_(testDir, "chiudi.txt"), ""); return; }
                try
                {
                    if (what.Contains("t"))
                    {
                        Check("il programma e' davanti", Native.GetForegroundWindow() == win); mouse = new Point(900, 600); EditKeyPressed(); await Until(delegate { return chatting; }, 4000); await Until(delegate { return !passSpot.IsEmpty; }, 2000); log.AppendLine("selezione: " + passSpot); Check("letto il testo e dove sta", passage != null && passage.StartsWith("ciao marco") && passSpot.Width > 200 && passSpot.Y > 150);
                        await Task.Delay(300); RunEdit(Jobs[0]); var a = beside; await Until(delegate { return a.Result != null; }, 5000); await Task.Delay(1000); await snap("t1"); Check("la goccia ha la tastiera", Native.GetForegroundWindow() == stageHwnd && Keyboard.FocusedElement == a.Box); BesideKey(a, Key.Enter, false); await Task.Delay(1800); File.WriteAllText(Path_(testDir, "leggi.txt"), ""); await Until(delegate { return File.Exists(Path_(testDir, "testo.txt")); }, 2000); await Task.Delay(150); await snap("t2"); var got = File.ReadAllText(Path_(testDir, "testo.txt")); Check("sostituito davvero nell'altro programma: " + got + " [" + passSteps + "]", got == "Ciao Marco, domani non riesco a venire. Facciamo giovedì?");
                        await Task.Delay(1200); File.Delete(Path_(testDir, "testo.txt"));
                    }
                    if (what.Contains("f"))
                    {
                        var dir = Path_(testDir, "file"); Directory.CreateDirectory(dir); readyFrom = new[] { dir }; var names = new[] { "Screenshot 11.42.png", "IMG_2071.jpg", "tramonto.png", "Preventivo.pdf" }; for (int i = 0; i < 4; i++) { var f = Path_(dir, names[i]); if (i == 3) File.WriteAllText(f, "x"); else { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(Sample(400 - i * 60, 260 + i * 30))); using (var o = File.Create(f)) e.Save(o); } File.SetCreationTime(f, DateTime.Now.AddHours(-i * 20)); File.SetLastWriteTime(f, DateTime.Now.AddHours(-i * 20)); }
                        WatchDialogs(); File.WriteAllText(Path_(testDir, "apri.txt"), ""); await Until(delegate { return ready_ != null; }, 7000); Check("si accorge della finestra Apri", ready_ != null); if (ready_ != null) { for (int i = 0; i < 6; i++) { await Task.Delay(50); await snap("f1-" + i); } await rest(); await Task.Delay(300); await snap("f2"); var g = ready_; Check("tre file, niente PDF se vuole immagini", g.Body.H.X * 2 == 42 + 3 * 58); log.AppendLine("finestra " + Grab.Window(dialog) + " goccia " + g.Body.X.X + "," + g.Body.Y.X);
                            GiveFile(dialog, Path_(dir, names[0])); await Until(delegate { return File.Exists(Path_(testDir, "scelto.txt")); }, 4000); await Task.Delay(200); Check("un clic e il programma ha il file", File.Exists(Path_(testDir, "scelto.txt")) && File.ReadAllText(Path_(testDir, "scelto.txt")) == Path_(dir, names[0])); await Until(delegate { return gocce.Count == 0; }, 3000); Check("e la goccia e' tornata a casa", gocce.Count == 0 && dialog == IntPtr.Zero); } await Task.Delay(500);
                    }
                    if (what.Contains("g"))
                    {
                        mouse = new Point(900, 680); await Front_(win); await Task.Delay(300); StartGuide("come metto il tema scuro?", win); await Task.Delay(350); await snap("g0"); var t = tour_; Func<string, Task> press = delegate(string n) { return Task.Factory.StartNew(delegate { var e = AutomationElement.FromHandle(win).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, n), new PropertyCondition(AutomationElement.IsControlElementProperty, true))); object o; if (e.TryGetCurrentPattern(TogglePattern.Pattern, out o)) ((TogglePattern)o).Toggle(); else if (e.TryGetCurrentPattern(InvokePattern.Pattern, out o)) ((InvokePattern)o).Invoke(); }, TaskCreationOptions.LongRunning); };
                        for (int i = 0; i < 2; i++)
                        {
                            await Until(delegate { return ringWindow != null || tour_ == null; }, 15000); await rest(); await Task.Delay(400); await snap("g" + (i + 1)); Check("passo " + (i + 1) + ": " + t.Words.Text, ringWindow != null && t.Words.Text.Contains(i == 0 ? "Impostazioni" : "Tema scuro")); if (ringWindow == null) break;
                            var c = new Point(ringWindow.Left + ringWindow.Width / 2, ringWindow.Top + ringWindow.Height / 2); var d_ = new Rect(t.Drop.Body.X.X - t.Drop.Body.W.X, t.Drop.Body.Y.X - t.Drop.Body.H.X, t.Drop.Body.W.X * 2, t.Drop.Body.H.X * 2); Check("non copre il pulsante", !d_.Contains(c)); Check("il pulsante resta cliccabile", !solid); Trace_("clicco"); await go(c, 350); down = true; await Task.Delay(60); await press(i == 0 ? "Impostazioni" : "Tema scuro"); down = false; await Task.Delay(150); mouse = new Point(900, 680);
                        }
                        await Until(delegate { return t.Words.Text == "Fatto"; }, 12000); await Task.Delay(700); await snap("g3"); Check("si accorge che e' fatto", t.Words.Text == "Fatto"); await Until(delegate { return gocce.Count == 0; }, 5000); Check("e torna a casa", gocce.Count == 0 && !guiding && tour_ == null);
                    }
                }
                finally { File.WriteAllText(Path_(testDir, "chiudi.txt"), ""); }
            }
        }
        finally { if (bg != null) bg.Close(); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AttachThreadInput(int a, int b, bool on);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, IntPtr p);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "ShowWindow")] static extern bool ShowWindow_(IntPtr h, int how);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "FindWindowW")] static extern IntPtr FindWindowT(string c, string n);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessageT(IntPtr h, int m, IntPtr w, IntPtr l);
    async Task Front_(IntPtr win)
    {
        for (int i = 0; i < 6 && Native.GetForegroundWindow() != win; i++) { int a = GetWindowThreadProcessId(Native.GetForegroundWindow(), IntPtr.Zero), me = GetCurrentThreadId(); AttachThreadInput(me, a, true); SetForegroundWindow(win); AttachThreadInput(me, a, false); await Task.Delay(200); if (Native.GetForegroundWindow() != win) { ShowWindow_(win, 6); await Task.Delay(150); ShowWindow_(win, 9); await Task.Delay(300); } }
        string app, id; Front.Describe(Native.GetForegroundWindow(), out app, out id); log.AppendLine("davanti c'e': " + app);
    }
    double Floor_() { BuildStage(); return Floor.Height; }
}
