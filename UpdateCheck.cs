// Le nuove versioni: una volta al giorno si chiede a GitHub qual e' l'ultima. Se ce n'e' una piu' nuova la notch si allunga e lo dice, con due gocce: Installa o Ignora.
// A GitHub non si manda niente di chi usa Droplet. Il file scaricato si installa solo se e' identico a quello pubblicato.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class Release
{
    public string Number, Url, Hash; public long Size;
    const string Home = "https://github.com/paninogamer54/Droplet/releases/download/";
    public static string Feed = "https://api.github.com/repos/paninogamer54/Droplet/releases/latest", From = Home; // cambiano solo nelle prove
    static readonly HttpClient web = Client();
    static HttpClient Client() { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; var c = new HttpClient { Timeout = TimeSpan.FromSeconds(100) }; c.DefaultRequestHeaders.Add("User-Agent", "Droplet"); return c; }

    public static Version Parse(string tag) { var m = Regex.Match(tag ?? "", @"^v?(\d{1,4})\.(\d{1,4})\.(\d{1,4})$"); return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) : null; }
    public static async Task<Release> Latest() { return Read(await web.GetStringAsync(Feed).ConfigureAwait(false)); }
    // null = non c'e', o manca qualcosa per fidarsi: l'installer, il suo indirizzo o la sua impronta
    public static Release Read(string json)
    {
        try
        {
            var o = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(json) as Dictionary<string, object>; object tag, list; if (o == null || !o.TryGetValue("tag_name", out tag) || Parse(tag as string) == null || !o.TryGetValue("assets", out list)) return null;
            foreach (var x in (object[])list)
            {
                var a = (Dictionary<string, object>)x; if (a["name"] as string != "Droplet.msi") continue; object digest; a.TryGetValue("digest", out digest); var h = Regex.Match(digest as string ?? "", @"^sha256:([0-9a-f]{64})$", RegexOptions.IgnoreCase); var url = a["browser_download_url"] as string ?? ""; long size = Convert.ToInt64(a["size"]);
                if (!h.Success || !url.StartsWith(From, StringComparison.Ordinal) || size < 1 || size > 80000000) return null; return new Release { Number = Parse((string)tag).ToString(3), Url = url, Hash = h.Groups[1].Value, Size = size };
            }
        }
        catch { } return null;
    }

    public string Place { get { return Path.Combine(Path.GetTempPath(), "Droplet-" + Number + ".msi"); } }
    public async Task Download(string to, Action<double> part)
    {
        using (var r = await web.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
        {
            r.EnsureSuccessStatusCode(); using (var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var f = File.Create(to))
            {
                var b = new byte[65536]; long done = 0; int n; while ((n = await from.ReadAsync(b, 0, b.Length).ConfigureAwait(false)) > 0) { done += n; if (done > Size) throw new InvalidDataException(); f.Write(b, 0, n); part((double)done / Size); }
            }
        }
        if (!Same(to)) { File.Delete(to); throw new InvalidDataException(); }
    }
    public bool Same(string file) { using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").Equals(Hash, StringComparison.OrdinalIgnoreCase); }
}

partial class NotchWindow
{
    Release newer; bool offering, fetching; DateTime offeredAt, lastCheck; readonly System.Windows.Threading.DispatcherTimer updates = new System.Windows.Threading.DispatcherTimer(); const double OfferH = 92, OfferSeconds = 25;
    bool UpdatesOn { get { return prefs.On("aggiornamenti"); } }

    void WatchUpdates()
    {
        if (testDir != null) return; try { foreach (var f in Directory.GetFiles(Path.GetTempPath(), "Droplet-*.msi")) File.Delete(f); } catch { } // gia' installati
        updates.Interval = TimeSpan.FromMinutes(1.5); updates.Tick += delegate { updates.Interval = TimeSpan.FromHours(1); CheckUpdate(); }; updates.Start();
    }
    async void CheckUpdate()
    {
        if (!UpdatesOn || fetching || (DateTime.Now - lastCheck).TotalHours < 23) return; Release r; try { r = await Release.Latest(); } catch { return; } // senza rete si riprova fra un'ora
        lastCheck = DateTime.Now; if (r == null || Release.Parse(r.Number) <= Release.Parse(Version)) { newer = null; RefreshSettings(); return; }
        newer = r; RefreshSettings(); if (prefs["versione.ignorata"] == r.Number) return;
        while (!Calm_ && newer == r) await Task.Delay(3000); if (newer == r && UpdatesOn) Offer(); // mai sopra un gioco o mentre stai usando la notch
    }
    // Chiesto dalle impostazioni: si guarda adesso e lo si dice li'
    string checkSaid = "";
    async void CheckNow()
    {
        checkSaid = Lang.T(", controllo…", ", checking…"); RefreshSettings(); Release r = null; bool ok = true; try { r = await Release.Latest(); } catch { ok = false; }
        if (ok) { lastCheck = DateTime.Now; newer = r != null && Release.Parse(r.Number) > Release.Parse(Version) ? r : null; }
        checkSaid = !ok ? Lang.T(", niente rete", ", no connection") : newer == null ? Lang.T(", è l'ultima", ", it's the latest") : ""; RefreshSettings();
    }
    bool Calm_ { get { return !open && !fullscreen && !capturing && !Recording && countdown == 0 && !Tall && !tourWait && flight == null && !ShotOn && !HudOn && tour_ == null && beside == null && !KeyWaiting; } }

    void Offer()
    {
        if (newer == null || touring || tourWait || capturing || Recording || countdown > 0) return; if (chatting) StopChat(false); if (searching) StopSearch(false);
        var r = newer; OfferSay(Lang.T("È uscita Droplet ", "Droplet ") + r.Number, Lang.T("Hai la ", "You have ") + Version + Lang.T(". Chiave e impostazioni restano.", ". Your key and settings stay."), Lang.T("Installa", "Install"), Lang.T("Ignora", "Ignore"), delegate { Fetch(r); }, delegate { prefs["versione.ignorata"] = r.Number; CloseOffer(); });
        offeredAt = DateTime.Now; LeaveOffer(offeredAt);
    }
    // Se non rispondi si ritira da sola: lo richiede il giorno dopo, e intanto si trova nelle impostazioni
    async void LeaveOffer(DateTime mine, double seconds = OfferSeconds)
    {
        double left = seconds; var read = offeredAgain; while (offering && offeredAt == mine && !fetching) { await Task.Delay(500); if (read != offeredAgain) { read = offeredAgain; left = seconds; } if (!CursorInside()) left -= .5; if (left <= 0) { CloseOffer(); return; } }
    }
    void CloseOffer() { if (!offering) return; CloseTour(); offering = telling = false; }

    void OfferSay(string title, string text, string yes, string no, Action go, Action stop, UIElement more = null)
    {
        telling = more != null; if (offering) Retarget();
        bool fresh_ = !offering; offering = true; tourYes = go; tourNo = stop; if (fresh_) { tourWait = false; EndHint(); touring = true; tourAt = -1; searchTurn++; host.Height = TallH; }
        var g = F<Grid>("Tour"); g.Height = Math.Max(TourH, NewsH); if (fresh_) g.Children.Clear(); var face = new Grid { Height = telling ? NewsH : OfferH, VerticalAlignment = VerticalAlignment.Top }; face.Children.Add(new System.Windows.Shapes.Path { Data = Icon("Logo"), Stretch = Stretch.Uniform, Width = 34, Height = 34, Fill = new SolidColorBrush(Lagoon), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16, (OfferH - 34) / 2, 0, 0) });
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(66, 24, 12, 0) }; words.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)host.FindResource("Display"), FontSize = 18, FontWeight = FontWeights.SemiBold }); tourText = new TextBlock { Text = text, FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(0xC7, 0xC7, 0xCC)), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }; words.Children.Add(tourText); face.Children.Add(words); if (more != null) face.Children.Add(more);
        var old = tourFace; tourFace = face; g.Children.Add(face); if (!fresh_ && old != null) { Sink(old, 90, delegate { g.Children.Remove(old); }); Arrive(face, 190, 80); }
        ((TextBlock)tourGo.Content).Text = yes; ((TextBlock)tourSkip.Content).Text = no; Lit(tourGo, yes != Lang.T("Un attimo…", "One moment…"), false); Lit(tourSkip, false, false); if (!fresh_) return;
        g.Visibility = Visibility.Visible; g.IsHitTestVisible = true; Fade(g, 1, 180, 10); if (open) Retarget(); else SetOpen(true); var o = F<Grid>("Open"); o.IsHitTestVisible = false; Fade(o, 0, 80, 0);
    }

    // Solo la copia messa dall'installer si aggiorna da sola; quella portatile apre la pagina
    bool Installed { get { return string.Equals(Path.GetDirectoryName(typeof(NotchWindow).Assembly.Location), Path_(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Droplet"), StringComparison.OrdinalIgnoreCase); } }
    Action<string> install; // nelle prove
    async void Fetch(Release r)
    {
        if (fetching) return; if (install == null && !Installed) { CloseOffer(); try { launch("https://github.com/paninogamer54/Droplet/releases/latest", ""); } catch { } return; }
        fetching = true; bool stopped = false; OfferSay(Lang.T("Scarico Droplet ", "Downloading Droplet ") + r.Number, "0%", Lang.T("Un attimo…", "One moment…"), Lang.T("Annulla", "Cancel"), delegate { }, delegate { stopped = true; CloseOffer(); }); string why = null; var to = r.Place;
        try
        {
            await r.Download(to, delegate(double p) { if (stopped) throw new OperationCanceledException(); Dispatcher.BeginInvoke(new Action(delegate { if (offering && fetching) tourText.Text = Math.Round(p * 100) + "%"; })); });
            if (!stopped)
            {
                OfferSay(Lang.T("Installo Droplet ", "Installing Droplet ") + r.Number, Lang.T("Mi chiudo e torno subito.", "I'll close and be right back."), Lang.T("Un attimo…", "One moment…"), Lang.T("Chiudi", "Close"), delegate { }, CloseOffer);
                using (File.Open(to, FileMode.Open, FileAccess.Read, FileShare.Read)) // da qui in poi nessuno puo' cambiarlo
                {
                    if (!r.Same(to)) throw new InvalidDataException(); if (install != null) install(to); else launch("msiexec.exe", "/i \"" + to + "\" /passive");
                    await Task.Delay(install != null ? 300 : 60000); // di solito l'installer ci chiude molto prima
                }
                if (install == null) why = Lang.T("L'installazione non è finita.", "The installation didn't finish.");
            }
        }
        catch (OperationCanceledException) { } catch (InvalidDataException) { why = Lang.T("Il file non è quello pubblicato: l'ho buttato.", "This isn't the file that was published: I threw it away."); } catch { why = Lang.T("Non riesco a scaricarla. C'è internet?", "Can't download it. Is the internet on?"); }
        fetching = false; if (why != null && offering) { OfferSay(Lang.T("Aggiornamento non riuscito", "Update failed"), why, Lang.T("Riprova", "Try again"), Lang.T("Chiudi", "Close"), delegate { Fetch(r); }, CloseOffer); offeredAt = DateTime.Now; LeaveOffer(offeredAt); }
    }
}
