// Prove della lingua (--test <cartella> 29, con DROPLET_LINGUA=en): comandi in inglese e nessuna scritta italiana rimasta.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Point = System.Windows.Point;

partial class NotchWindow
{
    static readonly Regex Italian_ = new Regex(@"\b(il|lo|gli|della?|dei|delle|nel(la)?|con|per|che|non|un|una|sono|questo|questa|qui|cosa|come|dove|più|già|scegli|apri|copia|chiudi|annulla|cerca|testo|schermo|impostazioni|appunti|ripiano|cattura|musica|notti|avvisi|spento|acceso|subito|clicca|clic|trascina|togli|riprova|ore|giorni|minuti|oggi|ieri|domani)\b|[àèìòù]", RegexOptions.IgnoreCase);
    static void Said_(DependencyObject o, List<string> l)
    {
        var t = o as TextBlock; if (t != null && t.Text.Length > 0) l.Add(t.Text); var f = o as FrameworkElement; if (f != null && f.ToolTip is string) l.Add((string)f.ToolTip);
        int n = o is Visual ? VisualTreeHelper.GetChildrenCount(o) : 0; for (int i = 0; i < n; i++) Said_(VisualTreeHelper.GetChild(o, i), l);
    }
    void AllEnglish(string where, Visual of = null) { host.UpdateLayout(); var l = new List<string>(); Said_(of ?? host, l); var bad = new List<string>(); foreach (var s in l) if (Italian_.IsMatch(s) && !s.StartsWith("Lingua") && !bad.Contains(s)) bad.Add(s); Check(where + ": tutto in inglese" + (bad.Count > 0 ? " -> " + string.Join(" | ", bad.ToArray()) : ""), bad.Count == 0); }

    async Task TestLanguage()
    {
        var far = new Point(0, 270); cursor = delegate { return far; }; var at = new DateTime(2027, 1, 1, 17, 0, 0); TimeSpan t; string n, w_;
        foreach (var x in new[] { "timer 10|10|", "timer 10 pasta|10|Pasta", "10 min pasta|10|Pasta", "timer for 5 minutes|5|", "set a timer for 5 minutes|5|", "set a timer for 20 minutes for the laundry|20|Laundry", "an hour and a half|90|", "1h 20 laundry|80|Laundry", "half an hour|30|", "2 hours study|120|Study", "90 seconds|1.5|", "at 6:30 pm call Luke|90|Call Luke", "at 18:30 call Luke|90|Call Luke", "alarm at 7:15 am|855|", "wake me up at 7 am|840|", "remind me in 20 minutes to check the oven|20|Check the oven", "remind me to call Mom in 10 minutes|10|Call Mom", "timer 10 pasta|10|Pasta", "timer di 5 minuti per il tè|5|Tè", "alle 18:30 chiamare Luca|90|Chiamare Luca" })
        { var p = x.Split('|'); bool ok = TimerAsk(p[0], at, out t, out n, out w_); Check("timer: " + p[0] + " = " + (ok ? t.TotalMinutes + " " + n : "no"), ok && Math.Abs(t.TotalMinutes - double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)) < .01 && (n ?? "") == p[2]); }
        foreach (var x in new[] { "invoice 2024", "report for anna", "10 photos", "at home" }) Check("non e' un timer: " + x, !TimerAsk(x, at, out t, out n, out w_));
        foreach (var x in new[] { "what's 15% of 80|12", "12 times 4|48", "1,250.50 + 10|1,260.5", "100 divided by 8|12.5", "how much is 7 plus 5|12", "$20 + $5|$", "10 miles in km|16.09", "how many cups in 2 liters|8.45", "convert 100 fahrenheit to celsius|37.78", "how many feet are in a mile|5,280", "50 kg to pounds|110.23", "3 days in hours|72" })
        { var p = x.Split('|'); var w = new Work { Ask = p[0] }; string r = null; try { r = DrawInstead(w, p[0]); } catch (Exception e) { r = e.Message; } Check("conto: " + p[0] + " = " + r, r != null && r.Contains(p[1]) && w.Card != null); }
        foreach (var x in new[] { "how many days until Christmas", "how long until august 15", "how many days are left until easter", "how long till friday" }) { var w = new Work { Ask = x }; var r = DrawInstead(w, x); Check("date: " + x + " = " + r, r == "Here's how long is left."); }
        { var w = new Work { Ask = "make a chart: January 120, February 90 and March 150" }; var r = DrawInstead(w, w.Ask); Check("grafico: " + r, r != null && r.Contains("March")); }
        Check("spazio: " + DrawInstead(new Work(), "how much space do I have left"), drew == "spazio_disco");
        foreach (var q in new[] { "where do I click to track a package?", "show me how to book", "I can't find the exit button", "guide me: I want to change the theme", "how do I pay on this site?" }) Check("guida: " + q, Guides.IsMatch(q)); foreach (var q in new[] { "show me the August photos", "where is Paris?", "how are you?", "find the bill" }) Check("non guida: " + q, !Guides.IsMatch(q));
        foreach (var q in new[] { "show me", "ok show me", "where?" }) Check("mostramelo: " + q, ShowIt.IsMatch(q)); Check("come si fa", AskHow("how do I change the language?") && AskHow("where can I find the receipts?") && !AskHow("how do I move photos from my phone?") && !AskHow("how much is a Rolex?"));
        Check("giorni del meteo", WhichDay("will it rain tomorrow", "", at.Date) == 1 && WhichDay("weather this week", "", at.Date) == -2 && WhichDay("weather on Sunday", "", at.Date) == 2 && WhichDay("che tempo fa domenica", "", at.Date) == 2);
        string gone = null; launch = delegate(string f, string a) { gone = f + " " + a; };
        foreach (var x in new[] { "open youtube|youtube", "please open the downloads folder|ownload", "open settings|ms-settings", "go to bluetooth settings|bluetooth", "search the web for best mechanical keyboard|google.com/search" }) { var p = x.Split('|'); gone = null; var w = new Work { Ask = p[0] }; var r = Instead(w, "I can do that"); Check("apre: " + p[0] + " = " + gone, gone != null && gone.ToLower().Contains(p[1])); }

