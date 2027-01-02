// I mattoni per le richieste a piu' passi: creare cartelle, spostare, copiare, scrivere un file. Tutto si puo' annullare, niente si cancella.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Args = System.Collections.Generic.IDictionary<string, object>;

partial class NotchWindow
{
    static bool There(string p) { return File.Exists(p) || Directory.Exists(p); }
    string testHome; // nelle prove Desktop, Download e Documenti sono cartelle finte

    // Una cartella si indica con il suo codice o con un nome che tutti conoscono. Le altre si cercano per nome
    string Dir_(string what)
    {
        what = what.Trim(' ', '"', '“', '”', '`'); string p; lock (ids) if (ids.TryGetValue(what, out p)) { if (Directory.Exists(p)) return p; if (File.Exists(p)) return Path.GetDirectoryName(p); }
        p = Known_(Plain(what)); if (p != null && !p.Contains(":\\")) p = null;
        if (p != null) { if (testHome != null) { p = Path.Combine(testHome, Path.GetFileName(p)); Directory.CreateDirectory(p); } return p; }
        foreach (var k in new List<string>(ids.Values)) if (Directory.Exists(k) && Plain(Path.GetFileName(k)) == Plain(what)) return k; // appena creata, chiamata per nome
        var f = index.Search(Plain(what), 12, null).Find(delegate(Hit h) { return h.Folder && Plain(h.Name) == Plain(what) && Directory.Exists(h.Path); }); if (f != null) return f.Path;
        throw new AiError("Non conosco la cartella \"" + what + "\". Usa desktop, download, documenti, immagini, video o musica, oppure creala con crea_cartella");
    }
    static string Free(string dir, string name, string ext) { var to = Path.Combine(dir, name + ext); for (int i = 2; There(to); i++) to = Path.Combine(dir, name + " (" + i + ")" + ext); return to; }
    void Before(Work w, Action back) { lock (w) { var was = w.Undo; w.Undo = delegate { back(); if (was != null) was(); }; } } // si annulla dall'ultimo passo al primo

    Esito MakeDir(Work w, string name, string where)
    {
        var parent = Dir_(where.Length > 0 ? where : "desktop"); name = Clean_(name); if (name.Length == 0) throw new AiError("Come si chiama la cartella?");
        var to = Path.Combine(parent, name); if (Directory.Exists(to)) { w.Made++; w.Born = to; Shown(w, new List<string> { to }, ""); return new Esito { Text = "C'era già: " + IdOf(to) + " " + name + ". Usala." }; }
        Directory.CreateDirectory(to); w.Made++; w.Born = to; Before(w, delegate { string now = to; lock (ids) { } try { if (Directory.Exists(now) && Directory.GetFileSystemEntries(now).Length == 0) Directory.Delete(now); } catch { } });
        return Shown(w, new List<string> { to }, "Creata la cartella " + IdOf(to) + " " + name + " in " + Path.GetFileName(parent) + ". Se la richiesta non è finita, continua con il passo successivo.");
    }

    // Ha invertito i passi: vuole mettere i file in una cartella che hai nominato ma che non c'e' ancora. La si crea dove hai detto
    string DirOrNew(Work w, string what)
    {
        try { return Dir_(what); }
        catch (AiError)
        {
            var name = Path.GetFileName(what.Replace('/', '\\').TrimEnd('\\')); if (name.Length < 2 || Regex.IsMatch(name, @"^f\d+$") || !Plain(w.Ask ?? "").Contains(Plain(name))) throw;
            var where = "desktop"; foreach (var k in new[] { "documenti", "documents", "download", "immagini", "pictures", "video", "musica", "music", "desktop" }) if (Mentions(w.Ask, k) && !Plain(name).Contains(k)) where = k; MakeDir(w, name, where); return w.Born;
        }
    }

    // Hai chiesto una cartella apposta e lei punta a quella che la contiene: i file vanno in quella nuova, e se l'ha saltata la si crea
    string Aimed(Work w, string dir)
    {
        if (w.Born != null && Directory.Exists(w.Born) && Path.GetDirectoryName(w.Born).Equals(dir, StringComparison.OrdinalIgnoreCase)) return w.Born;
        if (w.Made > 0) return dir;
        var m = Regex.Match(w.Ask ?? "", @"\b(?:in|crea\w*|fai|fammi)\s+(?:una\s+)?(?:nuova\s+)?cartella\s+(?:nuova\s+)?(?:chiamata\s+|di nome\s+|con (?:il )?nome\s+)?[""“']?([\w][\w '’\-]{0,50}?)[""”']?(?=\s+(?:nei|nel|nella|nelle|sul|sulla|in|e|poi|con)\b|\s*[,.;:]|\s*$)", RegexOptions.IgnoreCase); if (!m.Success) m = Regex.Match(w.Ask ?? "", @"\b(?:in|create|make)\s+(?:an?\s+|the\s+)?(?:new\s+)?folder\s+(?:called\s+|named\s+)?[""“']?([\w][\w '’\-]{0,50}?)[""”']?(?=\s+(?:on|in|and|then|with)\b|\s*[,.;:]|\s*$)", RegexOptions.IgnoreCase);
        if (!m.Success || Empty_.Contains(Plain(m.Groups[1].Value)) || Regex.IsMatch(m.Groups[1].Value, @"^(sul|sulla|nel|nei|nella|in|che|con|dove|on|that|with|where)\b", RegexOptions.IgnoreCase) || Plain(Path.GetFileName(dir)) == Plain(m.Groups[1].Value)) return dir;
        MakeDir(w, m.Groups[1].Value, IdOf(dir)); return w.Born ?? dir;
    }

