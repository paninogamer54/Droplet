// Le cose di tutti i giorni che si chiedono a parole: aprire app, cartelle, file e siti, cercare sul web, fotografare lo schermo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

partial class NotchWindow
{
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    static readonly string[][] Sites = { new[] { "youtube", "https://www.youtube.com" }, new[] { "gmail", "https://mail.google.com" }, new[] { "google maps", "https://maps.google.com" }, new[] { "maps", "https://maps.google.com" }, new[] { "google drive", "https://drive.google.com" }, new[] { "google", "https://www.google.com" }, new[] { "whatsapp", "https://web.whatsapp.com" }, new[] { "instagram", "https://www.instagram.com" }, new[] { "facebook", "https://www.facebook.com" }, new[] { "tiktok", "https://www.tiktok.com" }, new[] { "netflix", "https://www.netflix.com" }, new[] { "amazon", "https://www.amazon.it" }, new[] { "chatgpt", "https://chatgpt.com" }, new[] { "claude", "https://claude.ai" }, new[] { "gemini", "https://gemini.google.com" }, new[] { "wikipedia", "https://it.wikipedia.org" }, new[] { "github", "https://github.com" }, new[] { "twitch", "https://www.twitch.tv" }, new[] { "reddit", "https://www.reddit.com" }, new[] { "spotify", "https://open.spotify.com" }, new[] { "twitter", "https://x.com" }, new[] { "x", "https://x.com" }, new[] { "outlook", "https://outlook.live.com" }, new[] { "ebay", "https://www.ebay.it" } };
    static readonly Regex Runs = new Regex(@"\.(exe|msi|msix|appx|bat|cmd|com|scr|ps1|psm1|vbs|vbe|js|jse|wsf|wsh|hta|lnk|url|reg|jar|cpl|pif|scf|inf|iso|img)$", RegexOptions.IgnoreCase); // eseguono qualcosa: non si aprono da qui

    static string Known_(string q)
    {
        q = Regex.Replace(q, @"^(la |il |i |le )?(cartella |mia cartella )?(dei |delle |del |di )?", "");
        switch (q)
        {
            case "download": case "downloads": case "scaricati": return Downloads.Folder;
            case "desktop": case "scrivania": return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            case "documenti": case "documents": return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            case "immagini": case "foto": case "pictures": return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            case "video": case "videos": return Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            case "musica": case "music": return Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            case "cestino": return "shell:RecycleBinFolder"; case "questo pc": case "computer": case "esplora file": return "shell:MyComputerFolder";
            case "impostazioni": case "impostazioni di windows": return "ms-settings:"; case "bluetooth": case "impostazioni bluetooth": return "ms-settings:bluetooth"; case "wifi": case "wi-fi": case "impostazioni wifi": return "ms-settings:network-wifi"; case "impostazioni schermo": case "schermo": return "ms-settings:display"; case "impostazioni audio": case "audio": return "ms-settings:sound";
        }
        return null;
    }
    static bool Mentions(string ask, string word) { return Regex.IsMatch(Plain(ask ?? ""), @"(?<!\w)" + Regex.Escape(word)); }