        // Ogni pagina: una foto e nessuna parola italiana
        cursor = delegate { return new Point(360, 5); }; SetOpen(true); foreach (var p in Pages) { if (p == "Search") continue; SelectPage(p); if (p == "Controls") { second.Stop(); DrawControls(.62f, false, "Headphones", true); } await Task.Delay(420); Shot("l-" + p); AllEnglish("pagina " + p); }
        OpenSettings(0); await Task.Delay(900); for (int i = 0; i < GroupNames.Length; i++) { ShowSettings(i); await Task.Delay(120); foreach (var x in settings) if (x.Spread != null && x.Row != null) x.Spread(); await Task.Delay(300); AllEnglish("impostazioni " + i, panel.Face); } CloseSettings(); await Task.Delay(900); SetOpen(true);
        ShowAll(true); await Task.Delay(500); Shot("l-sezioni"); AllEnglish("tutte le sezioni"); ShowAll(false);
        title = "Song"; artist = "Artist"; playing = true; RefreshMusic(); StartTimer(TimeSpan.FromMinutes(5)); SelectPage("Timer"); await Task.Delay(500); Shot("l-timer"); AllEnglish("timer"); TogglePause(); await Task.Delay(300); AllEnglish("timer in pausa"); timerPaused = false; timerEnd = DateTime.Now; await Task.Delay(900); Shot("l-scaduto"); AllEnglish("tempo scaduto"); StopTimer(); title = null; playing = false; RefreshMusic();
        SetOpen(false); cursor = delegate { return far; }; await Task.Delay(700); micInUse = micMuted = true; RefreshCompact(); await Task.Delay(500); Shot("l-muto"); AllEnglish("muto"); micMuted = false; RefreshCompact();
        StartSearch(); await Task.Delay(700); Shot("l-cerca", 420); AllEnglish("cerca"); StopSearch(false); await Task.Delay(600);
        service = null; RefreshAi(); StartChat(); await Task.Delay(900); Shot("l-scelta", 420); AllEnglish("scelta dell'AI"); EnterKey(true); await Task.Delay(700); Shot("l-chiave", 420); AllEnglish("chiave"); StopChat(false); await Task.Delay(700);
        Service.Get("claude").Url = "http://127.0.0.1:9"; ai.SetKey("claude", "finta"); service = Service.Get("claude"); model = "claude-opus-5-6"; RefreshAi(); StartChat(); await Task.Delay(700); Shot("l-chat", 420); AllEnglish("chat"); AskAi("hello"); await Until(delegate { return asking == null; }, 9000); await Task.Delay(700); Shot("l-errore", 420); AllEnglish("errore"); StopChat(false); await Task.Delay(700);
        StartEdit("hi marco i cant make it tomorow", IntPtr.Zero, false); await Task.Delay(800); Shot("l-testo", 420); AllEnglish("testo"); Languages(true); await Task.Delay(500); Shot("l-lingue", 420); AllEnglish("lingue"); StopChat(false); await Task.Delay(700);
        for (int i = 0; i < 6; i++) { OpenTour(i); await Task.Delay(1500); Shot("l-giro" + i, 420); AllEnglish("presentazione " + i); } CloseTour(); await Task.Delay(700);
        TellNews(true); await Task.Delay(900); Shot("l-novita", 420); AllEnglish("novita"); CloseOffer(); await Task.Delay(400);
        foreach (var make in new Func<UIElement>[] { delegate { return DateCard(at.AddDays(40), at, "Easter"); }, delegate { return ClockCard("Tokyo", at.AddHours(8), at); }, delegate { return TimerCard("Pasta"); } }) { var l = new List<string>(); var g = new Grid { Width = 420 }; g.Children.Add(make()); g.Measure(new Size(420, 300)); g.Arrange(new Rect(0, 0, 420, 300)); g.UpdateLayout(); Said_(g, l); Check("scheda: " + string.Join(" | ", l.ToArray()), !l.Exists(delegate(string s) { return Italian_.IsMatch(s); })); }
    }
}