    async Task<Esito> Carry(Work w, Args a, bool copy, CancellationToken stop)
    {
        var l = Files_(a, "file"); var dir = Aimed(w, DirOrNew(w, Text_(a, "cartella"))); l.RemoveAll(delegate(string p) { return Path.GetDirectoryName(p).Equals(dir, StringComparison.OrdinalIgnoreCase); }); if (l.Count == 0) return new Esito { Text = "Sono già in quella cartella." };
        foreach (var p in l) if (Directory.Exists(p) && (dir + "\\").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)) throw new AiError("Una cartella non può entrare in sé stessa");
        var moves = l.ConvertAll(delegate(string p) { return new[] { p, "" }; }); var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in moves) { var ext = Directory.Exists(m[0]) ? "" : Path.GetExtension(m[0]); var name = ext.Length > 0 ? Path.GetFileNameWithoutExtension(m[0]) : Path.GetFileName(m[0]); var to = Free(dir, name, ext); for (int i = 2; !taken.Add(to); i++) to = Free(dir, name + " (" + i + ")", ext); m[1] = to; }
        // Pochi file e l'hai chiesto tu: si fa, e c'e' Annulla. Tanti insieme: prima si vede l'elenco
        if (!copy && moves.Count > 5 && !await Agree(w, moves, Lang.T("Sposta", "Move"), Lang.T("Li sposto in ", "Move them to ") + Path.GetFileName(dir) + "?", stop)) return new Esito { Text = "L'utente ha detto di no: non è cambiato nulla. Non riproporlo." };
        Say(w, copy ? Lang.T("Copio…", "Copying…") : Lang.T("Sposto…", "Moving…")); var done = new List<string[]>(); int lost = 0;
        foreach (var m in moves)
        {
            stop.ThrowIfCancellationRequested();
            if (!copy) { if (Move_(m[0], m[1])) done.Add(m); else lost++; continue; }
            try { if (Directory.Exists(m[0])) throw new AiError("Posso copiare solo file, non cartelle intere"); lock (made) made.Add(m[1]); File.Copy(m[0], m[1]); done.Add(m); } catch (AiError) { throw; } catch { lost++; }
        }
        w.Moved += done.Count; if (done.Count > 0) Before(w, delegate { for (int i = done.Count - 1; i >= 0; i--) if (copy) { try { File.Delete(done[i][1]); } catch { } } else Move_(done[i][1], done[i][0]); });
        return Shown(w, new List<string> { dir }, (copy ? "Copiati " : "Spostati ") + done.Count + " in " + Path.GetFileName(dir) + " (" + string.Join(", ", done.ConvertAll(delegate(string[] m) { return IdOf(m[1]) + " " + Path.GetFileName(m[1]); }).ToArray()) + ")." + (lost > 0 ? " " + lost + " non riusciti: forse sono aperti in un altro programma." : "") + " Se la richiesta non è finita, continua.");
    }

    Esito WriteText(Work w, string name, string text)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant(); if (ext != ".txt" && ext != ".md" && ext != ".csv") ext = ".txt"; else name = name.Substring(0, name.Length - ext.Length);
        var to = Save_(null, name, ext, new UTF8Encoding(true).GetBytes(text.Replace("\r\n", "\n").Replace("\n", "\r\n"))); return Shown(w, new List<string> { to }, "Creato " + IdOf(to) + " " + Path.GetFileName(to) + ".");
    }

    // L'elenco da confermare, uguale per rinominare e spostare
    async Task<bool> Agree(Work w, List<string[]> moves, string verb, string ask, CancellationToken stop)
    {
        var mine = new Plan_ { Moves = moves, Verb = verb, Ask = ask }; Dispatcher.Invoke(new Action(delegate { if (work == w) ShowPlan(mine); else mine.Answer.TrySetResult(false); }));
        using (stop.Register(delegate { mine.Answer.TrySetCanceled(); }))
        {
            bool yes; try { yes = await mine.Answer.Task; } finally { Dispatcher.BeginInvoke(new Action(delegate { if (plan == mine) ShowPlan(null); })); }
            if (!yes) w.Refused = true; return yes;
        }
    }
}
