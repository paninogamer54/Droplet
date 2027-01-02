// Cio' che si fa scrivendo in Cerca, senza aprire altro: "timer 10 pasta", "alle 18:30 chiamare Luca", e un pezzo di testo copiato prima.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;

partial class NotchWindow
{
    // ---------- Timer ----------

    const string TimerStart = @"^(?<cmd>timer|sveglia|svegliami|ricordami|avvisami|conto alla rovescia)?\s*(?:di |da |per |tra |fra )?\s*";
    const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex TimerHalf = new Regex(TimerStart + @"(?:mezz'?\s?ora|mezza ora)\b(?<rest>.*)$", Loose);
    static readonly Regex TimerHours = new Regex(TimerStart + @"(?<h>\d{1,2}|un'?|una)\s*(?:h|ore|ora)\b(?:\s*(?:e\s*)?(?:(?<m>\d{1,2})\s*(?:m|min|minuti|minuto)?\b|(?<half>mezza|mezzo)\b))?(?<rest>.*)$", Loose);
    static readonly Regex TimerShort = new Regex(TimerStart + @"(?<n>\d{1,4}(?:[.,]\d)?)\s*(?<u>secondi|secondo|sec|s|minuti|minuto|min|m)?(?![\w.:,])(?<rest>.*)$", Loose);
    static readonly Regex TimerClock = new Regex(@"^(?<cmd>timer|sveglia|svegliami|ricordami|avvisami)?\s*(?<at>alle|all'|per le)?\s*(?<h>[01]?\d|2[0-3])[:.](?<m>[0-5]\d)(?![\w.:])(?<rest>.*)$", Loose);

