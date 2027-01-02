// Cosa puo' fare davvero la chat: trovare i file che descrivi, lavorare su quelli nel ripiano, creare tabelle e PDF.
// L'AI decide, Droplet esegue. Gli originali non si toccano: l'unica eccezione e' rinominare, che chiede prima e si annulla dopo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Args = System.Collections.Generic.IDictionary<string, object>;

class Esito { public string Text; public List<Shot_> Pics; public Func<Task<string>> Read; public bool Bad; } // Read: le stesse immagini lette come testo, per i modelli che non vedono
class Kit { public List<object[]> Tools = new List<object[]>(); public Func<string, Args, CancellationToken, Task<Esito>> Run; public Func<string, string> False; } // False: cosa dichiara la risposta che in realta' non e' stato fatto

partial class NotchWindow
{
    static Dictionary<string, object> O(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
    static object Str_(string what) { return O("type", "string", "description", what); }
    static object List_(string what) { return O("type", "array", "items", O("type", "string"), "description", what); }
    static object Num_(string what) { return O("type", "number", "description", what); }
    static object[] Tool(string name, string what, string[] must, params object[] props) { return new object[] { name, what, O("type", "object", "properties", O(props), "required", must) }; }
    static readonly string[] Kinds = { "qualsiasi", "pdf", "foto", "video", "musica", "documento", "foglio", "presentazione", "archivio" };
    static readonly string[][] KindExt = { null, new[] { ".pdf" }, new[] { ".jpg", ".jpeg", ".png", ".webp", ".heic", ".heif", ".gif", ".bmp", ".tif", ".tiff" }, new[] { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv" }, new[] { ".mp3", ".wav", ".flac", ".m4a", ".ogg", ".aac" }, new[] { ".pdf", ".doc", ".docx", ".odt", ".rtf", ".txt", ".md" }, new[] { ".xls", ".xlsx", ".ods", ".csv" }, new[] { ".ppt", ".pptx", ".odp" }, new[] { ".zip", ".rar", ".7z" } };

    // I file hanno un codice: l'AI puo' usare solo quelli che ha visto qui, mai un percorso inventato
    readonly Dictionary<string, string> ids = new Dictionary<string, string>();
    string IdOf(string path) { lock (ids) { foreach (var k in ids) if (k.Value.Equals(path, StringComparison.OrdinalIgnoreCase)) return k.Key; var id = "f" + (ids.Count + 1); ids[id] = path; return id; } }
    List<string> Files_(Args a, string key)
    {
        var l = new List<string>(); var all = a.ContainsKey(key) ? a[key] as object[] : null; if (all == null) throw new AiError("Manca l'elenco dei file in '" + key + "'");
        foreach (var o in all) { string p; lock (ids) if (!ids.TryGetValue(Convert.ToString(o).Trim(), out p)) throw new AiError("Codice file sconosciuto: " + o + ". Usa i codici f1, f2… dati da ripiano o cerca_file"); if (!There(p)) throw new AiError("Il file " + System.IO.Path.GetFileName(p) + " non c'è più"); if (!l.Contains(p)) l.Add(p); }
        if (l.Count == 0) throw new AiError("Nessun file indicato"); return l;
    }
    static string Text_(Args a, string k) { return a.ContainsKey(k) && a[k] != null ? Convert.ToString(a[k], CultureInfo.InvariantCulture).Trim() : ""; }
    static double Num(Args a, string k) { double v; return double.TryParse(Text_(a, k).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; }
    static string[] Words_(Args a, string k) { var o = a.ContainsKey(k) ? a[k] : null; var l = o as object[]; if (l == null) return Text_(a, k).Length > 0 ? new[] { Plain(Text_(a, k)) } : new string[0]; return Array.FindAll(Array.ConvertAll(l, delegate(object x) { return Plain(Convert.ToString(x)).Trim(); }), delegate(string x) { return x.Length > 1; }); }

    // Se si parla dei file nel ripiano, l'elenco parte insieme alla domanda: un passaggio in meno. Altrimenti i nomi non si mandano
    string WithShelf(string text)
    {
        if (!Regex.IsMatch(text, @"\b(ripiano|quest[iea]|quell[iea]|prendi(?:lo|li|la|le)?|file|foto|fattur\w+|document\w+|pdf|immagin\w+|scontrin\w+|shelf|these|those|this|photos?|pictures?|images?|invoices?|receipts?|documents?|files)\b", RegexOptions.IgnoreCase) || Regex.IsMatch(text, @"\b(trov|cerc)\w*|\b(find|search|look for)\b", RegexOptions.IgnoreCase) || Regex.IsMatch(text, @"\b(cancell|elimin|butt|svuot|delet|remov|trash|empty)", RegexOptions.IgnoreCase) || !files.Exists(File.Exists)) return text;
        // Senza la data del file: i modelli la scambiano per quella scritta nel documento. E senza cio' che ha appena creato l'AI
        var l = files.FindAll(delegate(string p) { return File.Exists(p) && !born.Contains(p); }); if (l.Count == 0) return text;
        return text + "\n\n[File nel ripiano]\n" + string.Join("\n", l.ConvertAll(delegate(string p) { return IdOf(p) + " | " + System.IO.Path.GetFileName(p) + " | " + Mb(new FileInfo(p).Length); }).ToArray()) + (Regex.IsMatch(text, @"\b(unisc|unir|allegger|pes|mb\b|compri|ridu|cartell|spost|copi|mett|apri|merg|combin|join|shrink|attach|reduc|folder|mov|cop|put|open)", RegexOptions.IgnoreCase) ? "" : "\n[Prima leggili tutti con una sola chiamata a leggi_file, foto comprese. Poi completa la richiesta senza fare altre domande.]");
    }

    readonly HashSet<string> born = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    string found; // il migliore dell'ultima ricerca
    // Ha trovato e nominato un file ma si e' dimenticata di mostrarlo: lo si mostra lo stesso
    string ShowNamed(Work w, string answer)
    {
        if (w.Searches == 0 || w.Show.Count > 0) return answer;
        // Ha i risultati davanti e chiede ancora dettagli: intanto si mostra il piu' probabile
        if (found != null && File.Exists(found) && Regex.IsMatch(w.Ask ?? "", @"^\W*(mi\s+)?(puoi\s+)?(trov|cerc|dov)|" + Lang.Please + @"(find|search|look for|where)\b", RegexOptions.IgnoreCase) && Regex.IsMatch(answer, @"\?|dettagl|specific|ho bisogno|avrei bisogno|dovrei sapere|details?\b|\bi need\b|could you", RegexOptions.IgnoreCase)) { w.Show.Add(found); AddVisitor(found); return Lang.T("Il più probabile è questo. Se non è lui, dammi un dettaglio in più.", "This one looks most likely. If it's not it, give me one more detail."); }
        var l = new List<string>();
        lock (ids) foreach (var k in ids) if (File.Exists(k.Value) && (answer.IndexOf(System.IO.Path.GetFileName(k.Value), StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(answer, @"(?<![\w.#])" + k.Key + @"(?!\w)"))) l.Add(k.Value);
        if (l.Count == 0 && found != null && File.Exists(found) && Regex.IsMatch(answer, @"\btrovat|\becco|\bmostr|\bfound|\bhere|\bshow", RegexOptions.IgnoreCase) && !Regex.IsMatch(answer, @"\bnon\b|\b(not|no|unable)\b|n['’]t\b", RegexOptions.IgnoreCase)) l.Add(found);
        foreach (var p in l.GetRange(0, Math.Min(4, l.Count))) { w.Show.Add(p); AddVisitor(p); }
        return answer;
    }

    // Il nome di uno strumento e' roba interna: se scappa, si dice cosa fa oppure si toglie
    static readonly string[][] Plainly = { new[] { "cerca_file", Lang.T("cercare un file", "search for a file") }, new[] { "mostra_file", Lang.T("mostrarti il file", "show you the file") }, new[] { "leggi_file", Lang.T("leggere i file", "read the files") }, new[] { "unisci_pdf", Lang.T("unire i file in un PDF", "merge the files into a PDF") }, new[] { "crea_pdf", Lang.T("creare un PDF", "create a PDF") }, new[] { "crea_tabella", Lang.T("creare una tabella", "create a table") }, new[] { "alleggerisci", Lang.T("alleggerire le foto", "shrink the photos") }, new[] { "rinomina", Lang.T("rinominare i file", "rename the files") }, new[] { "guida", "guidarti" }, new[] { "ripiano", Lang.T("guardare nel ripiano", "look at the shelf") }, new[] { "comando", Lang.T("gestire timer, musica e volume", "control timer, music and volume") }, new[] { "cerca_web", Lang.T("cercare sul web", "search the web") }, new[] { "crea_cartella", Lang.T("creare una cartella", "create a folder") }, new[] { "crea_testo", Lang.T("creare un file di testo", "create a text file") }, new[] { "sposta", Lang.T("spostare i file", "move the files") }, new[] { "copia", Lang.T("copiare i file", "copy the files") }, new[] { "apri", "aprire" }, new[] { "meteo", Lang.T("guardare il meteo", "check the weather") }, new[] { "schermo", Lang.T("catturare lo schermo", "capture the screen") }, new[] { "ora_in", Lang.T("guardare che ore sono", "check the time") }, new[] { "quanto_manca", Lang.T("contare i giorni", "count the days") }, new[] { "spazio_disco", Lang.T("guardare lo spazio sul disco", "check the disk space") }, new[] { "converti", "convertire" }, new[] { "calcola", Lang.T("fare il conto", "do the math") }, new[] { "grafico", Lang.T("disegnare un grafico", "draw a chart") }, new[] { "scelta", Lang.T("farti scegliere", "let you choose") }, new[] { "parola", Lang.T("spiegare la parola", "explain the word") }, new[] { "qr", Lang.T("disegnare un QR", "draw a QR code") } };
    static string NoTools(string t)
    {
        t = Regex.Replace(t, @"\b(?:lo strumento|la funzione) (?:di|per la) (?=(?:ricerca|lettura|creazione|unione|rinomina)\b)", "la ", RegexOptions.IgnoreCase);
        const string q = "[`'\"“”*]*", what = @"(?:l[oa]\s+|un[oa]?\s+|gli\s+|il\s+|mio\s+|miei\s+)*(?:strument[oi]|funzion[ei]|comando|tool)(?:\s+(?:chiamat[oa]|di nome))?\s+";
        if (Lang.En) foreach (var p in Plainly) t = Regex.Replace(t, @"(?:(?:using|with|via|through|calling) )?the [`'""*]*" + p[0] + @"[`'""*]* (?:tool|function|command)", p[0].Contains("_") ? p[0] : "this", RegexOptions.IgnoreCase);
        foreach (var p in Plainly)
        {
            var name = q + Regex.Escape(p[0]) + @"(?:\(\))?" + q + @"(?!\w)"; var o = RegexOptions.IgnoreCase; var say = p[1];
            t = Regex.Replace(t, @",?\s*\b(?:usando|utilizzando|tramite|con|attraverso|chiamando|mediante)\s+" + what + name, "", o);
            t = Regex.Replace(t, @"\b(?:usare|utilizzare|chiamare|impiegare|eseguire)\s+" + what + name + @"(?:\s+per\s+(?=\w+(?:are|ere|ire|r[lmtcv]\w{1,2})\b))", "", o); // "usare lo strumento X per fare" diventa "fare"
            t = Regex.Replace(t, @"\b(?:usare|utilizzare|chiamare|impiegare|eseguire)\s+(?:" + what + ")?" + name, say, o);
            t = Regex.Replace(t, what + name, "questo", o);
            if (p[0].Contains("_")) t = Regex.Replace(t, name, say, o); // gli altri sono anche parole normali
        }
        return t;
    }

    // I codici servono all'AI, non a chi legge
    string NoCodes(string t)
    {
        t = NoTools(t);
        t = Regex.Replace(t, @"\s*\((?:file\s+)?[`*]*f\d+[`*]*(?:,\s*[`*]*f\d+[`*]*)*\)", "");
        return Regex.Replace(t, @"(?<![\w.#])f\d+(?!\w)", delegate(Match m) { string p; lock (ids) return ids.TryGetValue(m.Value, out p) ? System.IO.Path.GetFileName(p) : m.Value; });
    }
    // "1.250,50 €" scritto come testo diventa un numero, cosi' Excel lo somma
    static object Amount(object v)
    {
        var m = Regex.Match(v as string ?? "", @"^\s*(?:€\s*)?(-?\d{1,3}(?:\.\d{3})+|-?\d+),(\d{2})\s*(?:€|euro|eur)?\s*$", RegexOptions.IgnoreCase); decimal d;
        return m.Success && decimal.TryParse(m.Groups[1].Value.Replace(".", "") + "." + m.Groups[2].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : Lang.En ? Dollars(v) : v;
    }

    static object Dollars(object v) { decimal d; var m = Regex.Match(v as string ?? "", @"^\s*[$£€]?\s*(-?\d{1,3}(?:,\d{3})+|-?\d+)(\.\d{1,2})?\s*[$£€]?\s*$"); return m.Success && decimal.TryParse(m.Groups[1].Value.Replace(",", "") + m.Groups[2].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : v; }

    // Cio' che ha prodotto la richiesta in corso, da mostrare sotto la risposta
    class Work { public List<string> Show = new List<string>(); public Action Undo; public Func<UIElement> Card; public string Doing, Ask, Born, Past; public string Pick; public bool Small, Refused, Saw, Led; public int Renamed, Commands, Searches, Opened, Made, Moved, Read; public string Warn; }
    Work work;

    Kit MakeKit(Work w)
    {
        var k = new Kit(); var one = new string[0];
        k.Tools.Add(Tool("cerca_file", "Cerca un file su questo PC quando l'utente lo descrive e non sa dove sia. Guarda i nomi e, per PDF, documenti e foto, anche il testo scritto dentro. Metti molte alternative e sinonimi: basta che ne corrisponda una. Se non trova nulla riprova con parole o date più larghe.", one,
            "nome", List_("Parole che potrebbero stare nel nome del file o della cartella, in alternativa tra loro"), "contiene", List_("Parole che potrebbero essere scritte dentro il file, in alternativa tra loro"), "tipo", O("type", "string", "enum", Kinds, "description", "Tipo di file"), "dal", Str_("Data più vecchia, AAAA-MM-GG"), "al", Str_("Data più recente, AAAA-MM-GG")));
        k.Tools.Add(Tool("mostra_file", "Mostra all'utente i file giusti: compaiono sotto la risposta e nel ripiano, pronti da aprire o trascinare. Usalo sempre dopo aver trovato quello che cercava, con i più probabili (al massimo 4; se sono foto fino a 12).", new[] { "file" }, "file", List_("Codici dei file")));
        k.Tools.Add(Tool("ripiano", "Elenca i file che l'utente ha messo nel ripiano. Usalo quando dice 'questi file', 'queste foto', 'quello che c'è nel ripiano'.", one));
        k.Tools.Add(Tool("leggi_file", "Legge il contenuto di file: testo dei documenti, pagine scansionate e foto. Al massimo 12 per volta.", new[] { "file" }, "file", List_("Codici dei file")));
        k.Tools.Add(Tool("rinomina", "Dà nomi nuovi a file o cartelle. I nomi li scegli tu, in base alla richiesta e al contenuto. L'utente li vede e conferma prima che cambi qualcosa, quindi non chiedergli nulla prima.", new[] { "cambi" }, "cambi", O("type", "array", "items", O("type", "object", "properties", O("file", Str_("Codice del file"), "nome", Str_("Nome nuovo, senza estensione")), "required", new[] { "file", "nome" }))));
        k.Tools.Add(Tool("crea_cartella", "Crea una cartella nuova.", new[] { "nome" }, "nome", Str_("Nome della cartella, già quello definitivo"), "dove", Str_("desktop, download, documenti, immagini, video, musica, oppure il codice di una cartella. Se l'utente non lo dice: desktop")));
        k.Tools.Add(Tool("sposta", "Mette dei file dentro una cartella che esiste già.", new[] { "file", "cartella" }, "file", List_("Codici dei file"), "cartella", Str_("Codice della cartella, oppure desktop, download, documenti…")));
        k.Tools.Add(Tool("copia", "Come sposta, ma lascia gli originali dove sono.", new[] { "file", "cartella" }, "file", List_("Codici dei file"), "cartella", Str_("Codice della cartella, oppure desktop, download, documenti…")));
        k.Tools.Add(Tool("crea_testo", "Crea un file di testo semplice con ciò che scrivi tu.", new[] { "nome", "testo" }, "nome", Str_("Nome del file"), "testo", Str_("Contenuto")));
        k.Tools.Add(Tool("alleggerisci", "Crea copie più leggere di foto. Indica uno solo dei due limiti, o nessuno per una riduzione normale.", new[] { "file" }, "file", List_("Codici delle foto"), "mb_in_tutto", Num_("Peso massimo di tutte insieme, in MB"), "mb_ciascuna", Num_("Peso massimo di ognuna, in MB")));
        k.Tools.Add(Tool("unisci_pdf", "Unisce foto e PDF, nell'ordine dato, in un solo PDF.", new[] { "file", "nome" }, "file", List_("Codici dei file, nell'ordine"), "nome", Str_("Nome del PDF")));
        k.Tools.Add(Tool("crea_pdf", "Crea un PDF ordinato con un testo scritto da te: riassunti, relazioni, elenchi.", new[] { "nome", "testo" }, "nome", Str_("Nome del PDF"), "testo", Str_("Testo completo in Markdown: # titoli, elenchi, **grassetto**, tabelle con |"), "foto", List_("Codici di foto da aggiungere in fondo, facoltativo")));
        k.Tools.Add(Tool("crea_tabella", "Crea una tabella Excel (.xlsx). I numeri vanno scritti come numeri, senza simbolo di valuta.", new[] { "nome", "colonne", "righe" }, "nome", Str_("Nome del file"), "colonne", List_("Intestazioni"), "righe", O("type", "array", "items", O("type", "array", "items", O("type", new[] { "string", "number", "null" })), "description", "Righe: una lista di valori per ognuna")));
        k.Tools.Add(Tool("apri", "Apre subito un'app, una cartella, un file, un sito o una pagina delle impostazioni di Windows.", new[] { "cosa" }, "cosa", Str_("Nome come l'ha detto l'utente, per esempio spotify, download, youtube, bluetooth, oppure il codice di un file"), "tipo", O("type", "string", "enum", new[] { "qualsiasi", "app", "cartella", "file", "sito" }, "description", "Solo se l'utente lo dice")));
        k.Tools.Add(Tool("cerca_web", "Apre nel browser una ricerca su Google, YouTube, Maps o Immagini. Solo se l'utente chiede di cercare o aprire: per le normali domande rispondi tu. Tu non vedi i risultati.", new[] { "testo" }, "testo", Str_("Cosa cercare"), "dove", O("type", "string", "enum", new[] { "google", "youtube", "maps", "immagini" })));
        k.Tools.Add(Tool("meteo", "Meteo vero di una città: adesso, un giorno o la settimana. All'utente compare una scheda disegnata.", one, "citta", Str_("Nome della città, solo se l'utente l'ha detta. Altrimenti lascia vuoto: si usa l'ultima"), "quando", O("type", "string", "enum", new[] { "adesso", "domani", "dopodomani", "settimana" })));
        k.Tools.Add(Tool("schermo", "Guarda, fotografa o registra lo schermo, oppure prende un colore. Con guarda lo vedi tu: usalo ogni volta che l'utente vuole un aiuto, un consiglio o una spiegazione su ciò che ha davanti.", new[] { "azione" }, "azione", O("type", "string", "enum", new[] { "guarda", "screenshot", "screenshot_finestra", "screenshot_area", "registra_schermo", "ferma_registrazione", "colore" }, "description", "guarda: lo vedi tu e poi rispondi. screenshot: lo salva per l'utente, tutto lo schermo; con area sceglie lui")));
        k.Tools.Add(Tool("guida", "Accompagna l'utente passo passo nel programma che ha davanti: una goccia va fino al pulsante da premere. Usalo SEMPRE, al posto di una spiegazione scritta, quando chiede dove cliccare, dove si trova un'opzione, come si fa qualcosa nell'app, nel sito o nella finestra che sta usando, o ti chiede di mostrarglielo.", new[] { "obiettivo" }, "obiettivo", Str_("Cosa vuole ottenere, con le sue parole")));
        k.Tools.Add(Tool("comando", "Timer, musica, volume, microfono e blocco del PC.", new[] { "azione" }, "azione", O("type", "string", "enum", new[] { "timer", "ferma_timer", "pausa_musica", "riprendi_musica", "brano_successivo", "microfono_muto", "microfono_attivo", "volume", "alza_volume", "abbassa_volume", "blocca_pc" }), "minuti", Num_("Durata, solo per il timer"), "nome", Str_("A cosa serve il timer, solo se l'utente l'ha detto"), "valore", Num_("Volume da 0 a 100, solo per volume")));
        CardTools(k);
        k.False = delegate(string t)
        {
            // Voleva sapere come si fa e lei gli dice di farlo a mano: glielo si mostra
            if (!w.Led && w.Opened + w.Commands + w.Made + w.Moved + w.Show.Count == 0 && w.Card == null && AskHow(w.Ask) && ByHand.IsMatch(t) && AppThere) { Lead(w, w.Ask, t); return Lang.T("!Ti guido io.", "!I'll guide you."); }
            if (w.Saw) return null; // ha guardato lo schermo e sta rispondendo su quello
            var did_ = Instead(w, t); if (did_ != null) return "!" + did_;
            // Richiesta a piu' passi lasciata a meta': i file devono essere davvero finiti nella cartella
            if (w.Moved == 0 && !w.Refused && Regex.IsMatch(w.Ask ?? "", @"\bcartella\b|\bfolder\b", RegexOptions.IgnoreCase) && Regex.IsMatch(w.Ask ?? "", @"\b(mett\w*|spost\w*|copi\w*|infil\w*|put|move|copy)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(t, @"\bripiano è vuoto|trascin|shelf is empty|\bdrag", RegexOptions.IgnoreCase))
            {
                var seen_ = w.Searches == 0 && w.Show.Count == 0 && Regex.IsMatch(w.Ask, @"^\W*(mi\s+)?(puoi\s+)?(trov|cerc|prendi (la|il|lo|l'|i|le|gli)\b)|" + Lang.Please + @"(find|search|look for|take the)\b", RegexOptions.IgnoreCase) ? " Il file l'ho cercato io: " + Myself(w) : "";
                return "ancora finito: i file non sono ancora in quella cartella. Non fare domande e non leggere i file. " + (w.Born != null ? "La cartella c'è già: " + IdOf(w.Born) + "." : "Usa crea_cartella con il nome che ti ha detto.") + " Poi sposta (o copia) con i codici dei file" + (found != null && w.Searches > 0 ? ", probabilmente " + IdOf(found) : "") + ", e completa il resto." + seen_;
            }
            if (w.Opened > 0 || w.Saw || w.Card != null) return null; // l'ha fatto e si vede
            var card_ = Undrawn(w.Ask, t); if (card_ != null) return card_; if (t.IndexOf("```", StringComparison.Ordinal) >= 0) return null; // dentro un codice "rinominato" e' solo un messaggio del programma
            // Una domanda vuole una risposta, anche approssimata: rimandare a una ricerca non lo e'
            if (w.Searches == 0 && w.Show.Count == 0 && !OnWeb(w.Ask) && t.Length < 500 && Regex.IsMatch(w.Ask ?? "", @"^\W*(quant\w+|chi|cosa|che|quale|quali|quando|dove si trova|perch|come mai|how (much|many|old|long|far|tall)|who|what|which|when|where is|why)\b", RegexOptions.IgnoreCase) && Regex.IsMatch(t, @"\b(fare una ricerca|consiglio di (cercare|consultare|verificare)|cercare (online|su google|sul web)|che (lo |la )?cerchi|do a search|recommend (searching|checking)|search (online|on google|the web)|look it up|me to search)\b", RegexOptions.IgnoreCase)) return "ancora risposto. Dai adesso la risposta che conosci, anche approssimata: una cifra, una fascia o un nome, e in poche parole di' che potrebbe non essere aggiornata. Non rimandare a una ricerca e non parlare di questo controllo";
            if (w.Searches == 0 && w.Show.Count == 0 && !OnWeb(w.Ask) && Regex.IsMatch(t, @"\?|cerca_file|ho bisogno|mi serv|specific|dovrei|potrei|sapere|\bneed\b|could|would", RegexOptions.IgnoreCase) && Regex.IsMatch(w.Ask ?? "", @"^\W*(mi\s+)?(puoi\s+)?(trov|cerc|dov'?\s*(è|e'|sono|ho))|" + Lang.Please + @"(find|look for|where('s| is| are| did i))\b", RegexOptions.IgnoreCase)) return "ancora cercato. L'ho fatto io con le sue parole: " + Myself(w) + "\nSe tra questi c'è quello giusto chiama mostra_file e dillo in una frase, senza fare domande";
            if (w.Warn != null && w.Show.Count == 0) return "creato nessun file";
            if (w.Refused || Regex.IsMatch(t, @"\bnon\b|\b(not|no|unable)\b|n['’]t\b", RegexOptions.IgnoreCase)) return null;
            if (w.Renamed == 0 && Regex.IsMatch(t, @"\brinominat[oiae]\b|\brenamed\b", RegexOptions.IgnoreCase)) return "rinominato nessun file";
            if (w.Moved == 0 && Regex.IsMatch(t, @"\b(spostat|copiat)[oaie]\b|\b(moved|copied)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(w.Ask ?? "", @"screenshot|schermo|traduc|scriv|screen|translat|writ", RegexOptions.IgnoreCase)) return "spostato né copiato nessun file";
            if (w.Show.Count == 0 && Regex.IsMatch(t, @"\b(ho|hai|è stat[oa]|sono stat[ei])\b[^.]{0,40}\b(creat|unit|salvat|alleggerit|generat)[oiae]\b|\b(i('ve| have)?|has been|have been|was|were)\b[^.]{0,40}\b(created|merged|saved|generated|combined)\b", RegexOptions.IgnoreCase)) return "creato nessun file";
            if (w.Commands == 0 && Regex.IsMatch(t, @"\btimer\b[^.]{0,40}\b(avviat|impostat|attivat|partit)[oa]\b|\b(avviat|impostat|attivat)o\b[^.]{0,20}\btimer\b|\btimer\b[^.]{0,40}\b(started|set|running)\b|\b(started|set)\b[^.]{0,20}\btimer\b", RegexOptions.IgnoreCase)) return "avviato nessun timer";
            // Cose che non sa fare affatto. In un testo che le hai chiesto di scrivere "ho inviato" e' normale: li' non si guarda
            if (w.Opened + w.Commands + w.Made + w.Moved == 0 && t.Length < 400 && !Regex.IsMatch(w.Ask ?? "", @"\b(scriv|traduc|riassum|corregg|prepar|spieg|rispond|writ|translat|summar|fix|expla|repl)", RegexOptions.IgnoreCase) && Regex.IsMatch(t, @"\b(ho|è stat[oa]|sono stat[ei])\b[^.]{0,40}\b(inviat|mandat|spedit|eliminat|cancellat|prenotat|ordinat|comprat|acquistat|apert|spent|installat|disinstallat|abbassat|alzat)[oaie]\b|\bho\b[^.]{0,40}\bcalendario\b|\b(i('ve| have)?|has been|have been|was|were)\b[^.]{0,40}\b(sent|deleted|booked|ordered|bought|purchased|opened|installed|uninstalled|lowered|raised)\b", RegexOptions.IgnoreCase)) return "fatto questo";
            return null;
        };
        k.Run = async delegate(string name, Args a, CancellationToken stop)
        {
            try
            {
                switch (name)
                {
                    case "cerca_file": w.Searches++; Say(w, Lang.T("Cerco tra i tuoi file…", "Searching your files…")); return await Task.Run(delegate { return Find(a, stop); });
                    case "mostra_file": return Shown(w, Files_(a, "file"), "Mostrati. Ora dì in una frase cosa hai trovato.");
                    case "ripiano": return Shelf_();
                    case "crea_cartella": return MakeDir(w, Text_(a, "nome"), Text_(a, "dove"));
                    case "sposta": return await Carry(w, a, false, stop);
                    case "copia": return await Carry(w, a, true, stop);
                    case "crea_testo": return WriteText(w, Text_(a, "nome"), Text_(a, "testo"));
                    case "leggi_file": return await ReadAll(w, Files_(a, "file"), stop);
                    case "rinomina": return await Rename(w, a, stop);
                    case "alleggerisci": return await Lighten(w, Files_(a, "file"), Num(a, "mb_in_tutto"), Num(a, "mb_ciascuna"), stop);
                    case "unisci_pdf": return await Join(w, Files_(a, "file"), Text_(a, "nome"), stop);
                    case "crea_pdf": return await Write(w, a, stop);
                    case "crea_tabella": return Table(w, a);
                    case "comando": var cmd = (Esito)Dispatcher.Invoke(new Func<Esito>(delegate { return Command(Text_(a, "azione"), Num(a, "minuti"), Num(a, "valore")); })); w.Commands++; if (Text_(a, "azione") == "timer") { Timed(w, Text_(a, "nome")); cmd.Text += Seen__; } return cmd;
                    case "apri": return await Task.Run(delegate { return OpenThing(w, Text_(a, "cosa"), Text_(a, "tipo"), stop); });
                    case "cerca_web": return Web(w, Text_(a, "testo"), Text_(a, "dove"));
                    case "meteo": return await Weather(w, Text_(a, "citta"), Text_(a, "quando"), stop);
                    case "guida": return Lead(w, Text_(a, "obiettivo"));
                    case "schermo": return await Screen(w, Text_(a, "azione"));
                    default: return await RunCard(w, name, a, stop) ?? new Esito { Text = "Strumento inesistente: " + name, Bad = true };
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (AiError e) { return new Esito { Text = e.Message, Bad = true }; }
            catch (Exception e) { return new Esito { Text = "Non riuscito: " + e.Message, Bad = true }; }
        };
        return k;
    }
    void Say(Work w, string t) { Dispatcher.BeginInvoke(new Action(delegate { if (work != w) return; w.Doing = t; slowAnswer = false; ChatGhost(); })); }
    static string Quanti(int n, string one, string many) { return n == 1 ? one : n + " " + many; }

    // ---------- Trovare ----------

    static string Row_(string id, string p, DateTime d, long size) { return id + " | " + System.IO.Path.GetFileName(p) + " | in " + System.IO.Path.GetDirectoryName(p) + " | " + d.ToString("yyyy-MM-dd") + (size >= 0 ? " | " + (size / 1048576.0).ToString("0.##", CultureInfo.InvariantCulture) + " MB" : ""); }

    // Le si chiede di trovare e lei fa domande: Droplet cerca da solo, con le parole della richiesta e il mese se c'e'
    static readonly HashSet<string> Empty_ = new HashSet<string>("trova trovami trovare cerca cercami cercare dove dov sono mi il lo la i gli le un uno una di del dello della dei degli delle da dal dalla in nel nella nei nelle con per su sul sulla che ho avevo puoi mio mia miei mie file documento documenti quel quello quella questo questa ultimo ultima scorso scorsa anno mese favore e find search look for where is are did put the a an of from in on with my that which i had have can you please file document last this year month get me".Split(' '));
    static readonly string[] Months = { "gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre" };
    static int MonthAt(string s) { int i = Array.IndexOf(Months, s); return i >= 0 ? i : Array.IndexOf(Lang.Months, s); }
    string Myself(Work w)
    {
        w.Searches++; Say(w, Lang.T("Cerco tra i tuoi file…", "Searching your files…")); var a = O(); var words = new List<object>();
        foreach (var x in Regex.Split(Plain(Regex.Replace(w.Ask, @"(\s+e|,|\s+poi)\s+(poi\s+)?(mett|spost|copi|crea|rinomin|apri|infil|fa).*$|(,|\s+and|\s+then)\s+(then\s+)?(put|move|copy|create|rename|open).*$", "", RegexOptions.IgnoreCase)), @"[^\w]+"))
        {
            int m = MonthAt(x);
            if (m >= 0) { var now = DateTime.Today; var d = new DateTime(m + 1 > now.Month ? now.Year - 1 : now.Year, m + 1, 1); a["dal"] = d.ToString("yyyy-MM-dd"); a["al"] = d.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd"); }
            else if (x.Length > 2 && !Empty_.Contains(x)) words.Add(x);
        }
        if (words.Count == 0 && !a.ContainsKey("dal")) return "ma non ci sono parole da cercare."; if (words.Count > 0) { a["nome"] = words.ToArray(); a["contiene"] = words.ToArray(); }
        return Find(a, CancellationToken.None).Text;
    }

    // Una frase vale piena se c'e' tutta, in parte se ci sono solo alcune delle sue parole ("bolletta luce")
    static double Hit_(string t, string x, out int at)
    {
        at = t.IndexOf(x, StringComparison.Ordinal); if (at >= 0) return 1; var p = Array.FindAll(x.Split(' '), delegate(string w) { return w.Length > 3 && !Empty_.Contains(w); }); if (p.Length == 0) return 0; if (p.Length < 2 && p[0] == x) return 0;
        int n = 0; foreach (var w in p) { int i = t.IndexOf(w, StringComparison.Ordinal); if (i < 0) continue; n++; if (at < 0) at = i; } return .7 * n / p.Length;
    }

    Esito Find(Args a, CancellationToken stop)
    {
        var r = Search_(a, stop); if (r != null) return r;
        // Niente nei nomi: le stesse parole si cercano anche dentro i file
        if (Words_(a, "nome").Length > 0 && Words_(a, "contiene").Length == 0) { a = new Dictionary<string, object>(a); a["contiene"] = a["nome"]; r = Search_(a, stop); if (r != null) return r; }
        // Niente in quel periodo: le date ricordate a memoria sono spesso sbagliate, si guarda anche fuori
        if (Text_(a, "dal").Length + Text_(a, "al").Length > 0)
        {
            var b = new Dictionary<string, object>(a); b.Remove("dal"); b.Remove("al"); if (Words_(b, "nome").Length + Words_(b, "contiene").Length > 0) r = Search_(b, stop);
            if (r != null) { r.Text = "In quel periodo nessuno, ma in altre date sì (dillo all'utente). " + r.Text; return r; }
        }
        return new Esito { Text = "Nessun file trovato. Riprova una volta con parole singole e più generiche, oppure un altro tipo; se non basta dillo all'utente." };
    }
    Esito Search_(Args a, CancellationToken stop)
    {
        var names = Words_(a, "nome"); var inside = Words_(a, "contiene"); DateTime from, to; var inv = CultureInfo.InvariantCulture;
        if (!DateTime.TryParse(Text_(a, "dal"), inv, DateTimeStyles.None, out from)) from = DateTime.MinValue;
        if (!DateTime.TryParse(Text_(a, "al"), inv, DateTimeStyles.None, out to)) to = DateTime.MaxValue; else to = to.Date.AddDays(1);
        int kind = Math.Max(0, Array.IndexOf(Kinds, Text_(a, "tipo"))); var ext = KindExt[kind] == null ? null : new HashSet<string>(KindExt[kind], StringComparer.OrdinalIgnoreCase);
        if (names.Length == 0 && inside.Length == 0 && ext == null && from == DateTime.MinValue) throw new AiError("Troppo generico: indica almeno una parola, un tipo o una data");
        index.Refresh(20); for (int i = 0; i < 100 && !index.Ready; i++) { stop.ThrowIfCancellationRequested(); Thread.Sleep(100); }
        var all = index.Pick(ext, from, to); var score = new Dictionary<string, double>(); var why = new Dictionary<string, string>();
        foreach (var h in all)
        {
            double s = 0; var n = Plain(h.Name); var d = Plain(h.Where);
            int z; foreach (var x in names) { double q = Hit_(n, x, out z); if (q > 0) s += q * (3 + Math.Min(2, x.Length / 5.0)); else if (d.Contains(x)) s += 1; }
            foreach (var x in inside) if (x.Length > 3 && n.Contains(x)) s += 2;
            if (s > 0 || names.Length == 0 && inside.Length == 0) score[h.Path] = s;
        }
        bool photo = kind == 2;
        if (inside.Length > 0)
        {
            var clock = Stopwatch.StartNew(); var some = all.FindAll(delegate(Hit h) { return !h.Cloud && (photo ? Lettore.Photos.Contains(System.IO.Path.GetExtension(h.Name)) : Lettore.Can(h.Name)); }); if (some.Count > (photo ? 80 : 600)) some = some.GetRange(0, photo ? 80 : 600);
            Parallel.ForEach(some, new ParallelOptions { MaxDegreeOfParallelism = 4 }, delegate(Hit h)
            {
                if (clock.ElapsedMilliseconds > 9000 || stop.IsCancellationRequested) return;
                var raw = photo ? Seen_(h.Path) : Lettore.Text(h.Path, 40000); var t = Plain(raw); double s = 0; int at = -1;
                foreach (var x in inside) { int i; double q = Hit_(t, x, out i); if (q <= 0) continue; s += 2.5 * q; if (at < 0) at = i; }
                if (s == 0) return;
                lock (score) { double had; score.TryGetValue(h.Path, out had); score[h.Path] = had + s; int b = Math.Max(0, Math.Min(at, raw.Length) - 50); why[h.Path] = Regex.Replace(raw.Substring(b, Math.Min(130, raw.Length - b)), @"\s+", " "); }
            });
            stop.ThrowIfCancellationRequested();
        }
        var best = all.FindAll(delegate(Hit h) { return score.ContainsKey(h.Path); }); // gia' dal piu' recente: a parita' di punti resta cosi'
        var order = new List<KeyValuePair<double, Hit>>(); for (int i = 0; i < best.Count; i++) order.Add(new KeyValuePair<double, Hit>(score[best[i].Path] - i * 1e-6, best[i])); order.Sort(delegate(KeyValuePair<double, Hit> x, KeyValuePair<double, Hit> y) { return y.Key.CompareTo(x.Key); });
        if (order.Count == 0) return null; found = order[0].Value.Path;
        var o = new StringBuilder("Trovati " + order.Count + ". I più probabili:\n");
        for (int i = 0; i < Math.Min(12, order.Count); i++) { var p = order[i].Value.Path; long size = -1; try { size = new FileInfo(p).Length; } catch { } o.AppendLine(Row_(IdOf(p), p, order[i].Value.Changed, size) + (why.ContainsKey(p) ? " | dentro: “" + why[p] + "”" : "")); }
        return new Esito { Text = o.ToString() };
    }
    static string Seen_(string path) { try { return ReadText(Small(path, 1600)).Result; } catch { return ""; } }
    static BitmapSource Small(string path, int max)
    {
        var f = Load(path).Result.Img; double k = Math.Min(1, (double)max / Math.Max(f.PixelWidth, f.PixelHeight)); if (k >= 1) return f;
        var w = new WriteableBitmap(new TransformedBitmap(f, new ScaleTransform(k, k))); w.Freeze(); return w;
    }

    Esito Shown(Work w, List<string> l, string said)
    {
        lock (w) foreach (var p in l) if (!w.Show.Contains(p)) w.Show.Add(p);
        Dispatcher.Invoke(new Action(delegate { foreach (var p in l) if (File.Exists(p)) AddVisitor(p); }));
        return new Esito { Text = said };
    }
    Esito Shelf_()
    {
        var l = (List<string>)Dispatcher.Invoke(new Func<List<string>>(delegate { return files.FindAll(File.Exists); }));
        if (l.Count == 0) return new Esito { Text = "Il ripiano è vuoto: chiedi all'utente di trascinarci i file." };
        var o = new StringBuilder(); foreach (var p in l) { var i = new FileInfo(p); o.AppendLine(Row_(IdOf(p), p, i.LastWriteTime, i.Length)); } return new Esito { Text = o.ToString() };
    }

    // ---------- Leggere ----------

    async Task<Esito> ReadAll(Work w, List<string> l, CancellationToken stop)
    {
        if (l.Count > 12) throw new AiError("Troppi: al massimo 12 per volta"); lock (born) w.Read = Math.Max(w.Read, l.FindAll(delegate(string p) { return !born.Contains(p); }).Count); Say(w, l.Count == 1 ? Lang.T("Leggo ", "Reading ") + System.IO.Path.GetFileName(l[0]) + "…" : Lang.T("Leggo ", "Reading ") + l.Count + Lang.T(" file…", " files…"));
        var o = new StringBuilder(); var pics = new List<Shot_>(); var raw = new List<KeyValuePair<string, BitmapSource>>(); int room = w.Small ? 12000 / l.Count : Math.Max(4000, 60000 / l.Count); // sul PC i modelli hanno poca memoria
        foreach (var p in l)
        {
            stop.ThrowIfCancellationRequested(); var name = IdOf(p) + " " + System.IO.Path.GetFileName(p); var ext = System.IO.Path.GetExtension(p);
            if (Lettore.Photos.Contains(ext)) { var b = Small(p, 1568); raw.Add(new KeyValuePair<string, BitmapSource>(name, b)); o.AppendLine("=== " + name + ": è l'immagine " + raw.Count); continue; }
            var t = Lettore.Can(p) ? Lettore.Text(p, room) : "";
            if (t.Length < 40 && ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) // scansione: si guardano le pagine
            {
                var pages = await Lettore.Pages(p, 4, 130); if (pages.Count == 0) { o.AppendLine("=== " + name + ": non leggibile"); continue; }
                o.AppendLine("=== " + name + ": scansione, immagini da " + (raw.Count + 1) + " a " + (raw.Count + pages.Count)); foreach (var g in pages) raw.Add(new KeyValuePair<string, BitmapSource>(name, g.Key)); continue;
            }
            o.AppendLine("=== " + name + (t.Length == 0 ? ": non leggibile" : t.Length >= room ? " (solo l'inizio)" : "")); if (t.Length > 0) o.AppendLine(t);
        }
        if (raw.Count > 12) { o.AppendLine("Vedi solo le prime 12 immagini su " + raw.Count + "."); raw = raw.GetRange(0, 12); }
        foreach (var r in raw) pics.Add(Shot_.Of(r.Value));
        if (w.Ask != null) o.Append("\n[Fine dei file. Ora completa la richiesta dell'utente: «" + w.Ask + "»]"); // i modelli piccoli, letti i documenti, perdono il filo
        Func<Task<string>> words = async delegate { var s = new StringBuilder("Testo letto dalle immagini:\n"); for (int i = 0; i < raw.Count; i++) s.AppendLine("--- immagine " + (i + 1) + ", " + raw[i].Key + "\n" + await ReadText(raw[i].Value)); return s.ToString(); };
        // I modelli piccoli leggono male dalle foto: hanno anche il testo gia' pronto
        if (w.Small && pics.Count > 0) o.Insert(0, await words() + "\n");
        return new Esito { Text = o.ToString(), Pics = pics.Count > 0 ? pics : null, Read = words };
    }

    // ---------- Rinominare: si chiede, e si puo' annullare ----------

    class Plan_ { public List<string[]> Moves; public string Verb, Ask; public TaskCompletionSource<bool> Answer = new TaskCompletionSource<bool>(); }
    Plan_ plan;

    async Task<Esito> Rename(Work w, Args a, CancellationToken stop)
    {
        var moves = new List<string[]>(); var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var list = a.ContainsKey("cambi") ? a["cambi"] as object[] : null; if (list == null || list.Length == 0) throw new AiError("Mancano i cambi");
        foreach (var o in list)
        {
            var c = o as Args; if (c == null) throw new AiError("Ogni cambio vuole file e nome"); var from = Files_(O("file", new object[] { Text_(c, "file") }), "file")[0]; var ext = Directory.Exists(from) ? "" : System.IO.Path.GetExtension(from);
            var name = Clean_(Text_(c, "nome")); if (ext.Length > 0 && name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - ext.Length).Trim(); if (name.Length == 0) throw new AiError("Nome vuoto per " + System.IO.Path.GetFileName(from));
            var to = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(from), name + ext); if (to == from) continue; // gia' cosi'
            for (int i = 2; taken.Contains(to) || There(to) && !to.Equals(from, StringComparison.OrdinalIgnoreCase); i++) to = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(from), name + " (" + i + ")" + ext);
            if (moves.Exists(delegate(string[] m) { return m[0] == from; })) continue; taken.Add(to); moves.Add(new[] { from, to });
        }
        if (moves.Count == 0) return new Esito { Text = "I nomi sono già così." };
        var same = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var asked = new HashSet<string>(Plain(w.Ask ?? "").Split(' ', ',', '.', '"'));
        foreach (var o in list) if (!same.Add(Text_((Args)o, "nome")) || list.Length > 1 && Array.TrueForAll(Plain(Text_((Args)o, "nome")).Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries), asked.Contains)) throw new AiError("\"" + Text_((Args)o, "nome") + "\" non è un nome vero per questo file. Richiama rinomina mettendo per ognuno i dati scritti nel suo documento, oppure numerali");
        if (!await Agree(w, moves, Lang.T("Rinomina", "Rename"), Lang.T("Li rinomino così?", "Rename them like this?"), stop)) return new Esito { Text = "L'utente ha detto di no: non è cambiato nulla. Non riproporlo." };
        var done = new List<string[]>(); int lost = 0; foreach (var m in moves) if (Move_(m[0], m[1])) done.Add(m); else lost++; w.Renamed += done.Count;
        if (done.Count > 0) Before(w, delegate { for (int i = done.Count - 1; i >= 0; i--) Move_(done[i][1], done[i][0]); });
        return Shown(w, done.ConvertAll(delegate(string[] m) { return m[1]; }), "Rinominati " + done.Count + (lost > 0 ? ". " + lost + " non riusciti: sono aperti in un altro programma" : "") + ".");
    }
    static string Clean_(string n) { foreach (var c in System.IO.Path.GetInvalidFileNameChars()) n = n.Replace(c, c == ':' || c == '/' || c == '\\' ? '-' : ' '); n = Regex.Replace(n, @"\s+", " ").Trim(' ', '.'); if (Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)$", RegexOptions.IgnoreCase)) n += "_"; return n.Length > 120 ? n.Substring(0, 120).Trim() : n; }
    // Ripiano e codici seguono il file
    bool Move_(string from, string to)
    {
        lock (made) made.Add(to);
        try { if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to); } catch { return false; }
        lock (ids) foreach (var k in new List<string>(ids.Keys)) if (ids[k] == from) { ids[k] = to; if (work != null && work.Born == from) work.Born = to; } else if (ids[k].StartsWith(from + "\\", StringComparison.OrdinalIgnoreCase)) ids[k] = to + ids[k].Substring(from.Length); // era dentro la cartella rinominata
        Dispatcher.Invoke(new Action(delegate { for (int j = 0; j < files.Count; j++) if (files[j].StartsWith(from + "\\", StringComparison.OrdinalIgnoreCase)) { var was = files[j]; files[j] = to + was.Substring(from.Length); DateTime v; if (visiting.TryGetValue(was, out v)) { visiting.Remove(was); visiting[files[j]] = v; } }
            int i = files.IndexOf(from); if (i < 0) { RefreshShelf(); return; } files[i] = to; DateTime t; if (visiting.TryGetValue(from, out t)) { visiting.Remove(from); visiting[to] = t; } RefreshShelf(); }));
        return true;
    }

    // ---------- Creare ----------

    static string Home_ { get { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Droplet"); } }
    // Accanto agli originali se ce ne sono, altrimenti in Documenti\Droplet. Mai sopra un file che c'e' gia'
    string Save_(string near, string name, string ext, byte[] data)
    {
        name = Clean_(name); if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - ext.Length); if (name.Length == 0) name = Lang.T("Documento", "Document");
        var dir = near != null ? System.IO.Path.GetDirectoryName(near) : testDir != null ? testDir : Home_;
        for (int round = 0; ; round++)
        {
            Directory.CreateDirectory(dir); var to = System.IO.Path.Combine(dir, name + ext); for (int i = 2; File.Exists(to); i++) to = System.IO.Path.Combine(dir, name + " (" + i + ")" + ext);
            lock (made) made.Add(to);
            lock (born) born.Add(to);
            try { using (var f = new FileStream(to, FileMode.CreateNew)) f.Write(data, 0, data.Length); return to; }
            catch (UnauthorizedAccessException) { if (round > 0 || near == null) throw; dir = Home_; }
        }
    }
    static string Mb(long n) { return (n / 1048576.0).ToString(n < 1048576 ? "0.00" : "0.0", CultureInfo.InvariantCulture) + " MB"; }

    async Task<Esito> Lighten(Work w, List<string> l, double total, double each, CancellationToken stop)
    {
        l = l.FindAll(delegate(string p) { return Lettore.Photos.Contains(System.IO.Path.GetExtension(p)); }); if (l.Count == 0) throw new AiError("Funziona solo con le foto");
        Say(w, Quanti(l.Count, Lang.T("Alleggerisco la foto…", "Shrinking the photo…"), Lang.T("foto da alleggerire…", "photos to shrink…"))); double limit = (each > 0 ? each : total > 0 ? total / l.Count : 0) * 1048576 * .98; var o = new StringBuilder(); var made_ = new List<string>(); long before = 0, after = 0;
        foreach (var p in l)
        {
            stop.ThrowIfCancellationRequested(); long was = new FileInfo(p).Length; before += was;
            if (limit > 0 && was <= limit) { after += was; made_.Add(p); o.AppendLine(IdOf(p) + " va già bene: " + Mb(was)); continue; }
            var f = await Load(p); byte[] best = null; double full = Math.Max(f.Img.PixelWidth, f.Img.PixelHeight);
            foreach (double side in limit > 0 ? new[] { 4000.0, 3000, 2400, 1920, 1600, 1280, 1024, 800, 640 } : new[] { 1920.0 })
            {
                if (side > full * 1.3 && side != 640 && limit > 0) continue; double k = Math.Min(1, side / full); BitmapSource b = k < 1 ? new TransformedBitmap(f.Img, new ScaleTransform(k, k)) : f.Img;
                foreach (int q in limit > 0 ? new[] { 88, 76, 64 } : new[] { 82 }) { best = f.Jpeg(b, q); if (limit <= 0 || best.Length <= limit) break; }
                if (limit <= 0 || best.Length <= limit) break;
            }
            if (best.Length >= was) { after += was; made_.Add(p); o.AppendLine(IdOf(p) + " era già leggera: " + Mb(was)); continue; }
            var to = Save_(p, System.IO.Path.GetFileNameWithoutExtension(p) + " leggera", ".jpg", best); after += best.Length; made_.Add(to); o.AppendLine(IdOf(to) + " " + System.IO.Path.GetFileName(to) + ": da " + Mb(was) + " a " + Mb(best.Length));
        }
        o.Append("In tutto da " + Mb(before) + " a " + Mb(after) + "." + (limit > 0 && after > limit * l.Count * 1.03 ? " Il limite richiesto NON è stato raggiunto." : "")); return Shown(w, made_, o.ToString());
    }

    async Task<Esito> Join(Work w, List<string> l, string name, CancellationToken stop)
    {
        Say(w, Lang.T("Preparo il PDF…", "Building the PDF…")); var c = new Carta(); bool pdf = false;
        foreach (var p in l)
        {
            stop.ThrowIfCancellationRequested(); var e = System.IO.Path.GetExtension(p);
            if (e.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) { pdf = true; int had = c.Count; foreach (var g in await Lettore.Pages(p, 200, 200)) c.AddImage(g.Key, g.Value); if (c.Count == had) throw new AiError("Non riesco ad aprire " + System.IO.Path.GetFileName(p)); }
            else if (Lettore.Photos.Contains(e)) c.AddPhoto((await Load(p)).Img);
            else throw new AiError("Posso unire solo foto e PDF, non " + System.IO.Path.GetFileName(p));
        }
        var to = Save_(l[0], name, ".pdf", c.Save()); return Shown(w, new List<string> { to }, "Creato " + IdOf(to) + " " + System.IO.Path.GetFileName(to) + ", " + c.Count + " pagine." + (pdf ? Lang.T(" Avvisa l'utente che nelle pagine prese dai PDF il testo non è più selezionabile.", " Warn the user that text on pages taken from PDFs can no longer be selected.") : ""));
    }
    async Task<Esito> Write(Work w, Args a, CancellationToken stop)
    {
        Say(w, Lang.T("Scrivo il PDF…", "Writing the PDF…")); var text = Text_(a, "testo"); if (text.Length == 0) throw new AiError("Manca il testo"); var pics = a.ContainsKey("foto") && a["foto"] is object[] && ((object[])a["foto"]).Length > 0 ? Files_(a, "foto") : new List<string>(); var imgs = new List<BitmapSource>(); foreach (var p in pics) imgs.Add((await Load(p)).Img);
        var made_ = await Task.Run(delegate { var c = new Carta(); c.AddText(text); foreach (var i in imgs) c.AddPhoto(i); return new KeyValuePair<int, byte[]>(c.Count, c.Save()); }); stop.ThrowIfCancellationRequested();
        var to = Save_(null, Text_(a, "nome"), ".pdf", made_.Value); return Shown(w, new List<string> { to }, "Creato " + IdOf(to) + " " + System.IO.Path.GetFileName(to) + ", " + made_.Key + " pagine, in " + System.IO.Path.GetDirectoryName(to) + ".");
    }
    Esito Table(Work w, Args a)
    {
        Say(w, Lang.T("Preparo la tabella…", "Building the table…")); var head = a.ContainsKey("colonne") ? a["colonne"] as object[] : null; var rows = a.ContainsKey("righe") ? a["righe"] as object[] : null; if (head == null || rows == null || head.Length == 0) throw new AiError(Lang.T("Servono colonne e righe", "Columns and rows are needed")); if (head.Length > 100) throw new AiError("Troppe colonne");
        var l = new List<object[]>(); foreach (var r in rows) { var x = r as object[]; if (x == null) throw new AiError("Ogni riga deve essere una lista di valori"); l.Add(Array.ConvertAll(x, Amount)); }
        // Meno righe dei file letti: quasi sempre ne ha dimenticato qualcuno. Si rifa' una volta, poi lo si dice
        if (w.Read > 1 && l.Count < w.Read)
        {
            var short_ = Lang.T("Attenzione: ho letto ", "Careful: I read ") + w.Read + Lang.T(" file ma la tabella ha ", " files but the table has ") + (l.Count == 1 ? Lang.T("una riga sola", "only one row") : l.Count + Lang.T(" righe", " rows")) + Lang.T(". Controllala.", ". Check it."); if (w.Warn == null) { w.Warn = short_; throw new AiError("Hai letto " + w.Read + " file ma hai messo solo " + l.Count + " righe. Richiama crea_tabella con una riga per ogni file letto, foto comprese. Se le righe sono giuste così, richiamala uguale"); }
            w.Warn = short_;
        }
        else w.Warn = null;
        var to = Save_(null, Text_(a, "nome"), ".xlsx", Carta.Sheet(Array.ConvertAll(head, delegate(object x) { return Convert.ToString(x); }), l)); return Shown(w, new List<string> { to }, "Creata " + IdOf(to) + " " + System.IO.Path.GetFileName(to) + " con " + l.Count + " righe, in " + System.IO.Path.GetDirectoryName(to) + ".");
    }

    Esito Command(string what, double minutes, double value)
    {
        switch (what)
        {
            case "timer": if (minutes <= 0 || minutes > 1440) throw new AiError("Quanti minuti?"); StartTimer(TimeSpan.FromMinutes(minutes)); return new Esito { Text = "Timer avviato: " + minutes + " minuti." };
            case "ferma_timer": if (!timerActive) return new Esito { Text = "Non c'era nessun timer." }; StopTimer(); return new Esito { Text = "Timer fermato." };
            case "microfono_muto": case "microfono_attivo":
                bool mute = what == "microfono_muto"; if (testDir == null) { if (Audio.GetMute(Audio.Input) == null) throw new AiError("Non c'è un microfono"); Audio.MuteMics(mute); mutedByUs = mute; } micMuted = mute; RefreshCompact(); return new Esito { Text = mute ? "Microfono muto." : "Microfono attivo." };
            case "pausa_musica": case "riprendi_musica": case "brano_successivo":
                if (session == null) throw new AiError("Nessuna app sta suonando"); if (testDir == null) Ignore(what == "pausa_musica" ? session.TryPauseAsync() : what == "riprendi_musica" ? session.TryPlayAsync() : session.TrySkipNextAsync()); return new Esito { Text = "Fatto." };
            case "volume": case "alza_volume": case "abbassa_volume":
                float now = testDir != null ? .5f : Audio.GetVolume(), v = (float)Math.Max(0, Math.Min(1, what == "volume" ? value / 100 : now + (what == "alza_volume" ? .15 : -.15))); if (testDir != null) Loud = v; else { Audio.SetVolume(v); ShowHud(v); } return new Esito { Text = "Volume al " + Math.Round(v * 100) + "%." };
            case "blocca_pc": if (testDir == null) LockWorkStation(); return new Esito { Text = "PC bloccato." };
            default: throw new AiError("Comando sconosciuto");
        }
    }
}