    // Non serve dire di che cosa si tratta: si prova con app, cartelle, siti noti e file, in quest'ordine
    Esito OpenThing(Work w, string what, string kind, CancellationToken stop)
    {
        what = what.Trim(' ', '"', '“', '”', '`'); if (what.Length == 0) throw new AiError("Cosa devo aprire?"); string path; lock (ids) ids.TryGetValue(what, out path);
        if (path != null) return OpenFile(w, path);
        // "...e poi aprila": e' la cartella appena fatta
        if (w.Born != null && Directory.Exists(w.Born) && (Plain(what).Contains(Plain(System.IO.Path.GetFileName(w.Born))) || Regex.IsMatch(Plain(what), @"^(la )?(nuova )?cartella$") || Regex.IsMatch(w.Ask ?? "", @"\bapri(la| la cartella)\W*$", RegexOptions.IgnoreCase))) return OpenFile(w, w.Born);
        var q = Regex.Replace(Plain(what), @"^(l'|lo |la |il )?(app|applicazione|programma|sito|sito di|file)\s+(di\s+)?", "").Trim(); bool any = kind.Length == 0 || kind == "qualsiasi";
        if (kind != "file" && kind != "sito") { var k = Known_(q); if (k != null) return Go_(w, k.StartsWith("ms-") ? k : "explorer.exe", k.StartsWith("ms-") ? "" : k.StartsWith("shell:") ? k : "\"" + k + "\"", "la cartella " + what); }
        for (int i = 0; i < 100 && !index.Ready; i++) { if (i == 0) index.Refresh(20); stop.ThrowIfCancellationRequested(); Thread.Sleep(100); }
        Hit maybe = null; // somiglia soltanto: prima si guarda tra cartelle e file
        if (any || kind == "app") { maybe = index.App(q); if (maybe != null && (kind == "app" || maybe.Score > 50)) return Go_(w, "explorer.exe", maybe.Path, maybe.Name); }
        if (any || kind == "app" || kind == "sito")
        {
            foreach (var s in Sites) if (q == s[0] || q == s[0] + ".com" || q == s[0] + ".it") return Go_(w, s[1], "", s[0]);
            // Un indirizzo vale solo se l'hai nominato tu: cio' che sta scritto in un documento non deve poter aprire pagine
            var m = Regex.Match(what, @"^(?:https?://)?((?:[a-z0-9-]+\.)+[a-z]{2,})(/[\w\-./%]*)?$", RegexOptions.IgnoreCase);
            if (m.Success && !Runs.IsMatch(what)) { var host_ = m.Groups[1].Value.ToLowerInvariant(); var parts = host_.Split('.'); if (!Mentions(w.Ask, parts[parts.Length - 2])) throw new AiError("Questo indirizzo non l'ha chiesto l'utente"); return Go_(w, "https://" + host_ + (Mentions(w.Ask, host_ + m.Groups[2].Value.ToLowerInvariant()) ? m.Groups[2].Value : ""), "", host_); }
        }
        if (any || kind == "cartella") { var f = index.Search(q, 12, null).Find(delegate(Hit h) { return h.Folder && Plain(h.Name).Contains(q); }); if (f != null) return Go_(w, "explorer.exe", "\"" + f.Path + "\"", "la cartella " + f.Name); }
        if (any || kind == "file")
        {
            var f = index.Search(q, 12, null).Find(delegate(Hit h) { return !h.Folder && !h.App && !Runs.IsMatch(h.Name); }); if (f != null) return OpenFile(w, f.Path); if (maybe != null) return Go_(w, "explorer.exe", maybe.Path, maybe.Name);
            w.Searches++; var r = Find(O("nome", new object[] { q }, "contiene", new object[] { q }), stop); return new Esito { Text = "Non c'è un file con questo nome. Cercando anche dentro i file: " + r.Text + "\nSe uno è quello giusto aprilo con il suo codice." };
        }
        return new Esito { Text = "\"" + what + "\" non è installato su questo PC" + (kind == "app" ? " e non è un sito che conosco" : "") + ". Dillo all'utente e, se ha senso, proponi di cercarlo sul web.", Bad = true };
    }
    // Lei annuncia o esita, ma la richiesta e' semplice e chiara: la fa Droplet. null = non e' questo il caso
    string Instead(Work w, string answer)
    {
        if (w.Opened + w.Commands + w.Made + w.Moved + w.Show.Count > 0) return null; var ask = (w.Ask ?? "").Trim().TrimEnd('.', '!', '?');
        try
        {
            var m = Regex.Match(ask, @"^(?:per favore\s+|puoi\s+|mi\s+)*(?:apri|aprimi|aprire|avvia|lancia|vai su|vai in)\s+(.{2,60})$", RegexOptions.IgnoreCase);
            if (m.Success && !Regex.IsMatch(m.Groups[1].Value, @"\b(e|poi|quindi|ma)\b|[,;:]"))
            {
                found = null; OpenThing(w, Regex.Replace(m.Groups[1].Value, @"^(?:il |lo |la |i |l')?(?:file|documento|pdf)\s+(?:del|dello|della|dei|di|dell')?\s*", "", RegexOptions.IgnoreCase), "", CancellationToken.None);
                if (w.Opened == 0 && found != null) OpenFile(w, found); return w.Opened > 0 ? "Aperto." : null;
            }
            // Cose che cambiano ogni giorno: dire "non lo so" e basta non serve a nessuno
            if (Regex.IsMatch(ask, @"\b(che tempo|meteo|previsioni|notizie|quanto costa|prezz[oi]|orari[oi]?|chi ha vinto|risultat[oi] d)", RegexOptions.IgnoreCase) && !Regex.IsMatch(ask, @"\b(file|ripiano|fattur|scriv|traduc)", RegexOptions.IgnoreCase) && Regex.IsMatch(answer, @"\bnon\b|cerca|ricerca", RegexOptions.IgnoreCase))
            { Web(w, ask, "google"); return "È una cosa che cambia ogni giorno: ti ho aperto la ricerca."; }
        }
        catch (AiError) { }
        return null;
    }

