// Le piccole abitudini che Droplet impara da sola, tutte sul PC: l'azione che scegli piu' spesso in un programma e il tipo di file che ci alleghi.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

partial class NotchWindow
{
    // Un elenco "programma=valore" in una sola riga delle impostazioni, dal piu' recente. I vecchi si dimenticano
    string Habit(string list, string app) { if (app == null) return null; foreach (var p in (prefs[list] ?? "").Split('|')) { int i = p.IndexOf('='); if (i > 0 && p.Substring(0, i).Equals(app, StringComparison.OrdinalIgnoreCase)) return p.Substring(i + 1); } return null; }
    void Habit(string list, string app, string value)
    {
        if (app == null || app.IndexOfAny(new[] { '|', '=' }) >= 0) return; var l = new List<string>((prefs[list] ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)); l.RemoveAll(delegate(string p) { return p.StartsWith(app + "=", StringComparison.OrdinalIgnoreCase); });
        if (value != null) l.Insert(0, app + "=" + value); if (l.Count > 40) l.RemoveRange(40, l.Count - 40); prefs[list] = l.Count == 0 ? null : string.Join("|", l.ToArray());
    }
    static string AppOf(IntPtr h) { if (h == IntPtr.Zero) return null; string app, id; Front.Describe(h, out app, out id); return app; }

    // ---------- AI sul testo ----------

    string passApp; bool passForeign; // passForeign: il testo non e' nella lingua di chi usa il PC
    // Due volte di fila la stessa: allora e' un'abitudine, e Invio fa quella
    int UsualJob(string app) { var h = Habit("testi.abitudini", app); int n; return h != null && h.Length == 2 && h[0] == h[1] && int.TryParse(h.Substring(1), out n) && n < Jobs.Length ? n : 0; }
    void Learned(string app, int job) { var h = Habit("testi.abitudini", app) ?? ""; Habit("testi.abitudini", app, (h.Length > 0 ? h.Substring(h.Length - 1) : "") + job); }

    static readonly string[][] Common =
    {
        new[] { "it", Lang.T("Italiano", "Italian"), "il lo la gli le di che e è un una per non con sono del della nel questo ma ho hai ha si mi ti ci anche come più alla dei" }, new[] { "en", Lang.T("Inglese", "English"), "the of and to is in that it for you with on are this be have not was we your can will from our" },
        new[] { "es", Lang.T("Spagnolo", "Spanish"), "el los las de que y es un una por no con para se del lo su al como más pero está muy" }, new[] { "fr", Lang.T("Francese", "French"), "le les des et est un une pour pas que qui dans vous nous sur avec ce cette je ne du au" },
        new[] { "de", Lang.T("Tedesco", "German"), "der die das und ist nicht ein eine ich zu mit für auf den dem von wir sie es auch im" }, new[] { "pt", Lang.T("Portoghese", "Portuguese"), "o os as de que e é um uma para não com por do da em se mais como você está" }
    };
    static string MyCode = Lang.En && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it" ? "en" : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    static string MyTongue() { foreach (var c in Common) if (c[0] == MyCode) return c[1]; return Lang.T("Italiano", "Italian"); }
    // Contando le parolette di ogni lingua. Nel dubbio non e' straniero: correggere e' l'azione di tutti i giorni
    static bool ForeignText(string t)
    {
        if (t.Length > 3000) t = t.Substring(0, 3000); int letters = 0, other = 0; foreach (var ch in t) if (char.IsLetter(ch)) { letters++; if (ch > 0x36F) other++; } if (letters < 4) return false; if (other * 2 > letters) return true;
        var words = Regex.Matches(t.ToLowerInvariant(), @"[\p{L}]+"); if (words.Count < 4) return false; int mine = 0, best = 0; bool known = false;
        foreach (var c in Common) { var set = new HashSet<string>(c[2].Split(' ')); int n = 0; foreach (Match w in words) if (set.Contains(w.Value)) n++; if (c[0] == MyCode) { mine = n; known = true; } else best = Math.Max(best, n); }
        return known && best >= 2 && best > mine * 1.6 && best * 8 >= words.Count;
    }

    // ---------- File pronto ----------

    // "2,.pdf": quante volte di fila l'hai ignorata, e che tipo di file scegli li'
    const int IgnoredMax = 3;
    int Ignored(string app) { int n; var h = Habit("file.abitudini", app); return h != null && int.TryParse(h.Split(',')[0], out n) ? n : 0; }
    string UsualKind(string app) { var h = Habit("file.abitudini", app); int i = h == null ? -1 : h.IndexOf(','); return i > 0 && i < h.Length - 1 ? h.Substring(i + 1) : null; }
    void ChoseFile(string app, string path, bool ours)
    {
        string ext = null; try { ext = Path.GetExtension(path ?? "").ToLowerInvariant(); } catch { } if (string.IsNullOrEmpty(ext) || ext.Length > 8 || ext.IndexOfAny(new[] { '"', ',', '*' }) >= 0) ext = UsualKind(app) ?? "";
        Habit("file.abitudini", app, (ours ? 0 : Math.Min(IgnoredMax, Ignored(app) + 1)) + "," + ext);
    }

    // ---------- Primo avvio ----------

    // Gli agenti interessano solo a chi programma: si accendono da soli se ci sono, altrimenti restano una voce nelle impostazioni
    static void FirstTime(Prefs p) { var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (!Directory.Exists(Path.Combine(home, ".claude")) && !Directory.Exists(Path.Combine(home, ".codex"))) p.Set("agenti", false); }
}
