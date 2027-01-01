// Prove di: domanda sullo schermo, JPG dal ripiano, contagocce (Droplet.exe --test <cartella> 17)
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
    async Task TestNew()
    {
        var far = new Point(0, 270); var on = new Point(360, 5); cursor = delegate { return far; };
        // Contagocce
        var pic = Sample(1920, 1080); var d = new Dropper(pic, 1.25); var px = new byte[4]; bool same = true;
        foreach (var p in new[] { new[] { 300, 400 }, new[] { 0, 0 }, new[] { 1919, 1079 }, new[] { 1500, 90 } }) { d.Aim(p[0], p[1]); pic.CopyPixels(new Int32Rect(p[0], p[1], 1, 1), px, 4, 0); same &= d.Now == Color.FromRgb(px[2], px[1], px[0]); }
        Check("il colore e' quello del pixel puntato, anche agli angoli", same); Check("codice", Dropper.Hex(Color.FromRgb(0x4D, 0x08, 0xC2)) == "#4D08C2");
        d.Aim(5000, -9); Check("non esce dallo schermo", d.At == new Point(1919, 0));
        int n = 0; foreach (var p in new[] { new Point(1113, 300), new Point(700, 1060) })
        {
            d.Aim((int)p.X, (int)p.Y); d.Stage.Measure(new Size(1536, 864)); d.Stage.Arrange(new Rect(0, 0, 1536, 864)); d.Stage.UpdateLayout();
            var r = new RenderTargetBitmap(1536, 864, 96, 96, PixelFormats.Pbgra32); r.Render(d.Stage); var cut = new CroppedBitmap(r, new Int32Rect(Math.Max(0, (int)(p.X / 1.25) - 250), Math.Max(0, Math.Min(864 - 260, (int)(p.Y / 1.25) - 120)), 500, 260));
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(cut)); using (var f = File.Create(Path_(testDir, "lente" + n++ + ".png"))) e.Save(f);
        }
        d.End(null);
        await Swallow(Color.FromRgb(0xE0, 0x8A, 0x7A), new Point(900, 500)); await Task.Delay(700); Shot("c1-colore"); Check("la notch mostra il colore e il codice", ShotOn && note == "#E08A7A"); await Task.Delay(2300);
        SelectPage("Capture"); cursor = delegate { return on; }; SetOpen(true); await Task.Delay(700); Shot("c2-sezione"); Check("la notch non cresce", h.X == OpenH && w.X == OpenW);

        // JPG
        var dir = Path_(testDir, "foto"); var webp = Path_(dir, "gatto.webp"); var heic = Path_(dir, "IMG_0001.heic"); var broken = Path_(dir, "rotta.webp");
        if (File.Exists(webp))
        {
            foreach (var f in Directory.GetFiles(dir, "*.jpg")) File.Delete(f);
            var turned = Path_(dir, "girata.jpg"); var info = new BitmapMetadata("jpg"); info.SetQuery("/app1/ifd/{ushort=274}", (ushort)6); var en = new JpegBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(Sample(400, 200), null, info, null)); using (var f = File.Create(turned)) en.Save(f);
            var straight = await Jpg(turned); var im = BitmapFrame.Create(new Uri(straight), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); Check("una foto girata esce dritta: " + im.PixelWidth + "x" + im.PixelHeight, im.PixelWidth == 200 && im.PixelHeight == 400);
            File.WriteAllText(broken, "non sono una foto"); SelectPage("Shelf"); AddFiles(new[] { webp, heic, broken, turned }); await Task.Delay(500); Shot("j1-ripiano"); Check("etichetta solo dove serve", CanJpg(webp) && CanJpg(heic) && !CanJpg(turned) && F<Button>("AllJpg").IsVisible);
            var all_ = ToJpg(files.FindAll(CanJpg).ToArray()); await Until(delegate { return converting.Count == 0; }, 15000); await Task.Delay(400); Shot("j2-fatto");
            Check("i JPG prendono il posto degli originali", files[0].EndsWith("gatto.jpg") && files[1].EndsWith("IMG_0001.jpg") && files.Count == 4); foreach (var x in jpgError) log.AppendLine(System.IO.Path.GetFileName(x.Key) + ": " + x.Value);
            Check("gli originali restano", File.Exists(webp) && File.Exists(heic)); Check("un file rotto lo dice e resta", files[2] == broken && jpgError.ContainsKey(broken) && !File.Exists(Path_(dir, "rotta.jpg")));
            if (files[0].EndsWith(".jpg")) { var g = new FormatConvertedBitmap(BitmapFrame.Create(new Uri(files[0]), BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgr24, null, 0); g.CopyPixels(new Int32Rect(2, 2, 1, 1), px, 4, 0); Check("dove era trasparente e' bianco: " + px[0] + "," + px[1] + "," + px[2], px[0] > 250 && px[1] > 250 && px[2] > 250); }
            Check("due volte non sovrascrive", (await Jpg(webp)).EndsWith("gatto (2).jpg"));
            Check("un JPG fatto da noi non e' un download", made.Contains(Path_(dir, "gatto.jpg"))); files.Clear(); jpgError.Clear(); RefreshShelf();
        }

        // Domanda su quello che si vede
        SelectPage("Ai"); await Task.Delay(500); Shot("v0-sezione"); cursor = delegate { return far; }; SetOpen(false); await Task.Delay(600);
        var big = Shot_.Of(Sample(3840, 2160)); var back = BitmapFrame.Create(new MemoryStream(Convert.FromBase64String(big.Data)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad); Check("immagine ridotta: " + back.PixelWidth + "x" + back.PixelHeight + ", " + big.Data.Length / 1024 + " KB", back.PixelWidth == 1568 && back.PixelHeight == 882 && big.Small.PixelWidth == 160);
        var fake = Environment.GetEnvironmentVariable("DROPLET_FINTI"); if (fake == null) return;
        Service.Get("claude").Url = fake + "/claude/v1"; Service.Get("lmstudio").Url = fake + "/lm/v1"; Service.Get("openai").Url = fake + "/openai/v1"; Service.Get("groq").Url = fake + "/cieco/v1"; ai.SetKey("claude", "k"); ai.SetKey("openai", "k"); ai.SetKey("groq", "k");
        service = Service.Get("claude"); model = "claude-opus-5-6"; RefreshAi();
        Check("in Alt+Spazio", OwnHits("colore")[0].Name == "Contagocce" && OwnHits("screenshot")[0].Path == "droplet:Capture" && OwnHits("timer")[0].Path == "droplet:Timer");
        StartChat(); await Task.Delay(600); Shot("v1-barra", 420); Attach(Shot_.Of(Sample(800, 450))); await Task.Delay(400); Shot("v2-allegata", 420); Check("allegata, e la pillola non cresce", F<Border>("ChatShot").IsVisible && h.X == BarH && F<TextBlock>("ChatGhost").Text == "Invio la spiega, o chiedi");
        AskAi(""); await Task.Delay(250); Check("partita: non e' piu' allegata", shot == null && asking != null); await Until(delegate { return asking == null; }, 6000); await Task.Delay(700); Shot("v3-risposta", 420); Check("Claude l'ha vista: " + talk[0].Answer, talk[0].Answer == "Vedo 1 immagine");
        AskAi("e il titolo?"); await Until(delegate { return asking == null; }, 6000); Check("la domanda dopo la ricorda ancora: " + talk[1].Answer, talk[1].Answer == "Vedo 1 immagine");
        foreach (var id in new[] { "openai", "lmstudio" }) { NewTalk(); service = Service.Get(id); model = "finto"; Attach(Shot_.Of(Sample(300, 200))); AskAi("cosa vedi?"); await Until(delegate { return asking == null; }, 6000); Check(id + ": " + talk[0].Answer, talk[0].Answer == "Vedo 1 immagine"); }
        NewTalk(); service = Service.Get("groq"); Attach(Shot_.Of(Sample(300, 200))); AskAi("cosa vedi?"); await Until(delegate { return asking == null; }, 6000); await Task.Delay(600); Shot("v4-cieco", 420); Check("modello che non vede: lo dice, e l'immagine resta per riprovare", talk[0].Failed && talk[0].Answer.StartsWith("Questo modello non vede") && shot != null);
        NewTalk(); Check("nuova conversazione: via anche l'immagine", shot == null); AskAi("ciao"); await Until(delegate { return asking == null; }, 6000); Check("senza immagine tutto come prima", talk[0].Answer == "Solo testo");
        StopChat(true, true); await Task.Delay(500); Check("chiusa per ritagliare: la conversazione resta", talk.Count == 1); StartChat(); await Task.Delay(500); Check("e si ritrova", Only("ChatScroll"));
        AskAi("ancora"); await Task.Delay(100); StopChat(true); await Task.Delay(300); Check("chiusa mentre risponde: non si perde", asking != null && talk.Count == 1); await Until(delegate { return asking == null; }, 6000); Check("risposta pronta da leggere", unread && talk.Count == 2);
        StartChat(); await Task.Delay(500); Check("riaperta si legge", talk.Count == 2 && Only("ChatScroll")); Attach(Shot_.Of(Sample(300, 200))); F<TextBox>("ChatBox").Text = "";
        StopChat(true); await Task.Delay(60); Check("chiudendo il testo sfuma, non sparisce", F<ScrollViewer>("ChatScroll").IsVisible && F<ScrollViewer>("ChatScroll").Opacity > .5); await Task.Delay(700); Check("letta e chiusa: vuota, anche l'immagine", talk.Count == 0 && shot == null && !unread && !HasActivity);
        StartChat(); await Task.Delay(700); Shot("v5-riaperta", 420); Check("si riparte da capo", h.X == BarH && F<TextBlock>("ChatGhost").Text == "Chiedi qualcosa" && !F<ScrollViewer>("ChatScroll").IsVisible);
        StopChat(true); await Task.Delay(900); Check("poi tutto fermo", !animating && h.X == 30);
    }
}
