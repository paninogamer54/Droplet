// Prove automatiche della sezione Cattura (Droplet.exe --test <cartella> 5): non toccano le tue cartelle ne' gli appunti.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;

partial class NotchWindow
{
    static BitmapSource Sample(int w, int h)
    {
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x24, 0x38, 0x6B), Color.FromRgb(0xE0, 0x8A, 0x7A), 40), null, new Rect(0, 0, w, h));
            c.DrawRoundedRectangle(Brushes.White, null, new Rect(w * .08, h * .15, w * .5, h * .65), 10, 10);
            for (int i = 0; i < 5; i++) c.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x5B, 0x7F, 0xD6)), null, new Rect(w * (.12 + i * .09), h * (.7 - i * .07), w * .06, h * (.08 + i * .07)));
        }
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze();
        return r;
    }

    void FilmDrink()
    {
        var dir = Path_(testDir, "sorso"); Directory.CreateDirectory(dir);
        for (int i = 0; i < 60; i++)
        {
            foreach (var s in new[] { w, h, top, bottom }) s.Step(1 / 60.0, 330, 34);
            StepDrink(1 / 60.0); Apply(); host.UpdateLayout();
            var dv = new DrawingVisual();
            using (var x = dv.RenderOpen())
            {
                x.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x7F, 0xA8, 0xD8), Color.FromRgb(0xE8, 0xC4, 0xD0), 30), null, new Rect(0, 0, 960, 540));
                if (flight != null)
                {
                    flight.Stage.Measure(new Size(1920, 1080)); flight.Stage.Arrange(new Rect(0, 0, 1920, 1080)); flight.Stage.UpdateLayout();
                    x.DrawRectangle(new VisualBrush(flight.Stage) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(480, 0, 960, 540) }, null, new Rect(0, 0, 960, 540));
                }
                x.DrawRectangle(new VisualBrush(host) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 720, 280) }, null, new Rect(120, 0, 720, 280));
            }
            var rt = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32); rt.Render(dv);
            var enc = new JpegBitmapEncoder { QualityLevel = 88 }; enc.Frames.Add(BitmapFrame.Create(rt));
            using (var f = File.Create(Path_(dir, i.ToString("00") + ".jpg"))) enc.Save(f);
        }
    }
    static string Path_(string a, string b) { return System.IO.Path.Combine(a, b); }

    async Task TestCapture()
    {
        var far = new Point(0, 270); var on = new Point(360, 5);
        F<Border>("MiniImage").Background = new ImageBrush(Sample(384, 216));
        cursor = delegate { return on; }; SelectPage("Capture"); SetOpen(true);
        SetCaptureMode(2); await Task.Delay(800); Shot("m-cattura");
        SetCaptureMode(0); await Task.Delay(500); Shot("n-cattura-schermo");
        Check("a schermo intero la miniatura e' tutta illuminata", miniRegion.Rect.Width > MiniW - 4);
        Check("la sezione non allarga la notch", w.Target == OpenW && h.Target == OpenH);

        // Scelta dell'area con un trascinamento simulato
        var pick = new Picker(Sample(1920, 1080), 1);
        pick.Begin(new Point(300, 200)); pick.Drag(new Point(302, 201)); pick.Finish();
        Check("un clic senza trascinare non cattura", !pick.Result.IsCompleted);
        pick.Begin(new Point(900, 640)); pick.Drag(new Point(420, 300));
        pick.Stage.Measure(new Size(1920, 1080)); pick.Stage.Arrange(new Rect(0, 0, 1920, 1080)); pick.Stage.UpdateLayout();
        var pt = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); pt.Render(pick.Stage);
        var pe = new PngBitmapEncoder(); pe.Frames.Add(BitmapFrame.Create(pt)); Directory.CreateDirectory(Path_(testDir, "scelta"));
        using (var f = File.Create(Path_(testDir, "scelta\\area.png"))) pe.Save(f);
        pick.Finish();
        var got = await pick.Result;
        Check("l'area scelta e' quella trascinata, anche al contrario", got == new Int32Rect(420, 300, 480, 340));

        // Il sorso, fotogramma per fotogramma
        cursor = delegate { return far; }; SetOpen(false); await Task.Delay(700);
        var area = new Int32Rect(620, 170, 680, 330);
        Drink(Sample(680, 330), area); FilmDrink();
        Check("dopo il sorso la pancia rientra del tutto", belly.X == 0 && flight == null);
        await Task.Delay(700); Shot("o-check"); Check("miniatura e check visibili", F<Grid>("CCheck").Visibility == Visibility.Visible);
        await Task.Delay(1500); Check("il check se ne va da solo", F<Grid>("CCheck").Visibility == Visibility.Collapsed);
        files.Clear(); visiting.Clear(); RefreshShelf();

        // Foto vera dello schermo, salvata nella cartella delle prove
        await Shoot(0);
        Check("foto salvata e messa nel ripiano", files.Count == 1 && File.Exists(files[0]));
        using (var f = File.OpenRead(files[0])) { var b = BitmapFrame.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); Check("foto a grandezza reale", b.PixelWidth == Grab.Screen.Width && b.PixelHeight == Grab.Screen.Height); }
        File.Delete(files[0]); files.Clear(); visiting.Clear(); RefreshShelf();
        await Task.Delay(2600);

        // Video vero, con pausa
        prefs.Set("video.conto", true); StartTimer(TimeSpan.FromMinutes(9));
        var start = StartRecording(0); await Task.Delay(300);
        Check("conto alla rovescia nella notch", countdown > 0 && F<TextBlock>("CText").Text == countdown.ToString()); await start;
        await Task.Delay(1600); fullscreen = true; Retarget(); await Task.Delay(500);
        Check("il puntino resta anche a schermo intero", h.X == 30 && F<System.Windows.Shapes.Ellipse>("CRec").Visibility == Visibility.Visible); fullscreen = false;
        Check("il timer passa nella goccia", bubbles[0].Activity == "timer");
        for (int i = 0; i < 30 && (recorder == null || recorder.Elapsed.TotalSeconds < 1.6); i++) await Task.Delay(100); // la prima volta Windows puo' metterci un attimo a preparare il codificatore
        await Task.Delay(300);
        log.AppendLine("tempo: " + recorder.Elapsed.TotalSeconds.ToString("0.00") + " s, scritto " + F<TextBlock>("CText").Text + ", avviso " + ShotOn + ", volume " + HudOn);
        Check("il tempo scorre", recorder.Elapsed.TotalSeconds > 1.5 && F<TextBlock>("CText").Text != "0:00"); Shot("p-registra");
        micMuted = true; RefreshCompact(); await Task.Delay(200); Shot("q-registra-muto"); micMuted = false; RefreshCompact();
        cursor = delegate { return on; }; OpenHere(); await Task.Delay(700); Check("si apre su pausa e stop", page == "Capture"); Shot("r-registra-aperta");
        recorder.TogglePause(); RefreshRecording(); var t0 = recorder.Elapsed; await Task.Delay(600); Check("la pausa ferma il video", recorder.Elapsed == t0);
        recorder.TogglePause(); RefreshRecording(); cursor = delegate { return far; };
        var rec = recorder; StopRecording(); for (int i = 0; i < 60 && Recording; i++) await Task.Delay(50);
        Check("video chiuso senza errori", !Recording && rec.Error == null);
        log.AppendLine("video: " + rec.Frames + " fotogrammi in " + rec.Elapsed.TotalSeconds.ToString("0.0") + " s, errore: " + rec.Error);
        Check("video nel ripiano", files.Count == 1 && files[0].EndsWith(".mp4") && new FileInfo(files[0]).Length > 10000);
        StopTimer(); await Task.Delay(3000); files.Clear(); visiting.Clear(); RefreshShelf(); await Task.Delay(1500);
        Check("alla fine tutto fermo e notch di nuovo visibile alle catture", !animating && !hidden && !second.IsEnabled);
    }

    // Finestre vere sullo schermo, per meno di due secondi
    async Task TestWindows()
    {
        cursor = delegate { return new Point(0, 270); };
        int frames = 0; EventHandler count = delegate { frames++; };
        CompositionTarget.Rendering += count; var sw = System.Diagnostics.Stopwatch.StartNew();
        Drink(Sample(1920, 1080), Grab.Screen);
        while (flight != null && sw.ElapsedMilliseconds < 3000) await Task.Delay(5);
        log.AppendLine("sorso a tutto schermo: " + sw.ElapsedMilliseconds + " ms, " + frames + " fotogrammi"); CompositionTarget.Rendering -= count;
        Check("il sorso vero finisce in fretta", flight == null && sw.ElapsedMilliseconds < 700);
        await Task.Delay(300);
        var screen = Grab.Image(Grab.Screen); var pick = new Picker(screen, PxPerDip); var task = pick.Pick(); await Task.Delay(150);
        pick.Begin(new Point(400, 300)); pick.Drag(new Point(900, 700)); await Task.Delay(80); pick.Finish();
        Check("la scelta vera restituisce l'area", (await task) != null);
        recordArea = new Int32Rect(400, 300, 400, 300);
        var inside = new Int32Rect(396, 296, 408, 308); ShowFrame(); await Task.Delay(250); var after = Grab.Image(inside);
        Check("il bordo rosso non entra nelle catture", !HasCoral(after)); HideFrame();
        await Task.Delay(300);
    }
    static bool HasCoral(BitmapSource b)
    {
        var d = new byte[b.PixelWidth * b.PixelHeight * 4]; b.CopyPixels(d, b.PixelWidth * 4, 0); int n = 0;
        for (int i = 0; i < d.Length; i += 4) if (d[i + 2] == 0xFF && d[i + 1] == 0x6B && d[i] == 0x5E) n++;
        return n > 300;
    }

    async Task TestExtra()
    {
        var on = new Point(360, 5); var far = new Point(0, 270);
        // Testo dallo schermo, su una pagina disegnata qui
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.White, null, new Rect(0, 0, 520, 120));
            var ci = System.Globalization.CultureInfo.GetCultureInfo("it-IT"); var face = new Typeface("Segoe UI");
            c.DrawText(new FormattedText("Perché la città è già così bella?", ci, FlowDirection.LeftToRight, face, 14, Brushes.Black, 1.0), new Point(20, 20));
            c.DrawText(new FormattedText("Totale: 1.234,50 euro entro il 15 marzo", ci, FlowDirection.LeftToRight, face, 14, Brushes.DimGray, 1.0), new Point(20, 60));
        }
        var page_ = new RenderTargetBitmap(520, 120, 96, 96, PixelFormats.Pbgra32); page_.Render(v); page_.Freeze();
        var sw = System.Diagnostics.Stopwatch.StartNew(); var text = await ReadText(page_);
        log.AppendLine("letto in " + sw.ElapsedMilliseconds + " ms: " + text.Replace("\r\n", " / "));
        Check("testo letto con gli accenti e i numeri", text.Contains("Perché la città è già così bella") && text.Contains("1.234,50"));
        Check("immagine vuota: nessun testo", (await ReadText(Sample(300, 200))).Length == 0);
        int before = Directory.GetFiles(testDir, "*.png").Length;
        await CopyText(0); Check("il testo non salva immagini e non riempie il ripiano", files.Count == 0 && Directory.GetFiles(testDir, "*.png").Length == before && !string.IsNullOrEmpty(lastText)); lastText = null;
        Notice(null, "Testo copiato", "TextIcon"); await Task.Delay(700); Shot("s-testo-copiato"); await Task.Delay(2200);

        // Appunti, con contenuti finti: quelli veri non si toccano
        cursor = delegate { return on; }; SelectPage("Clip"); SetOpen(true);
        await Remember(new DataObject(DataFormats.UnicodeText, "Una cosa sola")); await Task.Delay(800); Shot("t1-uno");
        Check("un solo appunto: niente sfumatura e niente Svuota", F<ScrollViewer>("ClipScroll").OpacityMask == null && F<StackPanel>("Clips").Children.Count == 1);
        await Remember(new DataObject(DataFormats.UnicodeText, "La seconda")); await Task.Delay(300); Shot("t2-due");
        Check("due appunti: ci stanno, niente sfumatura", F<ScrollViewer>("ClipScroll").OpacityMask == null && F<StackPanel>("Clips").Children.Count == 3);
        clips.Clear();
        foreach (var s in new[] { "https://github.com/paninogamer54/Droplet", "Ci vediamo domani alle 18 davanti alla stazione, porto io i biglietti.", "IT60 X054 2811 1010 0000 0123 456" }) await Remember(new DataObject(DataFormats.UnicodeText, s));
        await Remember(new DataObject(DataFormats.Bitmap, Sample(800, 450)));
        await Remember(new DataObject(DataFormats.FileDrop, new[] { typeof(NotchWindow).Assembly.Location }));
        await Remember(new DataObject(DataFormats.UnicodeText, "Ci vediamo domani alle 18 davanti alla stazione, porto io i biglietti."));
        Check("cinque appunti, il doppione torna in cima", clips.Count == 5 && clips[0].Text != null && clips[0].Text.StartsWith("Ci vediamo"));
        var secret = new DataObject(DataFormats.UnicodeText, "password"); secret.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4])); await Remember(secret);
        var secret2 = new DataObject(DataFormats.UnicodeText, "password2"); secret2.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4])); await Remember(secret2);
        Check("le password dei gestori non vengono ricordate", clips.Count == 5);
        cursor = delegate { return on; }; SelectPage("Clip"); SetOpen(true); await Task.Delay(800); Shot("t3-tanti"); Check("tanti appunti: sfumatura", F<ScrollViewer>("ClipScroll").OpacityMask != null);
        F<ScrollViewer>("ClipScroll").ScrollToRightEnd(); await Task.Delay(300); Shot("t4-fondo"); Check("in fondo la sfumatura sparisce", F<ScrollViewer>("ClipScroll").OpacityMask == null);
        for (int i = 0; i < 30; i++) await Remember(new DataObject(DataFormats.UnicodeText, "riga " + i));
        Check("mai piu' di venti", clips.Count == MaxClips);
        SelectPage("Capture"); await Task.Delay(500); Shot("u-cattura-tre");
        SelectPage("Controls"); DrawControls(.62f, false, "Altoparlanti (Realtek(R) Audio)", true); second.Stop(); await Task.Delay(500); Shot("v-uscita");
        cursor = delegate { return far; }; SetOpen(false); await Task.Delay(700);

        // Uscita audio: si reimposta quella che c'e' gia', per non cambiare nulla
        var id = Audio.DefaultId(); Check("uscita audio impostabile", Audio.Outputs().Contains(id) && Audio.SetOutput(id) && Audio.DefaultId() == id);

        // Download simulati in cartelle di prova
        var dl = Directory.CreateDirectory(Path_(testDir, "scaricati")).FullName; var other = Directory.CreateDirectory(Path_(testDir, "altrove")).FullName; var got = new System.Collections.Generic.List<string>();
        using (new Downloads(dl, new[] { other }, delegate(string[] p) { lock (got) got.AddRange(p); }))
        {
            var part = Path_(dl, "film.mp4.crdownload");
            using (var f = File.Create(part)) { f.Write(new byte[5000], 0, 5000); f.Flush(); await Task.Delay(900); lock (got) Check("a meta' download non succede nulla", got.Count == 0); }
            File.Move(part, Path_(dl, "film.mp4"));                                   // Chrome, Edge
            File.Create(Path_(dl, "doc.pdf")).Dispose(); File.WriteAllText(Path_(dl, "doc.pdf.part"), "x"); await Task.Delay(900); // Firefox
            lock (got) Check("Firefox: il segnaposto vuoto non conta", !got.Exists(delegate(string s) { return s.EndsWith("doc.pdf"); }));
            File.Delete(Path_(dl, "doc.pdf")); File.Move(Path_(dl, "doc.pdf.part"), Path_(dl, "doc.pdf"));
            Directory.CreateDirectory(Path_(dl, "Telegram Desktop")); await Task.Delay(100); File.WriteAllText(Path_(dl, "Telegram Desktop\\foto.jpg"), "x");
            File.WriteAllText(Path_(other, "mio.txt"), "scritto da me"); File.WriteAllText(Path_(other, "allegato.txt"), "x"); Mark(Path_(other, "allegato.txt"));
            await Task.Delay(1700);
            lock (got)
            {
                got.Sort(); log.AppendLine("download visti: " + string.Join(", ", got.ConvertAll(System.IO.Path.GetFileName)));
                Check("visti Chrome, Firefox e Telegram", got.Contains(Path_(dl, "film.mp4")) && got.Contains(Path_(dl, "doc.pdf")) && got.Contains(Path_(dl, "Telegram Desktop\\foto.jpg")));
                Check("altrove conta solo cio' che arriva da internet", got.Contains(Path_(other, "allegato.txt")) && !got.Contains(Path_(other, "mio.txt")) && got.Count == 4);
                got.Clear();
            }
            Directory.CreateDirectory(Path_(dl, "archivio")); await Task.Delay(100); for (int i = 0; i < 12; i++) File.WriteAllText(Path_(dl, "archivio\\" + i + ".txt"), "x");
            await Task.Delay(1500); lock (got) Check("un archivio estratto non invade il ripiano", got.Count == 0);
        }
        var tune = Path_(testDir, "canzone.mp3"); File.WriteAllText(tune, "x");
        Downloaded(new[] { typeof(NotchWindow).Assembly.Location }); Check("un programma non entra nel ripiano", files.Count == 0 && flight == null && ShotOn && note == "Droplet.exe"); await Task.Delay(700); Shot("x-programma"); await Task.Delay(2300);
        Downloaded(new[] { tune });
        Check("il download entra nel ripiano come ospite", files.Count == 1 && Kept == 0); FilmDrink();
        await Task.Delay(500); Shot("w-download"); await Task.Delay(2600);
        Check("dopo l'avviso la notch torna piccola", w.X == 180 && !animating);
        visiting[files[0]] = DateTime.Now.AddMinutes(-61); ForgetVisitors(); Check("dopo un'ora se ne va dal ripiano, il file resta", files.Count == 0 && File.Exists(tune));
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, int access, int share, IntPtr s, int mode, int flags, IntPtr t);
    static void Mark(string p) { using (var h = CreateFile(p + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero)) using (var f = new FileStream(h, FileAccess.Write)) { var b = System.Text.Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"); f.Write(b, 0, b.Length); } }

    async Task TestFollow()
    {
        var far = new Point(0, 270);
        // Chi suona e' davanti?
        Check("Spotify davanti", InFront("Spotify.exe", "Spotify", null, null, "Brano") && InFront("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Spotify", null, null, "Brano"));
        Check("un'altra app davanti", !InFront("Spotify.exe", "chrome", null, "Brano - YouTube - Google Chrome", "Brano"));
        Check("scheda giusta del browser", InFront("Chrome", "chrome", null, "(3) Brano bello - YouTube - Google Chrome", "Brano bello"));
        Check("altra scheda del browser: la musica resta", !InFront("Chrome", "chrome", null, "Posta - Google Chrome", "Brano bello"));
        string pn, pid; Front.Describe(Native.GetForegroundWindow(), out pn, out pid); log.AppendLine("finestra davanti riconosciuta: " + (pn != null));

        // La sezione che si apre e' quella che si vede
        title = "Brano di esempio"; artist = "Artista"; cover = Sample(64, 64); playing = true; RefreshMusic(); SelectPage("Clip"); await Task.Delay(500);
        Check("con la musica si apre la musica, anche se prima eri negli appunti", PageHere(new Point(360, 5)) == "Music" && PageHere(new Point(250, 5)) == "Music");
        StartTimer(TimeSpan.FromMinutes(5)); Check("musica a sinistra, timer a destra", PageHere(new Point(260, 5)) == "Music" && PageHere(new Point(460, 5)) == "Timer");
        musicInFront = true; RefreshCompact(); Check("musica davanti: resta solo il timer", leftAct == "timer" && F<Border>("CArt").Visibility != Visibility.Visible);
        StopTimer(); await Task.Delay(700); Check("musica davanti e nient'altro: notch vuota", !HasActivity && w.X == 180 && PageHere(new Point(360, 5)) == null); Shot("y-vuota"); musicInFront = false;

        if (Environment.GetEnvironmentVariable("DROPLET_PROVA") == null) return; // il resto richiede un browser e un server di prova
        // Download vero da un server di prova, con un Chrome di prova (li avvia follow.js)
        var stop = DateTime.Now.AddSeconds(25); bool bar = false; double last = -1; bool grows = true; string seen = null, end = null; int n = 0;
        Totals.Roots = new[] { Environment.GetEnvironmentVariable("DROPLET_PROVA") + "\\prof" };
        playing = false; RefreshMusic();
        using (new Downloads(Environment.GetEnvironmentVariable("DROPLET_PROVA") + "\\scaricati", new string[0], delegate(string[] p) { Dispatcher.BeginInvoke(new Action(delegate { end = p[0]; Downloaded(p); })); }, delegate(Transfer[] t) { Dispatcher.BeginInvoke(new Action(delegate { ShowTransfers(t); })); }))
            while (DateTime.Now < stop && end == null)
            {
                await Task.Delay(100);
                if (transfers.Count == 0) continue;
                double p = TransferPart(); if (p >= 0) { bar = true; if (p < last) grows = false; last = p; seen = transfers[0].Name; }
                if (++n == 25) { log.AppendLine("a meta': " + transfers[0].Name + ", " + transfers[0].Detail() + ", " + transfers[0].Left()); Check("durante il download si apre il ripiano", PageHere(new Point(360, 5)) == "Shelf"); Shot("z1-barra"); playing = true; RefreshMusic(); await Task.Delay(400); Shot("z2-barra-musica"); StartTimer(TimeSpan.FromMinutes(5)); await Task.Delay(900); Shot("z3-tutti"); playing = false; RefreshMusic(); StopTimer(); cursor = delegate { return new Point(360, 5); }; SelectPage("Shelf"); SetOpen(true); await Task.Delay(700); Shot("z4-ripiano"); cursor = delegate { return far; }; SetOpen(false); }
            }
        Check("barra con la percentuale vera", bar && grows && last > .5); Check("nome finale del file", seen == "Gioco setup.exe");
        Check("a fine download solo l'avviso", end != null && files.Count == 0 && note == "Gioco setup.exe"); await Task.Delay(700); Shot("z5-finito");
        await Task.Delay(2500); Check("poi tutto torna fermo", transfers.Count == 0 && !HasActivity && !animating);
    }

    async Task TestSearch()
    {
        var far = new Point(0, 270); cursor = delegate { return far; };
        var root = Path_(testDir, "disco");
        foreach (var f in new[] { "Desktop\\Droplet\\Droplet.cs", "Desktop\\Droplet\\README.md", "Documenti\\Fatture 2025\\Fattura Rossi.pdf", "Documenti\\Fatture 2024\\Fattura Rossi.pdf", "Documenti\\Curriculum è pronto.docx", "Immagini\\Vacanze al mare.jpg", "Download\\setup-droplet.zip", "Progetto\\node_modules\\droplet\\index.js", "Musica\\Perché no.mp3", "Immagini\\droplet-icona.png", "Documenti\\Idee per Droplet.txt" })
        { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path_(root, f))); File.WriteAllText(Path_(root, f), "x"); }
        index.Roots = new[] { root }; index.Refresh(0); for (int i = 0; i < 100 && index.Building; i++) await Task.Delay(30);
        Func<string, System.Collections.Generic.List<Hit>> ask = delegate(string q) { return index.Search(q, 6, null); };
        Check("trova per nome", ask("vacanze")[0].Name == "Vacanze al mare.jpg");
        Check("il nome esatto viene prima", ask("droplet.cs")[0].Name == "Droplet.cs");
        Check("accenti e maiuscole non contano", ask("PERCHE")[0].Name == "Perché no.mp3" && ask("curriculum e pronto")[0].Name.StartsWith("Curriculum"));
        Check("parola nel nome e anno nella cartella", ask("fattura 2025").Count == 1 && ask("fattura 2025")[0].Path.Contains("Fatture 2025"));
        Check("trova anche con un errore di battitura", ask("curiculum").Count == 1 && ask("dropelt").Count > 0 && ask("vacamze").Count == 1);
        Check("le cartelle di servizio non sporcano", !ask("index.js").Exists(delegate(Hit x) { return x.Name == "index.js"; }));
        Check("il percorso e' giusto", File.Exists(ask("readme")[0].Path));

        StartSearch(); await Task.Delay(700); Shot("1-barra", 420); Check("si apre bassa, solo la barra", searching && h.X == BarH && w.X == OpenW);
        var box = F<TextBox>("SearchBox"); var seen = new System.Collections.Generic.List<int>();
        foreach (var c in "drop") { box.Text += c; await Task.Delay(90); seen.Add(hits.Count); }
        Check("i risultati arrivano a ogni lettera", seen.TrueForAll(delegate(int n) { return n > 0; }) && answered == "drop"); log.AppendLine("risultati per lettera: " + string.Join(", ", seen));
        await Task.Delay(700); Shot("2-risultati", 420); Check("la notch si allunga con i risultati", h.X == SearchHeight && h.X > 200);
        Choose_(chosen + 1); Check("con le frecce si cambia riga", chosen == 1); Choose_(99); Check("non si va oltre l'ultima", chosen == hits.Count - 1);
        string opened = null; launch = delegate(string f, string a) { opened = f + "|" + a; };
        box.Text = "zzzz"; await Task.Delay(600); Shot("3-niente", 420); Check("se non c'e' lo dice", hits.Count == 0 && F<TextBlock>("SearchNone").Visibility == Visibility.Visible);
        box.Text = "vacanze"; await Task.Delay(200); OpenHit(0, false); Check("Invio apre il file e chiude", opened != null && opened.StartsWith(Path_(root, "Immagini\\Vacanze al mare.jpg")) && !searching);
        await Task.Delay(900); Check("poi la notch torna com'era", !open && h.X == 30 && host.Height == 280 && !animating);
        StartSearch(); box.Text = "readme"; await Task.Delay(200); OpenHit(0, true); Check("Ctrl+Invio mostra la cartella", opened.StartsWith("explorer.exe|/select,"));
        await Task.Delay(600); cursor = delegate { return new Point(360, 5); }; SelectPage("Search"); SetOpen(true); await Task.Delay(700); Shot("4-sezione"); Check("le sezioni tornano normali", F<Grid>("Open").Visibility == Visibility.Visible && h.X == OpenH);
        cursor = delegate { return far; }; SetOpen(false); await Task.Delay(500);
    }
}
