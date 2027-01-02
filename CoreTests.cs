// Prove automatiche della sezione Cattura (Droplet.exe --test <cartella> 5): non toccano le tue cartelle ne' gli appunti.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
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
        await Task.Delay(500); Shot("w-download"); await Task.Delay(5000);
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

        Check("dalla ricerca si va alle sezioni", OwnHits("timer")[0].Path == "droplet:Timer" && OwnHits("screenshot")[0].Path == "droplet:Capture");
        Check("e alle impostazioni", OwnHits("voce")[0].Name == "Voce nei video" && OwnHits("zzz").Count == 0 && OwnHits("a").Count == 0);
        StartSearch(); F<TextBox>("SearchBox").Text = "voce"; await Task.Delay(700); Shot("0-impostazione", 420); OpenHit(0, false); await Task.Delay(700); Shot("0b-arrivo"); Check("si apre il gruppo giusto", !open && !searching && SettingsOpen && settingsGroup == 2); CloseSettings(); await Task.Delay(900); holdUntil = DateTime.MinValue; SetOpen(false); await Task.Delay(900);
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

    async Task Until(Func<bool> done, int ms) { for (int i = 0; i < ms / 50 && !done(); i++) await Task.Delay(50); }

    async Task TestAi()
    {
        var far = new Point(0, 270); cursor = delegate { return far; };
        Check("le chiavi si riconoscono", Service.OfKey("sk-ant-api03-x").Id == "claude" && Service.OfKey("AIzaSyX").Id == "gemini" && Service.OfKey("sk-proj-abc").Id == "openai" && Service.OfKey("sk-or-v1-x").Id == "openrouter" && Service.OfKey("sk-0123456789abcdef0123456789abcdef").Id == "deepseek" && Service.OfKey("chissa") == null);
        var data = new DataObject(DataFormats.UnicodeText, "sk-ant-api03-ABCDEFGHIJKLMNOPQRSTUVWX"); int had = clips.Count; await Remember(data); Check("una chiave copiata non finisce negli appunti", clips.Count == had);
        var safe = Path_(testDir, "ai.dat"); var one = new Ai(safe); one.SetKey("claude", "sk-ant-segreta"); var raw = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(safe));
        Check("la chiave sul disco e' cifrata e si rilegge", !raw.Contains("segreta") && new Ai(safe).HasKey("claude")); one.SetKey("claude", null); Check("togliendola il file sparisce", !File.Exists(safe));
        var gm = new System.Collections.Generic.List<string> { "gemini-helium", "gemini-3.5-flash", "gemini-3.8-flash", "gemini-3.8-flash-lite" }; Check("per Gemini sceglie il Flash piu' recente", Ai.Default(Service.Get("gemini"), gm) == "gemini-3.8-flash" && Ai.Default(Service.Get("openai"), new System.Collections.Generic.List<string> { "gpt-5.2-codex", "gpt-5.2", "gpt-4.1" }) == "gpt-5.2");
        Check("il ragionamento dei modelli locali si toglie", Ai.Clean("<think>boh</think>\n\nCiao") == "Ciao" && Ai.Clean("pensa pensa</think>Ciao") == "Ciao");

        StartChat(); await Task.Delay(700); Shot("1-scelta", 420); EnterKey(true); F<PasswordBox>("KeyBox").Password = "sk-boh-1234567890abcdef"; await Task.Delay(500); Shot("2-chiave", 420);
        Check("chiave ambigua: chiede di chi e'", keyOwner == null && F<StackPanel>("KeyOwners").Visibility == Visibility.Visible);

        // Finti servizi che controllano la richiesta come quelli veri (falsi.js)
        var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI");
        if (fake != null)
        {
            Service.Get("claude").Url = fake + "/claude/v1"; Service.Get("openai").Url = fake + "/openai/v1"; Service.Get("lmstudio").Url = fake + "/lm/v1";
            F<PasswordBox>("KeyBox").Password = "sk-ant-sbagliata"; SaveKey(); await Until(delegate { return F<TextBlock>("KeyText").Text.Contains("non valida"); }, 4000); await Task.Delay(150); Shot("k1-croce-a-meta", 420); await Task.Delay(500); Shot("k2-croce", 420); Check("chiave sbagliata: X rossa, lo dice e non la salva", F<TextBlock>("KeyText").Text == "Chiave di Claude non valida" && !ai.HasKey("claude") && F<Grid>("KeyVerdict").IsVisible && F<Grid>("KeyVerdict").Children.Count == 3); Check("la chiave sta nella barra, senza strisce sotto", h.X == BarH);
            F<PasswordBox>("KeyBox").Password = "sk-ant-buona"; Check("scrivendo la X se ne va", !F<Grid>("KeyVerdict").IsVisible); Shot("k3-riconosciuta", 420); SaveKey(); await Until(delegate { return ai.HasKey("claude"); }, 4000); await Task.Delay(600); Shot("k4-spunta", 420); Check("chiave buona: spunta", enteringKey && F<Grid>("KeyVerdict").IsVisible && F<Grid>("KeyVerdict").Children.Count == 2); await Until(delegate { return service != null; }, 4000);
            Check("chiave buona: Claude e' pronto", service.Id == "claude" && model == "claude-opus-5-6" && !enteringKey);
            await Task.Delay(500); Check("chat vuota: solo la barra", h.X == BarH); Shot("3-vuota", 420);
            AskAi("Perché il cielo è blu?"); await Task.Delay(600); Shot("4-attesa", 420); double during = h.X; Check("mentre risponde non si allunga", asking != null && during == BarH);
            await Until(delegate { return asking == null; }, 6000); await Task.Delay(700); Shot("5-risposta", 420); Check("a risposta completa si allunga", talk.Count == 1 && !talk[0].Failed && h.X == ChatHeight && h.X > BarH + 60); log.AppendLine("altezza: " + h.X.ToString("0"));
            AskAi("lunga"); double keep = h.X; await Task.Delay(500); Check("alla seconda domanda resta com'e'", h.X == keep); await Until(delegate { return asking == null; }, 6000); await Task.Delay(700); Shot("6-lunga", 420);
            Check("il server ha accettato la conversazione intatta", talk.Count == 2 && !talk[1].Failed); if (talk[1].Failed) log.AppendLine(talk[1].Answer); Check("non cresce oltre il limite", h.X <= BarH + ChatMax + 16);
            AskAi("credito"); await Until(delegate { return asking == null; }, 5000); await Task.Delay(500); Check("credito finito: lo dice chiaro", talk[2].Failed && talk[2].Answer == "Credito di Claude finito"); Shot("7-errore", 420);
            Choose(true); await Task.Delay(700); Shot("p1-scelta", 420); Check("il selettore sta dentro la barra", choosing && h.X == BarH + PickH && picks.Count == 3 && picks[pickAt] == "claude-opus-5-6");
            F<TextBox>("ChatBox").Text = "son"; await Task.Delay(300); Shot("p2-filtro", 420); Check("scrivendo si filtra", picks.Count == 1 && picks[0] == "claude-sonnet-5-6");
            F<TextBox>("ChatBox").Text = ""; Look(Service.Get("lmstudio")); await Until(delegate { return picks.Count > 0; }, 4000); await Task.Delay(300); Shot("p3-locale", 420); Check("si passa ai modelli sul PC", picks.Count == 1 && picks[0] == "gemma-finta");
            Choose(false); Check("chiudendo il selettore niente pancia vuota: sfuma", F<Grid>("Brains").IsVisible && F<ScrollViewer>("ChatScroll").IsVisible); await Task.Delay(500); Check("poi non resta nulla sotto", !F<Grid>("Brains").IsVisible); Choose(true); Look(Service.Get("lmstudio")); await Task.Delay(400);
            Take("gemma-finta"); await Until(delegate { return !animating; }, 1500); await Task.Delay(60); log.AppendLine("altezza dopo la scelta: " + h.X + " / " + ChatHeight + " " + choosing + " " + service.Id); Check("scelto, si torna alla conversazione", !choosing && service.Id == "lmstudio" && F<ScrollViewer>("ChatScroll").Visibility == Visibility.Visible && h.X == ChatHeight);
             AskAi("ciao"); await Until(delegate { return asking == null; }, 6000); Check("si cambia modello a meta' conversazione", talk[3].Answer == "Ciao dal PC"); if (talk[3].Failed) log.AppendLine(talk[3].Answer);
            AskAi("lenta"); await Task.Delay(300); StopAsking(); await Until(delegate { return asking == null; }, 2000); Check("Esc ferma e ridà la domanda", asking == null && talk.Count == 4 && F<TextBox>("ChatBox").Text == "lenta");
            F<TextBox>("ChatBox").Text = ""; AskAi("lenta"); await Task.Delay(200); StopChat(true); await Task.Delay(900); Shot("8-sotto"); Check("chiusa, si vede che sta rispondendo", leftAct == "ai" && F<TextBlock>("CText").Text == "Sta rispondendo");
            await Until(delegate { return asking == null; }, 6000); await Task.Delay(500); Shot("9-pronta"); Check("e poi che la risposta e' pronta", unread && F<TextBlock>("CText").Text == "Risposta pronta" && PageHere(new Point(360, 5)) == "Ai");
            StartChat(); Check("aprendola non e' piu' da leggere", !unread); await Task.Delay(700); NewTalk(); await Task.Delay(60); Check("svuotando, il testo sfuma con la pillola", F<ScrollViewer>("ChatScroll").IsVisible && h.X > BarH + 20); await Task.Delay(500); Check("nuova conversazione: torna solo la barra", talk.Count == 0 && h.Target == BarH);
        }
        StopChat(true); await Task.Delay(900); Check("chiusa la chat la notch torna com'era", !open && host.Height == 280 && h.X == 30);

    }

    bool Only(string name) { return Array.TrueForAll(new[] { "ChatSetup", "ChatScroll", "Brains" }, delegate(string n) { return F<FrameworkElement>(n).IsVisible == (n == name); }); }

    // Si parte con un modello gia' scelto, come nell'uso di tutti i giorni
    async Task TestReady()
    {
        cursor = delegate { return new Point(0, 270); };
        service = Service.Get("gemini"); model = "gemini-3.8-flash"; modelLists["gemini"] = new System.Collections.Generic.List<string> { "gemini-3.8-flash", "gemini-3.5-flash", "gemini-3.8-flash-lite", "gemini-3.1-pro" }; ai.SetKey("gemini", "finta"); RefreshAi();
        StartChat(); await Task.Delay(700); Shot("v1-barra", 420); Check("modello gia' scelto: solo la barra", Only(null));
        Choose(true); await Task.Delay(700); Shot("v2-selettore", 420); Check("nel selettore si vede solo il selettore", Only("Brains"));
        Choose(false); Choose(true); Choose(false); Choose(true); await Task.Delay(700); Check("anche aprendo e chiudendo in fretta", Only("Brains") && F<Grid>("Brains").Opacity > .9);
        Take("gemini-3.1-pro"); await Task.Delay(700); Check("scelto: di nuovo solo la barra", Only(null));
        talk.Add(new Turn { Question = "Ciao", Answer = "Ciao a te" }); AddTurn(talk[0]); RefreshAi(); Retarget(); await Task.Delay(700); Shot("v3-risposta", 420); Check("con una risposta si vede solo quella", Only("ChatScroll"));
        Choose(true); await Task.Delay(700); Shot("v4-selettore-con-risposta", 420); Check("selettore sopra la conversazione: solo il selettore", Only("Brains"));
        Choose(false); EnterKey(true); await Task.Delay(700); Check("chiave: solo la barra", Only(null)); EnterKey(false); await Task.Delay(700); Check("tornando indietro la risposta c'e' ancora", Only("ChatScroll"));
        StopChat(true); await Task.Delay(700); StartChat(); await Task.Delay(700); Check("chiusa e riaperta: conversazione nuova", talk.Count == 0 && Only(null) && h.X == BarH);
        Choose(true); Look(service); F<TextBlock>("DropKey").RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent }); await Task.Delay(700); Shot("v5-chiave-tolta", 420); Check("tolta la chiave: solo la prima scelta", Only("ChatSetup") && h.X == ChatHeight);
        StopChat(true); await Task.Delay(800);
    }

    // AI sul testo selezionato, con i servizi finti
    async Task TestEdit()
    {
        cursor = delegate { return new Point(0, 270); }; var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); if (fake == null) return; // servono i servizi finti
        Check("i bordi della selezione restano", Ai.Fit("  ciao\r\n", "<testo>\nUno\nDue\n</testo>") == "  Uno\r\nDue\r\n" && Ai.Fit("x", "```\nUno\n```") == "Uno");
        Service.Get("claude").Url = fake + "/claude/v1"; ai.SetKey("claude", "sk-ant-buona"); service = Service.Get("claude"); model = "claude-opus-5-6"; modelLists["claude"] = new System.Collections.Generic.List<string> { model, "claude-sonnet-5-6" }; talk.Add(new Turn { Question = "Prima", Answer = "Una chat già aperta" }); AddTurn(talk[0]); F<TextBox>("ChatBox").Text = "bozza mia"; RefreshAi();
        StartEdit("ciao marco, volevo dirti che domani nn riesco a venire perche ho un inpegno. facciamo giovedi?", IntPtr.Zero, false); await Task.Delay(700); Shot("e1-scelta", 420);
        Check("si vedono solo le azioni", OnlyEdit() && h.X == ChatHeight && F<TextBox>("ChatBox").Text == "" && passJobs.Count == 3); double before = h.X;
        EnterEdit(""); await Task.Delay(500); Shot("e2-attesa", 420); Check("mentre lavora non cambia misura", passing != null && h.X == before && F<TextBlock>("ChatGhost").Text == "Correggo…");
        await Until(delegate { return passing == null; }, 5000); await Task.Delay(700); Shot("e3-corretto", 420); Check("risultato con Sostituisci per primo", passResult != null && passResult.StartsWith("Ciao Marco") && ((TextBlock)((Button)F<StackPanel>("PassEnd").Children[0]).Content).Text == "Sostituisci" && h.X == ChatHeight);
        double tall = h.X; EnterEdit("più corto"); await Until(delegate { return passing == null; }, 5000); await Task.Delay(500); Check("si puo' cambiare ancora, partendo dal risultato", passResult == "Domani non riesco. Giovedì?"); Check("testo piu' corto: la pillola si accorcia, niente pancia", h.X == ChatHeight && h.X < tall - 15); Shot("e4-ancora", 420);
        Choose(true); await Task.Delay(600); Shot("e5-selettore", 420); Check("da qui si cambia anche modello", F<Grid>("Brains").IsVisible && !F<StackPanel>("Passage").IsVisible); Choose(false); await Task.Delay(500); Check("e il risultato resta", OnlyEdit());
        PutPassage(); await Task.Delay(1000); Shot("e6-fatto"); Check("sostituito: check e notch chiusa", !chatting && !open && passage == null && ShotOn && note == "Sostituito"); Check("la chat e la tua bozza sono intatte", talk.Count == 1 && F<TextBox>("ChatBox").Text == "bozza mia"); await Task.Delay(2200);
        StartEdit("testo da un terminale", IntPtr.Zero, true); RunEdit(Jobs[2]); await Until(delegate { return passing == null && passResult != null; }, 5000); await Task.Delay(500); Shot("e7-terminale", 420); Check("da un terminale si puo' solo copiare", passPut.Visibility == Visibility.Collapsed); StopChat(true); await Task.Delay(700);
        StartEdit("credito", IntPtr.Zero, false); Translate("Inglese"); await Until(delegate { return passing == null; }, 5000); await Task.Delay(500); Shot("e8-errore", 420); Check("errore: lo dice e si riprova", passError == "Credito di Claude finito" && passResult == null && passJobs[0].IsVisible); StopChat(true); await Task.Delay(700);
        StartEdit("tagliato", IntPtr.Zero, false); RunEdit(Jobs[0]); await Until(delegate { return passing == null; }, 5000); Check("un risultato a meta' non sostituisce", passResult == null && passError != null && passError.StartsWith("Troppo lungo")); StopChat(true); await Task.Delay(700);
        StartEdit("ciao marco", IntPtr.Zero, false); RunEdit(Jobs[0]); await Task.Delay(200); StopChat(true); await Task.Delay(2500); Check("chiusa a meta': nessun effetto in ritardo", passage == null && passing == null && !chatting && !ShotOn);
        StartChat(); await Task.Delay(700); Check("la chat normale torna normale", Only("ChatScroll") && !F<StackPanel>("Passage").IsVisible && F<TextBlock>("PassSnip") != null); StopChat(true); await Task.Delay(800); Check("poi tutto fermo", !animating && h.X == 30);
    }
    async Task TestTongues()
    {
        cursor = delegate { return new Point(0, 270); }; var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); if (fake == null) return;
        int n = 0; var two = new DoubleCtrl(delegate { n++; }); Action<int, long> tap = delegate(int k, long t) { two.Key(k, false, t); two.Key(k, true, t + 60); };
        tap(0x11, 1000); tap(0x11, 1200); Check("Ctrl due volte scatta", n == 1); tap(0x11, 1400); Check("la terza non scatta di nuovo", n == 1);
        tap(0x11, 5000); tap(0x11, 5900); Check("due Ctrl lontani no", n == 1); two.Key(0x11, false, 9000); two.Key(0x43, false, 9050); two.Key(0x43, true, 9080); two.Key(0x11, true, 9100); two.Key(0x11, false, 9200); two.Key(0x43, false, 9250); two.Key(0x43, true, 9280); two.Key(0x11, true, 9300); Check("Ctrl+C Ctrl+C no", n == 1);
        two.Key(0x11, false, 20000); two.Key(0x12, false, 20001); two.Key(0x11, true, 20050); two.Key(0x12, true, 20051); two.Key(0x11, false, 20150); two.Key(0x12, false, 20151); two.Key(0x11, true, 20200); Check("AltGr due volte no", n == 1); two.Key(0x11, false, 30000); two.Key(0x11, true, 30900); tap(0x11, 31000); Check("Ctrl tenuto premuto no", n == 1);
        Service.Get("claude").Url = fake + "/claude/v1"; ai.SetKey("claude", "sk-ant-buona"); service = Service.Get("claude"); model = "claude-opus-5-6"; RefreshAi();
        SelectPage("Ai"); cursor = delegate { return new Point(360, 5); }; SetOpen(true); await Task.Delay(800); Shot("l0-sezione"); cursor = delegate { return new Point(0, 270); }; SetOpen(false); await Task.Delay(600);
        StartEdit("Ciao Marco, domani non riesco. Facciamo giovedì?", IntPtr.Zero, false); passAt = 1; EnterEdit(""); await Task.Delay(700); Shot("l1-lingue", 420); Check("tante lingue", passLang && langs.Count >= 60 && langs[0] == "Inglese" && h.X == ChatHeight && F<ScrollViewer>("LangScroll").IsVisible && !F<StackPanel>("PassJobs").IsVisible); double tall = h.X;
        F<TextBox>("ChatBox").Text = "gi"; await Task.Delay(700); Shot("l2-filtro", 420); Check("scrivendo si filtra e sotto non resta vuoto", langs.Count == 1 && langs[0] == "Giapponese" && h.X == ChatHeight && h.X < tall - 100);
        F<TextBox>("ChatBox").Text = "napoletano"; await Task.Delay(200); Shot("l3-altra", 420); Check("una lingua che non c'e' si scrive e basta", langs.Count == 1 && langs[0] == "Napoletano");
        F<TextBox>("ChatBox").Text = "arab"; Translate(langs[0]); await Task.Delay(300); Shot("l4-attesa", 420); Check("dice in che lingua", F<TextBlock>("ChatGhost").Text == "Traduco in arabo…"); await Until(delegate { return passing == null; }, 5000); await Task.Delay(600); Shot("l5-arabo", 420); Check("arabo da destra a sinistra", passResult != null && F<TextBlock>("PassText").FlowDirection == FlowDirection.RightToLeft && h.X == ChatHeight); StopChat(true); await Task.Delay(700);
        StartEdit("Ciao Marco", IntPtr.Zero, false); Languages(true); Check("l'ultima usata e' la prima", langs[0] == "Arabo" && langs[1] == "Inglese"); Languages(false); await Task.Delay(500); Check("Esc torna alle azioni", !passLang && F<StackPanel>("PassJobs").IsVisible && h.X == ChatHeight); StopChat(true); await Task.Delay(700);
        // Gemini: rifiuta un livello di ragionamento, inciampa una volta, oppure non risponde mai
        var g = Service.Get("gemini"); g.Url = fake + "/gem"; ai.SetKey("gemini", "finta");
        Check("Gemini: se rifiuta il livello minimo si adatta", await ai.Edit(g, "gemini-flash-latest", "ciao marco", "Correggi", System.Threading.CancellationToken.None) == "Ok low");
        Check("Gemini sovraccarico: riprova da solo", await ai.Edit(g, "gemini-flash-latest", "inciampa", "Correggi", System.Threading.CancellationToken.None) == "Ok low");
        Ai.Patience = 2500; string why = null; var sw = System.Diagnostics.Stopwatch.StartNew(); try { await ai.Edit(g, "gemini-flash-latest", "muto", "Correggi", System.Threading.CancellationToken.None); } catch (AiError e) { why = e.Message; } Check("Gemini muto: non aspetta in eterno, " + why, why != null && why.Contains("in tempo") && sw.ElapsedMilliseconds < 4000); Ai.Patience = 60000;
    }
    bool OnlyEdit() { return Only(null) && F<StackPanel>("Passage").IsVisible && F<StackPanel>("Passage").Opacity > .9; }

    void HwndSource_(Action<int, IntPtr> see) { System.Windows.Interop.HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr a, int msg, IntPtr w1, IntPtr lp, ref bool done) { see(msg, lp); return IntPtr.Zero; }); }

    // Dal vero: una finestra di un altro programma, testo selezionato, sostituito
    async Task TestEditLive()
    {
        var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); string title = Environment.GetEnvironmentVariable("DROPLET_FINESTRA"); if (fake == null || title == null) return;
        cursor = delegate { return new Point(0, 270); }; Service.Get("claude").Url = fake + "/claude/v1"; ai.SetKey("claude", "sk-ant-buona"); service = Service.Get("claude"); model = "claude-opus-5-6"; RefreshAi();
        Func<string> front = delegate { return Front.Title(Native.GetForegroundWindow()); };
        await Until(delegate { return front().StartsWith(title); }, 12000); if (!front().StartsWith(title)) { log.AppendLine("SALTATA: la finestra di prova non e' davanti"); return; }
        await Task.Delay(1500); var was = Keep(); PutClip(new Clip { Text = "i miei appunti" }); await Task.Delay(300);
        twice = new DoubleCtrl(delegate { if (!grabbing) EditKeyPressed(); }); HwndSource_(delegate(int msg, IntPtr lp) { if (msg == 0x00FF) twice.Read(lp); }); twice.Set(hwnd, true); Check("ascolta la tastiera", twice.On);
        for (int i = 0; i < 2; i++) { keybd_event(0x11, 0, 0, UIntPtr.Zero); await Task.Delay(50); keybd_event(0x11, 0, 2, UIntPtr.Zero); await Task.Delay(90); }
        await Until(delegate { return passage != null; }, 4000); Check("testo selezionato letto: " + passage, passage != null && passage.StartsWith("ciao marco"));
        Check("appunti rimessi com'erano", Clipboard.GetText() == "i miei appunti");
        await Task.Delay(400); if (passage != null) { EnterEdit(""); await Until(delegate { return passing == null && passResult != null; }, 6000); PutPassage(); }
        log.AppendLine("avviso: " + note + ", davanti: " + front() + ", passi: " + passSteps); await Until(delegate { return front().Contains("Ciao Marco"); }, 4000); Check("sostituito nell'altra finestra: " + front(), front().Contains("Ciao Marco") && !front().Contains("ciao marco"));
        await Task.Delay(1500); Check("appunti ancora com'erano", Clipboard.GetText() == "i miei appunti"); Restore(was);
    }

    // Agenti: diari finti con la stessa forma di quelli veri
    async Task TestAgents()
    {
        var far = new Point(0, 270); cursor = delegate { return far; };
        var home = Path_(testDir, "casa"); var cl = Path_(home, ".claude\\projects\\prova"); var cx = Path_(home, ".codex\\sessions\\2026"); Directory.CreateDirectory(cl); Directory.CreateDirectory(cx);
        string now = DateTime.UtcNow.AddSeconds(-130).ToString("o"), f1 = Path_(cl, "a.jsonl"), f2 = Path_(cx, "b.jsonl"); Agent last = null;
        Action<string, string> say = delegate(string f, string l) { using (var s = new FileStream(f, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { var b = System.Text.Encoding.UTF8.GetBytes(l + "\n"); s.Write(b, 0, b.Length); } };
        using (new Agents(home, delegate(Agent[] a, Agent e) { Dispatcher.BeginInvoke(new Action(delegate { if (e != null) last = e; ShowAgents(a, e); })); }))
        {
            frontName = "explorer"; frontWindow = Native.GetForegroundWindow();
            say(f1, "{\"type\":\"user\",\"timestamp\":\"" + now + "\",\"entrypoint\":\"claude-desktop\",\"message\":{\"role\":\"user\",\"content\":\"fai una cosa\"}}"); await Until(delegate { return working.Length == 1; }, 3000);
            Check("Claude al lavoro", working.Length == 1 && working[0].Doing == "Sta pensando");
            say(f1, "{\"type\":\"assistant\",\"timestamp\":\"" + now + "\",\"message\":{\"role\":\"assistant\",\"stop_reason\":\"tool_use\",\"content\":[{\"type\":\"tool_use\",\"name\":\"Edit\",\"input\":{\"file_path\":\"C:\\\\x\\\\Droplet.cs\"}}]}}"); await Until(delegate { return working.Length == 1 && working[0].Doing.StartsWith("Mod"); }, 3000);
            await Task.Delay(700); Shot("a-agente"); Check("dice quale file modifica", F<TextBlock>("CSide").Text == "Modifica Droplet.cs" && F<TextBlock>("CText").Text.StartsWith("2:"));
            playing = true; RefreshMusic(); RefreshCompact(); await Task.Delay(1300); Shot("m1-musica-e-ai"); Check("con la musica: la musica resta nella pillola, l'AI si stacca", leftAct == "music" && rightAct == "music" && bubbles[0].Activity == "agent" && bubbles[0].Position > 30 && bubbles[1].Position == 0);
            StartTimer(TimeSpan.FromMinutes(5)); await Task.Delay(900); Check("con il timer: musica e timer nella pillola, AI fuori", leftAct == "music" && rightAct == "timer" && bubbles[0].Activity == "agent"); StopTimer(); playing = false; RefreshMusic(); RefreshCompact(); await Task.Delay(1500); Check("finita la musica l'AI torna nella pillola", leftAct == "agent" && bubbles[0].Position == 0);
            SelectPage("Ai"); cursor = delegate { return new Point(360, 5); }; SetOpen(true); await Task.Delay(800); Shot("b-sezione"); cursor = delegate { return far; }; SetOpen(false); await Task.Delay(500);
            say(f1, "{\"type\":\"assistant\",\"timestamp\":\"" + now + "\",\"message\":{\"role\":\"assistant\",\"stop_reason\":\"tool_use\",\"content\":[{\"type\":\"tool_use\",\"name\":\"AskUserQuestion\",\"input\":{}}]}}"); await Until(delegate { return working.Length == 1 && working[0].Waiting; }, 3000); await Task.Delay(400); Shot("c-aspetta"); Check("se ti fa una domanda lo vedi", F<TextBlock>("CText").Text == "Ti aspetta");
            say(f2, "{\"timestamp\":\"" + now + "\",\"type\":\"event_msg\",\"payload\":{\"type\":\"task_started\"}}"); await Until(delegate { return working.Length == 2; }, 3000); Check("anche Codex, insieme", working.Length == 2);
            say(f2, "{\"timestamp\":\"" + now + "\",\"type\":\"event_msg\",\"payload\":{\"type\":\"task_complete\"}}"); await Until(delegate { return last != null; }, 3000); Check("Codex ha finito", last != null && last.Kind == "codex");
            frontName = "claude"; agentInFront = AgentFront(working[0]); RefreshCompact(); Check("con Claude davanti non lo ripete", Busy == null); agentInFront = false; frontName = "explorer"; await Task.Delay(2600);
            last = null; say(f1, "{\"type\":\"assistant\",\"timestamp\":\"" + now + "\",\"message\":{\"role\":\"assistant\",\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"text\",\"text\":\"fatto\"}]}}"); await Until(delegate { return last != null; }, 3000); await Task.Delay(600); Shot("d-finito"); Check("Claude ha finito", working.Length == 0 && ShotOn && note == "Claude ha finito");
            say(f1, "{\"type\":\"user\",\"timestamp\":\"" + now + "\",\"isCompactSummary\":true,\"isVisibleInTranscriptOnly\":true,\"message\":{\"role\":\"user\",\"content\":\"This session is being continued\"}}"); say(f1, "{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":\"<command-name>/compact</command-name>\"}}"); await Task.Delay(1500); Check("compattare la conversazione non e' lavoro", working.Length == 0);
        }
        await Task.Delay(2600); Check("poi tutto fermo", !HasActivity && !animating && !second.IsEnabled);
    }
}