    Esito OpenFile(Work w, string path)
    {
        if (Runs.IsMatch(path)) throw new AiError("È un programma o uno script: per sicurezza va aperto a mano. Mostralo con mostra_file"); if (!File.Exists(path) && !Directory.Exists(path)) throw new AiError("Non c'è più");
        return Go_(w, path, "", System.IO.Path.GetFileName(path));
    }
    Esito Go_(Work w, string file, string args, string name)
    {
        Dispatcher.Invoke(new Action(delegate { launch(file, args); })); w.Opened++; return new Esito { Text = "Aperto: " + name + "." };
    }

    Esito Web(Work w, string text, string where)
    {
        if (text.Length == 0) throw new AiError("Cosa devo cercare?"); if (text.Length > 200) text = text.Substring(0, 200); bool mine = false; foreach (var x in Regex.Split(Plain(text), @"\W+")) if (x.Length > 2 && Mentions(w.Ask, x.Substring(0, Math.Min(x.Length, 5)))) mine = true; if (!mine) throw new AiError("L'utente non ha chiesto di cercare questo");
        var q = Uri.EscapeDataString(text); return Go_(w, where == "youtube" ? "https://www.youtube.com/results?search_query=" + q : where == "maps" ? "https://www.google.com/maps/search/" + q : where == "immagini" ? "https://www.google.com/search?udm=2&q=" + q : "https://www.google.com/search?q=" + q, "", "la ricerca \"" + text + "\"" + (where.Length > 0 && where != "google" ? " su " + where : ""));
    }

    // La chat si fa da parte, altrimenti finirebbe in mezzo
    async Task<Esito> Screen(Work w, string what)
    {
        w.Opened++;
        var t = (Task)Dispatcher.Invoke(new Func<Task>(async delegate
        {
            if (what == "ferma_registrazione") { if (!Recording) throw new AiError("Non sto registrando"); StopRecording(); return; }
            if (capturing || Recording) throw new AiError("Sto già catturando lo schermo");
            if (chatting) StopChat(true, true); await Task.Delay(320);
            if (testDir != null && what != "screenshot") { did = what; return; }
            if (what == "colore") PickColor(); else if (what == "registra_schermo") await StartRecording(0); else await Shoot(what == "screenshot_area" ? 2 : what == "screenshot_finestra" ? 1 : 0);
        }));
        await t; return new Esito { Text = what == "registra_schermo" ? "Registrazione avviata: si ferma dalla notch." : what == "ferma_registrazione" ? "Registrazione fermata: il video è nel ripiano." : what == "colore" ? "Contagocce aperto." : "Fatto: copiato negli appunti" + (prefs.On("foto.salva") ? " e salvato nel ripiano." : ".") };
    }
    string did; // solo per le prove
}