    // Serve un segno chiaro che si parla di tempo: "timer", "min", "alle". Un numero da solo resta il nome di un file
    static bool TimerAsk(string q, DateTime now, out TimeSpan time, out string name, out string when)
    {
        time = TimeSpan.Zero; name = null; when = null; q = Lang.Timer(q) ?? q; q = Regex.Replace(q.Trim(), @"\s+", " ").Replace('’', '\''); Match m; bool cmd;
        if ((m = TimerClock.Match(q)).Success && (m.Groups["cmd"].Success || m.Groups["at"].Success))
        {
            var at = now.Date.AddHours(int.Parse(m.Groups["h"].Value)).AddMinutes(int.Parse(m.Groups["m"].Value)); bool later = at <= now; if (later) at = at.AddDays(1);
            time = at - now; when = (later ? Lang.T("Domani alle ", "Tomorrow at ") : Lang.T("Alle ", "At ")) + at.ToString("H:mm");
        }
        else if ((m = TimerHalf.Match(q)).Success) time = TimeSpan.FromMinutes(30);
        else if ((m = TimerHours.Match(q)).Success)
        {
            int h; if (!int.TryParse(m.Groups["h"].Value, out h)) h = 1; double min = m.Groups["half"].Success ? 30 : m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value) : 0; time = TimeSpan.FromMinutes(h * 60 + min);
        }
        else if ((m = TimerShort.Match(q)).Success)
        {
            var u = m.Groups["u"].Value.ToLowerInvariant(); cmd = m.Groups["cmd"].Success; if (!cmd && u.Length < 3) return false; // "5 m" puo' essere qualsiasi cosa
            double n = double.Parse(m.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture); time = u.StartsWith("s") ? TimeSpan.FromSeconds(n) : TimeSpan.FromMinutes(n);
        }
        else return false;
        if (time < TimeSpan.FromSeconds(1) || time > TimeSpan.FromHours(24)) return false;
        name = Regex.Replace(m.Groups["rest"].Value.Trim(' ', ',', ':', '-'), @"^(?:per (?:il |la |lo |l'|i |le )?|di |che |to |for (?:the |my )?|about )", "", Loose).Trim(); if (name.Length > 40) name = name.Substring(0, 40).Trim(); name = name.Length == 0 ? null : char.ToUpper(name[0]) + name.Substring(1);
        return true;
    }
    static string Spoken(TimeSpan t)
    {
        int h = (int)t.TotalHours, m = t.Minutes, s = t.Seconds; var l = new List<string>();
        if (h > 0) l.Add(h == 1 ? Lang.T("1 ora", "1 hour") : h + Lang.T(" ore", " hours")); if (m > 0) l.Add(m == 1 ? Lang.T("1 minuto", "1 minute") : m + Lang.T(" minuti", " minutes")); if (s > 0 && h == 0) l.Add(s == 1 ? Lang.T("1 secondo", "1 second") : s + Lang.T(" secondi", " seconds")); return string.Join(Lang.T(" e ", " and "), l.ToArray());
    }

    string timerName; // "Pasta": si legge mentre va e quando suona

    // ---------- Appunti ----------

    static string OneLine(string s) { return Regex.Replace(s.Trim(), @"\s+", " "); }
    // Il pezzo intorno alla parola cercata: un testo lungo altrimenti mostrerebbe sempre e solo l'inizio
    static string Around(string line, string word)
    {
        int at = CultureInfo.InvariantCulture.CompareInfo.IndexOf(line, word, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace); if (at < 34) return line.Length > 90 ? line.Substring(0, 90) + "…" : line;
        int from = line.LastIndexOf(' ', at - 12); if (from < 0) from = at - 12; var s = line.Substring(from).Trim(); return "…" + (s.Length > 90 ? s.Substring(0, 90) + "…" : s);
    }

    List<Hit> ClipHits(string q)
    {
        var l = new List<Hit>(); if (!prefs.On("sezione.Clip")) return l; var words = Plain(q).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0 || Plain(q).Length < 3) return l;
        foreach (var c in clips)
        {
            if (c.Text == null) continue; var head = c.Text.Length > 20000 ? c.Text.Substring(0, 20000) : c.Text; var p = Plain(head); if (!Array.TrueForAll(words, delegate(string w) { return p.Contains(w); })) continue;
            var one = c; l.Add(new Hit { Name = Around(OneLine(head), q.Split(' ')[0]), Path = "droplet:copiato:" + c.Key.GetHashCode(), Where = (c.Pin ? Lang.T("Fissato", "Pinned") : Lang.T("Copiato prima", "Copied earlier")) + (prefs["appunti.clic"] == "copia" ? Lang.T(" · Invio lo copia", " · Enter copies it") : Lang.T(" · Invio lo incolla", " · Enter pastes it")), Own = Icon(c.Pin ? "PinIcon" : "ClipIcon"), Score = c.Pin ? 2 : 1, Go = delegate { GiveClip(one); } });
            if (l.Count == 2) break;
        }
        return l;
    }
    // Invio e' ancora premuto e la finestra di prima sta tornando davanti: si aspetta un attimo, poi si incolla
    async void GiveClip(Clip c) { await KeysUp(); await Task.Delay(90); UseClip(c); }

    // I risultati di Droplet in mezzo ai file: il timer chiesto sta in cima, gli appunti dopo i primi due file
    void AddQuick(List<Hit> found, string q)
    {
        foreach (var h in ClipHits(q)) { int at = h.Score > 1 ? 0 : Math.Min(2, found.Count); found.Insert(at, h); }
        TimeSpan t; string name, when; if (!TimerAsk(q, DateTime.Now, out t, out name, out when)) return;
        found.Insert(0, new Hit { Name = (when ?? "Timer " + Spoken(t)) + (name != null ? ": " + name : ""), Path = "droplet:timer:" + q, Where = timerActive ? Lang.T("Invio lo avvia al posto di quello in corso", "Enter starts it instead of the current one") : Lang.T("Invio lo avvia", "Enter starts it"), Own = Icon("TimerIcon"), Score = 200, Go = delegate
        {
            TimeSpan left; string n, w; if (!TimerAsk(q, DateTime.Now, out left, out n, out w)) return; StartTimer(left, n); Notice(null, n ?? (w ?? Spoken(left)), "TimerIcon");
        } });
    }
}
