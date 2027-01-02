// Quando la chat risponde con una scheda. I conti, i cambi, gli orari e le date li fa Droplet: l'AI dice solo cosa serve.
// Tabelle, passi, codice e palette si riconoscono da come e' scritta la risposta, cosi' vanno con qualsiasi modello.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Args = System.Collections.Generic.IDictionary<string, object>;

// Una misura o una valuta. Valore di base = (x + Add) * K
class Misura
{
    public string Kind, Sym, Name; public double K, Add; public string[] Said; public bool Money { get { return Kind == "soldi"; } }
    static Misura M(string kind, string sym, string name, double k, string said, double add = 0) { return new Misura { Kind = kind, Sym = Lang.Sign(sym), Name = name, K = k, Add = add, Said = (said + "|" + sym.ToLowerInvariant() + Lang.Aliases(sym)).Split('|') }; }
    public static readonly Misura[] All =
    {
        M("soldi", "€", "Euro", 0, "eur|euro"), M("soldi", "$", Lang.T("Dollari USA", "US dollars"), 0, "usd|dollaro|dollari|dollari usa|dollari americani|dollaro americano|dollars"), M("soldi", "£", Lang.T("Sterline", "British pounds"), 0, "gbp|sterlina|sterline"), M("soldi", "¥", "Yen", 0, "jpy|yen"), M("soldi", "CHF", Lang.T("Franchi svizzeri", "Swiss francs"), 0, "chf|franchi|franco|franchi svizzeri|franco svizzero"), M("soldi", "CNY", "Yuan", 0, "cny|yuan|renminbi"), M("soldi", "CAD", Lang.T("Dollari canadesi", "Canadian dollars"), 0, "cad|dollari canadesi"), M("soldi", "AUD", Lang.T("Dollari australiani", "Australian dollars"), 0, "aud|dollari australiani"), M("soldi", "SEK", Lang.T("Corone svedesi", "Swedish kronor"), 0, "sek|corone svedesi"), M("soldi", "NOK", Lang.T("Corone norvegesi", "Norwegian kroner"), 0, "nok|corone norvegesi"), M("soldi", "DKK", Lang.T("Corone danesi", "Danish kroner"), 0, "dkk|corone danesi"), M("soldi", "PLN", "Zloty", 0, "pln|zloty"), M("soldi", "TRY", Lang.T("Lire turche", "Turkish lira"), 0, "try|lire turche"), M("soldi", "INR", Lang.T("Rupie", "Rupees"), 0, "inr|rupie|rupie indiane"), M("soldi", "BRL", "Real", 0, "brl|real|reais"), M("soldi", "KRW", "Won", 0, "krw|won"), M("soldi", "MXN", Lang.T("Pesos messicani", "Mexican pesos"), 0, "mxn|pesos messicani"), M("soldi", "CZK", Lang.T("Corone ceche", "Czech koruna"), 0, "czk|corone ceche"), M("soldi", "HUF", Lang.T("Fiorini", "Forints"), 0, "huf|fiorini"), M("soldi", "RON", "Leu", 0, "ron|leu|lei"), M("soldi", "THB", "Baht", 0, "thb|baht"), M("soldi", "HKD", Lang.T("Dollari di Hong Kong", "Hong Kong dollars"), 0, "hkd|dollari di hong kong"), M("soldi", "SGD", Lang.T("Dollari di Singapore", "Singapore dollars"), 0, "sgd|dollari di singapore"), M("soldi", "NZD", Lang.T("Dollari neozelandesi", "New Zealand dollars"), 0, "nzd|dollari neozelandesi"), M("soldi", "ZAR", "Rand", 0, "zar|rand"),
        M("lungo", "km", Lang.T("Chilometri", "Kilometers"), 1000, "chilometro|chilometri"), M("lungo", "m", Lang.T("Metri", "Meters"), 1, "metro|metri"), M("lungo", "cm", Lang.T("Centimetri", "Centimeters"), .01, "centimetro|centimetri"), M("lungo", "mm", Lang.T("Millimetri", "Millimeters"), .001, "millimetro|millimetri"), M("lungo", "mi", Lang.T("Miglia", "Miles"), 1609.344, "miglio|miglia|miles"), M("lungo", "nmi", Lang.T("Miglia nautiche", "Nautical miles"), 1852, "miglia nautiche|miglio nautico"), M("lungo", "ft", Lang.T("Piedi", "Feet"), .3048, "piede|piedi|feet"), M("lungo", "in", Lang.T("Pollici", "Inches"), .0254, "pollice|pollici|inch|inches|\""), M("lungo", "yd", Lang.T("Iarde", "Yards"), .9144, "iarda|iarde"),
        M("peso", "kg", Lang.T("Chilogrammi", "Kilograms"), 1000, "chilo|chili|chilogrammo|chilogrammi"), M("peso", "g", Lang.T("Grammi", "Grams"), 1, "grammo|grammi|gr"), M("peso", "hg", Lang.T("Etti", "Hectograms"), 100, "etto|etti"), M("peso", "mg", Lang.T("Milligrammi", "Milligrams"), .001, "milligrammo|milligrammi"), M("peso", "t", Lang.T("Tonnellate", "Metric tons"), 1e6, "tonnellata|tonnellate"), M("peso", "lb", Lang.T("Libbre", "Pounds"), 453.59237, "libbra|libbre|lbs|pounds"), M("peso", "oz", Lang.T("Once", "Ounces"), 28.349523125, "oncia|once"),
        M("volume", "l", Lang.T("Litri", "Liters"), 1, "litro|litri|lt"), M("volume", "ml", Lang.T("Millilitri", "Milliliters"), .001, "millilitro|millilitri"), M("volume", "cl", Lang.T("Centilitri", "Centiliters"), .01, "centilitro|centilitri"), M("volume", "dl", Lang.T("Decilitri", "Deciliters"), .1, "decilitro|decilitri"), M("volume", "m³", Lang.T("Metri cubi", "Cubic meters"), 1000, "metro cubo|metri cubi|m3|mc"), M("volume", "gal", Lang.T("Galloni USA", "US gallons"), 3.785411784, "gallone|galloni"), M("volume", "pt", Lang.T("Pinte UK", "UK pints"), .56826125, "pinta|pinte"), M("volume", "cup", Lang.T("Tazze USA", "US cups"), .2365882365, "cups|tazza americana|tazze americane"), M("volume", "fl oz", Lang.T("Once liquide", "Fluid ounces"), .0295735295625, "once liquide|oncia liquida"),
        M("caldo", "°C", "Celsius", 1, "celsius|gradi celsius|gradi centigradi|centigradi|c|gradi c"), M("caldo", "°F", "Fahrenheit", 5 / 9.0, "fahrenheit|gradi fahrenheit|f|gradi f", -32), M("caldo", "K", "Kelvin", 1, "kelvin", -273.15),
        M("veloce", "km/h", Lang.T("Chilometri all'ora", "Kilometers per hour"), 1, "kmh|chilometri all'ora|chilometri orari|kmh"), M("veloce", "mph", Lang.T("Miglia all'ora", "Miles per hour"), 1.609344, "miglia all'ora|miglia orarie"), M("veloce", "m/s", Lang.T("Metri al secondo", "Meters per second"), 3.6, "metri al secondo"), M("veloce", "kn", Lang.T("Nodi", "Knots"), 1.852, "nodo|nodi"),
        M("area", "m²", Lang.T("Metri quadri", "Square meters"), 1, "metro quadro|metri quadri|metri quadrati|mq|m2"), M("area", "ha", Lang.T("Ettari", "Hectares"), 1e4, "ettaro|ettari"), M("area", "km²", Lang.T("Chilometri quadrati", "Square kilometers"), 1e6, "chilometri quadrati|kmq|km2"), M("area", "ac", Lang.T("Acri", "Acres"), 4046.8564224, "acro|acri"), M("area", "ft²", Lang.T("Piedi quadrati", "Square feet"), .09290304, "piedi quadrati|piedi quadri|sqft"),
        M("tempo", "s", Lang.T("Secondi", "Seconds"), 1, "secondo|secondi|sec"), M("tempo", "min", Lang.T("Minuti", "Minutes"), 60, "minuto|minuti"), M("tempo", "h", Lang.T("Ore", "Hours"), 3600, "ora|ore"), M("tempo", "giorni", Lang.T("Giorni", "Days"), 86400, "giorno|gg"), M("tempo", "settimane", Lang.T("Settimane", "Weeks"), 604800, "settimana"),
        M("energia", "kcal", Lang.T("Chilocalorie", "Kilocalories"), 4.184, "calorie|chilocalorie|cal"), M("energia", "kJ", "Kilojoule", 1, "kilojoule"), M("energia", "kWh", Lang.T("Kilowattora", "Kilowatt-hours"), 3600, "kilowattora|chilowattora"), M("forza", "kW", "Kilowatt", 1, "kilowatt|chilowatt"), M("forza", "CV", Lang.T("Cavalli", "Horsepower (metric)"), .73549875, "cavallo|cavalli"), M("pressione", "bar", "Bar", 1, "bar"), M("pressione", "psi", "Psi", .0689475729, "psi"), M("pressione", "atm", Lang.T("Atmosfere", "Atmospheres"), 1.01325, "atmosfera|atmosfere"),
        M("dati", "GB", "Gigabyte", 1000, "giga|gigabyte"), M("dati", "MB", "Megabyte", 1, "mega|megabyte"), M("dati", "TB", "Terabyte", 1e6, "tera|terabyte"), M("dati", "KB", "Kilobyte", .001, "kilobyte"),
    };
    public string Code { get { return Said[0].ToUpperInvariant(); } }
    public static Misura Of(string s) { s = (s ?? "").Trim().ToLowerInvariant().TrimEnd('.'); foreach (var m in All) if (Array.IndexOf(m.Said, s) >= 0 || m.Name.ToLowerInvariant() == s) return m; return null; }
    public static string Any { get { var l = new List<string>(); foreach (var m in All) foreach (var s in m.Said) l.Add(Regex.Escape(s)); l.Sort(delegate(string a, string b) { return b.Length - a.Length; }); return "(?:" + string.Join("|", l.ToArray()) + ")"; } }
}

// Conti: + - * / ^ ( ) e le percentuali come sulla calcolatrice (1250 + 22% = 1525)
class Conto
{
    readonly string s; int i; bool pct;
    Conto(string t) { s = t; }
    public static double Of(string t)
    {
        t = Regex.Replace(t.Replace("×", "*").Replace("·", "*").Replace("÷", "/").Replace("−", "-").Replace("–", "-").Replace("**", "^").Replace(",", "."), @"\s|€|\$|£", ""); if (t.Length == 0 || t.Length > 300) throw new AiError("Espressione vuota o troppo lunga");
        var c = new Conto(t); var v = c.Sum(0); if (c.i < t.Length) throw new AiError("Non capisco '" + t.Substring(c.i) + "' in " + t); if (double.IsNaN(v) || double.IsInfinity(v)) throw new AiError("Questo conto non ha un risultato, per esempio divide per zero"); return Math.Round(v, 10);
    }
    bool Eat(char c) { if (i < s.Length && s[i] == c) { i++; return true; } return false; }
    double Sum(int deep)
    {
        if (deep > 40) throw new AiError("Troppe parentesi"); double v = Mul(deep); bool only = pct; for (; ; )
        {
            int sign = Eat('+') ? 1 : Eat('-') ? -1 : 0; if (sign == 0) { pct = only; return v; } double b = Mul(deep); v += sign * (pct && !only ? v * b : b); only = false;
        }
    }
    double Mul(int deep) { double v = Pow(deep); for (; ; ) { bool m = Eat('*'); if (!m && !Eat('/')) return v; double b = Pow(deep); v = m ? v * b : v / b; pct = false; } }
    double Pow(int deep) { double v = One(deep); if (Eat('^')) { double b = Pow(deep); pct = false; return Math.Pow(v, b); } return v; }
    double One(int deep)
    {
        pct = false; if (Eat('-')) { var neg = -Pow(deep); return neg; } if (Eat('+')) return One(deep); double v;
        if (string.CompareOrdinal(s, i, "sqrt(", 0, 5) == 0) { i += 5; v = Math.Sqrt(Sum(deep + 1)); if (!Eat(')')) throw new AiError("Manca una parentesi"); }
        else if (Eat('(')) { v = Sum(deep + 1); if (!Eat(')')) throw new AiError("Manca una parentesi"); }
        else { int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; if (a == i || !double.TryParse(s.Substring(a, i - a), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) throw new AiError("Serve un'espressione con soli numeri, + - * / ^ e parentesi"); }
        pct = false; if (Eat('%')) { v /= 100; pct = true; } return v;
    }
}

partial class NotchWindow
{
    static readonly HttpClient web_ = new HttpClient { Timeout = TimeSpan.FromSeconds(12) }; static readonly Dictionary<string, object[]> rates = new Dictionary<string, object[]>();

    void CardTools(Kit k)
    {
        k.Tools.Add(Tool("converti", "Converte valute al cambio di oggi e misure (lunghezze, pesi, volumi, temperature, velocità, aree…). Usalo sempre: il cambio che ricordi è vecchio.", new[] { "quantita", "da", "a" }, "quantita", Num_("Quanto"), "da", Str_("Valuta o misura di partenza, per esempio USD o miglia"), "a", Str_("Valuta o misura di arrivo, per esempio EUR o km")));
        k.Tools.Add(Tool("calcola", "Fa un conto esatto e lo mostra in grande. Usalo per ogni calcolo: percentuali, IVA, sconti, divisioni, rate.", new[] { "cosa", "espressione" }, "cosa", Str_("Che cos'è il risultato, in 2-4 parole"), "espressione", Str_("Solo numeri e + - * / ^ ( ) %, col punto per i decimali e senza separatore delle migliaia. Esempio: 1250*1.22"), "unita", Str_("€, km, persone… facoltativa"), "passaggi", O("type", "array", "items", O("type", "object", "properties", O("nome", Str_("Nome"), "espressione", Str_("Conto")), "required", new[] { "nome", "espressione" }), "description", "Le voci che compongono il risultato, al massimo 5, facoltative")));
        k.Tools.Add(Tool("ora_in", "Che ore sono adesso in un'altra città.", new[] { "citta" }, "citta", Str_("Nome della città")));
        k.Tools.Add(Tool("quanto_manca", "Quanti giorni mancano a una data o a una festa.", new[] { "nome" }, "nome", Str_("Che giorno è, per esempio Pasqua o Compleanno di Luca"), "data", Str_("AAAA-MM-GG. Per le feste note lascia vuoto")));
        k.Tools.Add(Tool("spazio_disco", "Quanto spazio libero c'è sui dischi di questo PC.", new string[0]));
        k.Tools.Add(Tool("qr", "Disegna un codice QR da inquadrare con il telefono.", new[] { "testo" }, "testo", Str_("Il link o il testo esatto. Per il Wi-Fi: WIFI:T:WPA;S:nome;P:password;;"), "titolo", Str_("A cosa serve, in 2-4 parole")));
        k.Tools.Add(Tool("parola", "Usalo quando chiede cosa vuol dire o come si dice UNA parola o un modo di dire: mostra significato o traduzione, con la pronuncia da ascoltare. Non per frasi o testi.", new[] { "parola", "significato" }, "parola", Str_("La parola da spiegare; se è una traduzione, quella tradotta"), "significato", Str_("Significato o traduzione in italiano, breve"), "pronuncia", Str_("Alfabeto fonetico tra / /"), "tipo", Str_("nome, verbo, aggettivo…"), "lingua", Str_("Codice della lingua della parola: en, fr, de, es, it…"), "esempio", Str_("Una frase breve in quella lingua")));
        k.Tools.Add(Tool("grafico", "Disegna un grafico a barre con numeri che hai letto o che ti hanno dato. Mai numeri inventati.", new[] { "titolo", "nomi", "valori" }, "titolo", Str_("Titolo breve"), "nomi", List_("Nome breve di ogni barra, da 2 a 12"), "valori", O("type", "array", "items", O("type", "number"), "description", "Un numero per ogni nome, nello stesso ordine"), "unita", Str_("€, km, ore… facoltativa")));
        k.Tools.Add(Tool("scelta", "Fa scegliere all'utente con un clic. SOLO se restano 2-4 possibilità concrete, per esempio due file trovati, e non puoi decidere tu.", new[] { "domanda", "opzioni" }, "domanda", Str_("La domanda, breve"), "opzioni", O("type", "array", "items", O("type", "object", "properties", O("titolo", Str_("Nome della scelta, breve"), "dettaglio", Str_("Cosa la distingue: data, importo…")), "required", new[] { "titolo" }))));
    }
    const string Seen__ = " [L'utente vede già tutto in una scheda disegnata: non ripetere i numeri. Rispondi con UNA frase breve e utile.]";
    // null = non e' una di queste
    async Task<Esito> RunCard(Work w, string name, Args a, CancellationToken stop)
    {
        drew = name; switch (name)
        {
            case "converti": return await Convert_(w, Num(a, "quantita"), Text_(a, "da"), Text_(a, "a"), stop);
            case "calcola":
                var rows = new List<string[]>(); string unit = Text_(a, "unita"); var parts = a.ContainsKey("passaggi") ? a["passaggi"] as object[] : null; double v = Conto.Of(Text_(a, "espressione"));
                if (parts != null) foreach (var p in parts) { var d = p as Args; if (d == null || rows.Count == 5) continue; try { var e = Text_(d, "espressione"); bool count = Regex.IsMatch(Text_(d, "nome"), @"\b(numero|quantit\w*|person\w*|percentual\w*|aliquota|giorni|mesi|anni|ore|rate|pezzi|partecipant\w*|ospiti|amici|number|quantity|people|persons?|percent\w*|days|months|years|hours|installments|pieces|guests|friends)\b", RegexOptions.IgnoreCase) && Regex.IsMatch(e, @"^[\d.,\s%]+$"); // "6 persone" non sono 6 euro
                    rows.Add(new[] { Cap(Text_(d, "nome")), e.TrimEnd().EndsWith("%") && count ? e.Trim() : Fig(Conto.Of(e), count ? "" : unit) }); } catch (AiError) { } }
                if (rows.Count == 1 && rows[0][1] == Fig(v, unit)) rows.Clear(); var what = Text_(a, "cosa"); w.Card = delegate { return SumCard(Cap(what), Fig(v, unit), rows.ToArray()); }; return new Esito { Text = what + ": " + Fig(v, unit) + "." + Seen__ };
            case "ora_in": return await Clock(w, Text_(a, "citta"), stop);
            case "quanto_manca": return HowLong(w, Text_(a, "nome"), Text_(a, "data"));
            case "spazio_disco": return Space(w);
            case "qr": return Code_(w, Text_(a, "testo"), Text_(a, "titolo"));
            case "parola":
                string word = Text_(a, "parola"), means = Text_(a, "significato"), kind = Text_(a, "tipo"), sound = Text_(a, "pronuncia"), eg = Text_(a, "esempio"), lang = Text_(a, "lingua").ToLowerInvariant(); if (word.Length == 0 || word.Length > 60) throw new AiError("Solo una parola o un modo di dire: per un testo rispondi normalmente"); if (sound.Length > 0) sound = "/" + sound.Trim('/', '[', ']', ' ') + "/";
                w.Card = delegate { return WordCard(word, sound, kind, Cap(means), eg, lang); }; return new Esito { Text = "Mostrata." + Seen__ };
            case "grafico":
                var names = a.ContainsKey("nomi") ? a["nomi"] as object[] : null; var vals = a.ContainsKey("valori") ? a["valori"] as object[] : null; if (names == null || vals == null || names.Length != vals.Length || names.Length < 2 || names.Length > 12) throw new AiError("Servono da 2 a 12 nomi e altrettanti valori");
                return Bars(w, Text_(a, "titolo"), Array.ConvertAll(names, delegate(object o) { return Convert.ToString(o); }), Array.ConvertAll(vals, delegate(object o) { return Num(O("v", o), "v"); }), Text_(a, "unita"));
            case "scelta":
                var opts = new List<string[]>(); var all = a.ContainsKey("opzioni") ? a["opzioni"] as object[] : null; if (all != null) foreach (var o in all) { var d = o as Args; var t = d != null ? Text_(d, "titolo") : Convert.ToString(o); if (t.Length > 0 && opts.Count < 4) opts.Add(new[] { NoCodes(t), d != null ? NoCodes(Text_(d, "dettaglio")) : "" }); }
                if (opts.Count < 2) throw new AiError("Servono almeno due possibilità; se ce n'è una sola vai avanti con quella"); w.Pick = Text_(a, "domanda"); w.Card = delegate { return AskCard(opts.ToArray(), delegate(int i) { AskAi(opts[i][0] + (opts[i][1].Length > 0 ? " (" + opts[i][1] + ")" : "")); }); }; return new Esito { Text = "L'utente vede la domanda e i pulsanti. Fermati qui: rispondi soltanto con la domanda e aspetta la sua scelta." };
        }
        return null;
    }
    string drew = ""; // quale scheda e' uscita, per le prove
    static string Cap(string s) { return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }
    static string Fig(double v, string unit)
    {
        bool money = unit == "€" || unit == "$" || unit == "£" || unit == "¥"; var s = money && Math.Abs(v - Math.Round(v)) > .004 ? v.ToString("#,0.00", Ita) : v != 0 && Math.Abs(v) < 1 ? v.ToString("0.####", Ita) : Math.Abs(v) >= 1e15 ? v.ToString("0.###E+0", Ita) : v.ToString(money ? "#,0" : Math.Abs(v) < 10 ? "#,0.###" : "#,0.##", Ita);
        if (s == "-0" || s == "0" && v != 0) s = v.ToString("0.##E+0", Ita); return s + (string.IsNullOrEmpty(unit) ? "" : unit[0] == '°' ? unit : (unit == "%" ? "" : " ") + unit);
    }

    // ---------- Conversioni ----------

    static async Task<object[]> Rate(string from, string to, CancellationToken stop)
    {
        if (from == to) return new object[] { 1.0, DateTime.Today, DateTime.UtcNow }; object[] r; var key = from + to; lock (rates) if (rates.TryGetValue(key, out r) && (DateTime.UtcNow - (DateTime)r[2]).TotalHours < 1) return r;
        try
        {
            var a = await web_.GetAsync("https://api.frankfurter.dev/v1/latest?base=" + from + "&symbols=" + to, stop).ConfigureAwait(false); var t = await a.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (a.IsSuccessStatusCode) { var o = new JavaScriptSerializer().DeserializeObject(t); var v = Ai.At(o, "rates", to); if (v != null) { r = new object[] { Convert.ToDouble(v, CultureInfo.InvariantCulture), DateTime.Parse(Ai.Str(Ai.At(o, "date")), CultureInfo.InvariantCulture), DateTime.UtcNow }; lock (rates) rates[key] = r; return r; } }
        }
        catch (OperationCanceledException) { if (stop.IsCancellationRequested) throw; } catch (HttpRequestException) { }
        throw new AiError(Lang.T("Il cambio di oggi non arriva: controlla la connessione", "Today's exchange rate isn't coming through: check your connection"));
    }
    async Task<Esito> Convert_(Work w, double x, string from, string to, CancellationToken stop)
    {
        Misura a = Misura.Of(from), b = Misura.Of(to); if (a == null || b == null) throw new AiError("Non so convertire \"" + (a == null ? from : to) + "\""); if (a.Kind != b.Kind) throw new AiError("Non si può convertire " + a.Name + " in " + b.Name);
        double k = 1; string note; if (a.Money) { Say(w, Lang.T("Guardo il cambio…", "Checking the exchange rate…")); var r = await Rate(a.Code, b.Code, stop).ConfigureAwait(false); k = (double)r[0]; note = Lang.T("cambio del ", "rate of ") + ((DateTime)r[1]).ToString("d MMMM", Ita); } else note = "";
        Func<double, bool, double> turn = delegate(double v, bool back) { return a.Money ? back ? v / k : v * k : back ? (v + b.Add) * b.K / a.K - a.Add : (v + a.Add) * a.K / b.K - b.Add; };
        w.Card = delegate { return ConvertCard(x, a, b, turn, note); }; return new Esito { Text = Fig(x, a.Sym) + " = " + Fig(turn(x, false), b.Sym) + (note.Length > 0 ? ", " + note : "") + "." + Seen__ };
    }

    // ---------- Ore e date ----------

    async Task<Esito> Clock(Work w, string city, CancellationToken stop)
    {
        if (city.Length < 2) throw new AiError("Di quale città?"); Say(w, Lang.T("Guardo l'orologio…", "Checking the clock…")); var t = await Tempo.Of(city, stop).ConfigureAwait(false); var there = DateTime.UtcNow.AddSeconds(t.Shift); var here = DateTime.Now; w.Card = delegate { return ClockCard(t.City, there, here); };
        return new Esito { Text = "A " + t.City + " sono le " + there.ToString("HH:mm") + " di " + there.ToString("dddd d MMMM", Ita) + "." + Seen__ };
    }
    static DateTime Easter(int y) { int a = y % 19, b = y / 100, c = y % 100, h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30, l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7, m = (a + 11 * h + 22 * l) / 451, n = h + l - 7 * m + 114; return new DateTime(y, n / 31, n % 31 + 1); }
    static readonly string[] Feasts = { "vigilia di natale|24/12", "natale|25/12", "vigilia di capodanno|31/12", "san silvestro|31/12", "capodanno|1/1", "anno nuovo|1/1", "epifania|6/1", "befana|6/1", "san valentino|14/2", "festa della donna|8/3", "festa del papa|19/3", "liberazione|25/4", "primo maggio|1/5", "festa della repubblica|2/6", "ferragosto|15/8", "halloween|31/10", "ognissanti|1/11", "immacolata|8/12", "christmas eve|24/12", "christmas|25/12", "new year's eve|31/12", "new years eve|31/12", "new year's day|1/1", "new year|1/1", "epiphany|6/1", "valentine's day|14/2", "valentine|14/2", "women's day|8/3", "labour day|1/5", "all saints|1/11" };
    static string FeastOf(string name) { var n = Plain(name); if (Regex.IsMatch(n, @"\bpasquetta\b|\beaster monday\b")) return Lang.T("Pasquetta", "Easter Monday"); if (Regex.IsMatch(n, @"\bpasqua\b|\beaster\b")) return Lang.T("Pasqua", "Easter"); if (Regex.IsMatch(n, @"\bfesta della mamma\b|\bmother'?s day\b")) return Lang.T("Festa della mamma", "Mother's Day"); foreach (var f in Feasts) { var p = f.Split('|')[0]; if (Regex.IsMatch(n, @"\b" + p + @"\b")) return Cap(p); } return null; }
    static DateTime? FeastDay(string name, DateTime today)
    {
        var f = FeastOf(name); if (f == null) return null; for (int y = today.Year; ; y++)
        {
            DateTime d; if (f == Lang.T("Pasqua", "Easter")) d = Easter(y); else if (f == Lang.T("Pasquetta", "Easter Monday")) d = Easter(y).AddDays(1); else if (f == Lang.T("Festa della mamma", "Mother's Day")) { d = new DateTime(y, 5, 1); d = d.AddDays((7 - (int)d.DayOfWeek) % 7 + 7); } else { var p = Array.Find(Feasts, delegate(string x) { return x.StartsWith(f.ToLowerInvariant() + "|"); }).Split('|')[1].Split('/'); d = new DateTime(y, int.Parse(p[1]), int.Parse(p[0])); }
            if (d >= today) return d;
        }
    }
    // "15 agosto", "3 marzo 2028", "venerdi'"
    static DateTime? Day_(string s, DateTime today)
    {
        s = Plain(s); var m = Regex.Match(s, @"\b(\d{1,2}|primo)[°º]?\s+(" + string.Join("|", Months) + @")(?:\s+(\d{4}))?\b");
        if (m.Success) { int d = m.Groups[1].Value == "primo" ? 1 : int.Parse(m.Groups[1].Value), mo = Array.IndexOf(Months, m.Groups[2].Value) + 1, y = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : today.Year; for (; ; y++) { if (d < 1 || y < 1 || y > today.Year + 200) return null; if (d <= DateTime.DaysInMonth(y, mo)) { var r = new DateTime(y, mo, d); if (r >= today || m.Groups[3].Success) return r; } else if (d > 29 || mo != 2) return null; } }
        m = Regex.Match(s, @"\b(?:(?<m>" + string.Join("|", Lang.Months) + @")\s+(?<d>\d{1,2})(?:st|nd|rd|th)?|(?<d>\d{1,2})(?:st|nd|rd|th)?\s+(?:of\s+)?(?<m>" + string.Join("|", Lang.Months) + @"))(?:,?\s+(?<y>\d{4}))?\b");
        if (m.Success) { int d = int.Parse(m.Groups["d"].Value), mo = MonthAt(m.Groups["m"].Value) + 1, y = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value) : today.Year; for (int k = 0; k < 9; k++, y++) if (d > 0 && y > 0 && y < 9999 && d <= DateTime.DaysInMonth(y, mo)) { var r = new DateTime(y, mo, d); if (r >= today || m.Groups["y"].Success) return r; } return null; }
        for (int i = 1; i < 8; i++) if (DayIn(s, today.AddDays(i))) return today.AddDays(i); return null;
    }
    Esito HowLong(Work w, string name, string when)
    {
        var today = DateTime.Today; DateTime? d = FeastDay(name, today); DateTime x; if (d == null) d = Day_(w.Ask ?? "", today); if (d == null && DateTime.TryParseExact(when, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out x)) d = x;
        if (d == null) throw new AiError("Serve la data, nel formato AAAA-MM-GG"); if (d < today) throw new AiError("Il " + d.Value.ToString("d MMMM yyyy", Ita) + " è già passato: se è una ricorrenza usa il prossimo anno, altrimenti dillo"); var day = d.Value; if (name.Length == 0) name = Lang.T("Il giorno", "The day"); var title = FeastOf(name) != null && name.Length < 30 ? FeastOf(name) : Cap(name);
        w.Card = delegate { return DateCard(day, today, title); }; return new Esito { Text = "Mancano " + (day - today).Days + " giorni: " + day.ToString("dddd d MMMM yyyy", Ita) + "." + Seen__ };
    }

    // ---------- Disco, QR, grafico ----------

    Esito Space(Work w)
    {
        drew = "spazio_disco";
        var l = new List<object[]>(); var s = new StringBuilder(); foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize < 4e9 || l.Count == 3) continue; double free = d.TotalFreeSpace, all = d.TotalSize; l.Add(new object[] { Room(free) + Lang.T(" liberi", " free"), Lang.T("occupati ", "used ") + Room(all - free) + Lang.T(" su ", " of ") + Room(all) + Lang.T("   ·   Disco ", "   ·   Drive ") + d.Name.TrimEnd('\\'), (all - free) / all }); s.Append("Disco " + d.Name + " " + Room(free) + " liberi su " + Room(all) + ". "); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        if (l.Count == 0) throw new AiError("I dischi non rispondono"); w.Card = delegate { var p = new StackPanel(); foreach (var x in l) p.Children.Add(SpaceCard((string)x[0], (string)x[1], (double)x[2])); return p; }; return new Esito { Text = s + Seen__ };
    }
    static string Room(double b) { double g = b / 1073741824; return g >= 1000 ? (g / 1024).ToString("0.##", Ita) + " TB" : g >= 10 ? Math.Round(g) + " GB" : g.ToString("0.#", Ita) + " GB"; }
    Esito Code_(Work w, string text, string title)
    {
        if (text.Length == 0) throw new AiError("Serve il link o il testo da mettere nel QR"); if (Regex.IsMatch(text, @"^(www\.)?[\w-]+(\.[\w-]+)*\.[a-z]{2,}(/\S*)?$", RegexOptions.IgnoreCase)) text = "https://" + text; if (Qr.Of(text) == null) throw new AiError("Troppo lungo per un QR: al massimo un centinaio di caratteri. Proponi un link più corto");
        bool wifi = text.StartsWith("WIFI:", StringComparison.OrdinalIgnoreCase), link = text.StartsWith("http", StringComparison.OrdinalIgnoreCase); if (title.Length == 0) title = wifi ? Lang.T("Entra nel Wi-Fi", "Join the Wi-Fi") : link ? Lang.T("Apri sul telefono", "Open it on your phone") : Lang.T("Leggi sul telefono", "Read it on your phone"); var note = wifi ? Regex.Match(text, @"S:([^;]*)").Groups[1].Value : Regex.Replace(text, @"^https?://(www\.)?", "");
        w.Card = delegate { return QrCard(text, Cap(title), note); }; return new Esito { Text = "QR mostrato." + Seen__ };
    }
    Esito Bars(Work w, string title, string[] names, double[] vals, string unit)
    {
        double sum = 0, max = 0; foreach (var v in vals) { if (v < 0) throw new AiError("Il grafico a barre vuole numeri positivi: scrivili in una tabella"); sum += v; max = Math.Max(max, v); } if (max == 0) throw new AiError("Sono tutti zero");
        // Una somma di gradi o di percentuali non vuol dire niente
        bool adds = Regex.IsMatch(unit, @"^(€|\$|£|euro|km|kg|ore|h|minuti|min|l|litri|kwh|gb|pezzi|persone|)$", RegexOptions.IgnoreCase) && unit.Length > 0; w.Card = delegate { return ChartCard(Cap(title), adds ? Fig(sum, unit) : "", names, vals, unit); }; return new Esito { Text = "Grafico mostrato." + (adds ? Lang.T(" Totale ", " Total ") + Fig(sum, unit) + "." : "") + Seen__ };
    }

    // ---------- Le domande chiare le risolve Droplet, anche se il modello non ha usato lo strumento ----------

    static readonly string AnyUnit = Misura.Any; const string Amount_ = @"(?<n>\d[\d.,]*|un[ao]?|mezz[oa])\s*(?<k>mila|milion[ei](?:\s+di)?)?\s*", AmountEn = @"(?<n>\d[\d.,]*|half\s+an?|an?)\s*(?<k>thousand|million)?\s*";
    static readonly Regex Conv1 = new Regex(@"^(?:mi\s+)?(?:converti(?:mi)?\s+|quant[oi]?\s+(?:fa|fanno|sono|è|e'|vale|valgono)\s+)?" + Amount_ + "(?<a>" + AnyUnit + @")\s+(?:in|a|quanti\s+sono\s+in|sono\s+quant[ieo])\s+(?<b>" + AnyUnit + ")$", RegexOptions.IgnoreCase), Conv3 = new Regex(@"^(?:convert\s+|how\s+(?:much|many)\s+(?:is|are)\s+|what(?:'s|’s|\s+is)\s+)?" + AmountEn + "(?<a>" + AnyUnit + @")\s+(?:in|to|into)\s+(?<b>" + AnyUnit + ")$", RegexOptions.IgnoreCase), Conv4 = new Regex(@"^how\s+(?:many|much)\s+(?<b>" + AnyUnit + @")\s+(?:is\s+in|are\s+(?:there\s+)?in|is|are|in)\s+" + AmountEn + "(?<a>" + AnyUnit + ")$", RegexOptions.IgnoreCase), Conv2 = new Regex(@"^(?:a\s+)?quant[ieo]\s+(?<b>" + AnyUnit + @")\s+(?:sono|fanno|è|e'|vale|valgono|equivalgono\s+a|corrispondono\s+a|ci\s+sono\s+in)\s+(?:l'|i\s+|gli\s+|le\s+)?" + Amount_ + "(?<a>" + AnyUnit + ")$", RegexOptions.IgnoreCase);
    static double Italian(string s) { if (Regex.IsMatch(s, "^(un|an?$)", RegexOptions.IgnoreCase)) return 1; if (Regex.IsMatch(s, "^(mezz|half)", RegexOptions.IgnoreCase)) return .5; s = s.TrimEnd('.', ','); if (Lang.En && Regex.IsMatch(s, @"^\d{1,3}(,\d{3})+(\.\d+)?$|^\d+\.\d+$")) s = s.Replace(",", "").Replace('.', ','); s = s.IndexOf(',') >= 0 || Regex.IsMatch(s, @"^\d{1,3}(\.\d{3})+$") ? s.Replace(".", "").Replace(',', '.') : s; double v; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : double.NaN; }

    string DrawInstead(Work w, string ask)
    {
        var no = CancellationToken.None; var i = RegexOptions.IgnoreCase; ask = Regex.Replace(ask, @"^\W*(ciao|ehi|per favore|scusa|senti|dimmi|hey|hi|please|tell me)[\s,]+", "", i); var m = Conv1.Match(ask); if (!m.Success) m = Conv2.Match(ask); if (!m.Success) m = Conv3.Match(ask); if (!m.Success) m = Conv4.Match(ask);
        if (m.Success)
        {
            double x = Italian(m.Groups["n"].Value) * (m.Groups["k"].Success ? m.Groups["k"].Value.StartsWith("mila", StringComparison.OrdinalIgnoreCase) || m.Groups["k"].Value.StartsWith("thou", StringComparison.OrdinalIgnoreCase) ? 1e3 : 1e6 : 1); Misura a = Misura.Of(m.Groups["a"].Value), b = Misura.Of(m.Groups["b"].Value);
            if (a != null && b != null && a != b && a.Kind == b.Kind && !double.IsNaN(x)) { var r = Convert_(w, x, m.Groups["a"].Value, m.Groups["b"].Value, no).Result; return r.Text.Substring(0, r.Text.IndexOf(" [", StringComparison.Ordinal)); }
        }
        var sum = Lang.Sum(ask);
        m = Regex.Match(sum, @"^(?:quanto\s+(?:fa|fanno|è|e')\s+)?(?:(?:il|l')\s*(?=\d))?([\d\s.,+\-*/^()%x×÷:€$£]|per|più|meno|diviso|di)+$", i);
        if (m.Success && Regex.IsMatch(sum, @"\d.*(?:[+\-*/^x×÷:%]|per|più|meno|diviso).*\d", i))
        {
            var e = Regex.Replace(sum, @"^(quanto\s+(fa|fanno|è|e')\s+)?((il|l')\s*(?=\d))?", "", i); var nice = e.Trim(); if (Regex.IsMatch(nice, @"^\d{1,2}[/:\-.]\d{1,2}([/:\-.]\d{2,4})?$")) return null; // una data o un'ora
            e = Regex.Replace(e, @"\d[\d.,]*", delegate(Match n) { return Italian(n.Value).ToString("0.##########", CultureInfo.InvariantCulture); }); e = Regex.Replace(e, @"%\s*di\s*", "%*", i); e = Regex.Replace(e, @"\s*(diviso(\s+per)?|:)\s*", "/", i); e = Regex.Replace(e, @"\s*(\bper\b|(?<=[\d)%\s])x(?=[\d(\s]))\s*", "*", i); e = Regex.Replace(e, @"\s*più\s*", "+", i); e = Regex.Replace(e, @"\s*meno\s*", "-", i); if (Regex.IsMatch(e, "[a-z]", i)) return null;
            double v = Conto.Of(e); var unit = ask.IndexOf('€') >= 0 ? "€" : ask.IndexOf('$') >= 0 ? "$" : ask.IndexOf('£') >= 0 ? "£" : ""; w.Card = delegate { return SumCard(nice, Fig(v, unit), new string[0][]); }; return Lang.T("Fa ", "It's ") + Fig(v, unit) + ".";
        }
        m = Regex.Match(ask, @"^(?:che\s+(?:ora|ore)\s+(?:è|e'|sono|fanno)|a\s+che\s+ora\s+siamo)(?:\s+(?:adesso|ora))?\s+(?:a|ad|in)\s+([\p{L}' ]{2,40}?)(?:\s+(?:adesso|ora))?$", i); if (!m.Success) m = Regex.Match(ask, @"^what(?:'s|’s|\s+is)?\s+(?:the\s+)?time(?:\s+is\s+it)?(?:\s+(?:right\s+)?now)?\s+in\s+([\p{L}' ]{2,40}?)(?:\s+(?:right\s+)?now)?$", i); if (m.Success) { Clock(w, m.Groups[1].Value, no).Wait(); return Lang.T("Ecco che ore sono lì adesso.", "Here's what time it is there."); }
        if (Regex.IsMatch(ask, @"^quanto\s+(spazio|posto)\s+(libero\s+)?(ho|c'è|c'e'|resta|rimane|mi\s+(resta|rimane)|è\s+rimasto)\b|^how\s+much\s+(free\s+|disk\s+|storage\s+)*(space|storage)\b", i) && !Regex.IsMatch(ask, @"\b(telefono|cloud|drive|icloud|casa|macchina|phone)\b", i)) { Space(w); return Lang.T("Ecco quanto spazio hai.", "Here's how much space you have."); }
        m = Regex.Match(ask, @"^(?:tra\s+)?(?:quanto|quanti\s+giorni)\s+manc(?:a|ano)\s+(?:a|al|allo|alla|all'|ai|agli|alle|per|prima\s+di)\s*(.{3,50})$", i); if (!m.Success) m = Regex.Match(ask, @"^how\s+(?:long|many\s+days)\s+(?:(?:is\s+it|are\s+(?:there|left)|are\s+there\s+left|left)\s+)?(?:until|till|to|before)\s+(.{3,50})$", i); if (m.Success) { var n = Regex.Replace(m.Groups[1].Value, @"^(il|lo|la|l'|the\s|my\s)\s*", "", i); if (FeastDay(n, DateTime.Today) != null || Day_(n, DateTime.Today) != null) { HowLong(w, n, ""); return Lang.T("Ecco quanto manca.", "Here's how long is left."); } }
        // "fammi un grafico: gennaio 120 €, febbraio 90 €": i numeri sono gia' tutti li'
        if (Regex.IsMatch(ask, @"\b(grafic\w*|istogramm\w*|charts?|graphs?)\b", i))
        {
            var ps = Regex.Matches(Regex.Replace(ask, @"^.*?\b(grafic\w*|istogramm\w*|charts?|graphs?)\b[^:\d]*?(:|\bcon\b|\bwith\b)", "", i), @"(?<=^|[,;\n]|\b(?:e|and)\b)\s*(?<n>\p{L}[\p{L}' ]{0,20}?)\s*[:=]?\s*(?<v>\d[\d.,]*\d|\d)\s*(?<u>€|\$|£|%|euro|km|kg|ore|hours)?\s*(?=$|[,;\n]|\b(?:e|and)\b)", i); if (ps.Count >= 2 && ps.Count <= 12 && Regex.Matches(ask, @"\d[\d.,]*").Count == ps.Count)
            {
                var ns = new List<string>(); var vs = new List<double>(); string u = ""; foreach (Match p in ps) { var name = p.Groups["n"].Value.Trim(); if (ps.Count > 5 && MonthAt(name.ToLowerInvariant()) >= 0) name = name.Substring(0, 3); ns.Add(name); vs.Add(Italian(p.Groups["v"].Value)); if (p.Groups["u"].Success) u = p.Groups["u"].Value.ToLowerInvariant().Replace("euro", "€"); } Bars(w, "", ns.ToArray(), vs.ToArray(), u); drew = "grafico"; int top = vs.IndexOf(Max_(vs)); return Lang.T("Il più alto è ", "The highest is ") + ns[top] + Lang.T(", con ", ", with ") + Fig(vs[top], u) + ".";
            }
        }
        m = Regex.Match(ask, @"\bqr\b", i); if (m.Success) { var u = Regex.Match(ask, @"(?:https?://\S+|\b(?:[\w-]+\.)+[a-z]{2,}(?:/\S*)?)", i); if (u.Success) { Code_(w, u.Value.TrimEnd('.', ',', ')'), ""); return Lang.T("Inquadralo con la fotocamera del telefono.", "Point your phone camera at it."); } }
        m = Regex.Match(ask, @"\btimer\b\D{0,20}?(\d+(?:[.,]\d+)?|un[oa']?|mezz'?|half\s+an|an?\b)\s*(second|minut|or[ae]|hour)", i); if (!m.Success) m = Regex.Match(ask, @"\b(\d+(?:\.\d+)?)[\s-]*(second|minut|hour)[a-z]*\s+timer\b", i); if (m.Success && !Regex.IsMatch(ask, @"\b(ferma|annulla|togli|come|cos'è|quant|stop|cancel|remove|what|how)", i))
        {
            var g = m.Groups[1].Value; double q = Italian(g); var u = m.Groups[2].Value.ToLowerInvariant(); q *= u[0] == 's' ? 1 / 60.0 : u[0] == 'o' || u[0] == 'h' ? 60 : 1; Dispatcher.Invoke(new Action(delegate { Command("timer", q, 0); })); w.Commands++; Timed(w, ""); return Lang.T("Timer partito.", "Timer started.");
        }
        return null;
    }
    // Ha risposto a parole dove serviva una scheda, oppure ha detto di non poter fare una cosa che sa fare: glielo si chiede una volta sola
    static string Undrawn(string ask, string t)
    {
        ask = (ask ?? "").Trim().TrimEnd('.', '!', '?'); var i = RegexOptions.IgnoreCase; bool file = Regex.IsMatch(ask, @"\b(file|pdf|ripiano|document\w*|fattur\w*|cartell\w*|quest[aeio]|quell[aeio]|files|folders?|invoices?|documents?|these|those|this)\b", i);
        if (!file && t.IndexOf('|') < 0 && Regex.IsMatch(ask, @"^\W*(mi\s+)?(confront\w*|paragon\w*|(è|e')?\s*(meglio|conviene)\b.{2,60}\so\s)|" + Lang.Please + @"(compare\b|(which|what)( is|'s) better\b|is\s.{2,60}\sbetter than\b)", i)) return "ancora fatto il confronto. Non fare domande: scegli tu 3-5 aspetti importanti e scrivi adesso una tabella Markdown con una colonna per ogni cosa, poche parole per casella e in **grassetto** il valore migliore di ogni riga. Poi una frase con il tuo consiglio. Non parlare di questo controllo";
        if (t.IndexOf("```", StringComparison.Ordinal) < 0 && Regex.IsMatch(ask, @"^\W*(mi\s+)?(scriv\w*|fa(mmi|i)?|crea(mi)?|dammi|prepara(mi)?)\b.{0,30}\b(codice(?!\s+(fiscale|postale|sconto|a barre|qr|promozionale))|script|funzione|query)\b|" + Lang.Please + @"(write|make|create|give me)\b.{0,30}\b(code|script|function|query)\b", i)) return "ancora scritto il codice, e scriverlo lo sai fare. Scrivilo adesso intero in un blocco ``` con il nome del linguaggio, poi una frase su come si usa. Non parlare di questo controllo";
        return null;
    }
    void Timed(Work w, string name) { if (name.Length == 0) { var m = Regex.Match(w.Ask ?? "", @"\b(?:per|for)\s+(?!\d|an? )(?:il |lo |la |i |gli |le |l'|the |my )?([^\d,.;?!]{3,30})$", RegexOptions.IgnoreCase); name = m.Success ? m.Groups[1].Value.Trim() : "Timer"; } var n = Cap(name); w.Card = delegate { return TimerCard(n); }; }

    // ---------- La risposta scritta, a pezzi: testo, codice, tabelle, passi, colori ----------

    static readonly Regex HexCode = new Regex(@"#(?:[0-9a-fA-F]{6})(?![0-9a-zA-Z])"), Item = new Regex(@"^(\d{1,2})[.)]\s+(.*)$"), Rule_ = new Regex(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$");
    static string Bare(string s) { s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1"); return Regex.Replace(s, @"\*\*|__|`|(?<![\w*])\*(?=\S)|(?<=\S)\*(?![\w*])", "").Trim(); }
    static string[] Cells(string l) { l = l.Trim(); if (l.StartsWith("|")) l = l.Substring(1); if (l.EndsWith("|")) l = l.Substring(0, l.Length - 1); return Array.ConvertAll(l.Split('|'), delegate(string x) { return x.Trim(); }); }

    UIElement Reply(Turn t)
    {
        var lines = t.Answer.Replace("\r", "").Split('\n'); var all = new List<UIElement>(); var text = new List<string>(); Action flush = delegate { var s = string.Join("\n", text.ToArray()); text.Clear(); if (s.Trim().Length > 0) all.Add(Written.View(s)); }; var q = t.Question ?? "";
        bool how = Regex.IsMatch(q, @"\b(come|passi|passaggi|istruzioni|procedura|ricetta|guida|tutorial|configur\w*|install\w*|spiegami)\b", RegexOptions.IgnoreCase);
        for (int i = 0; i < lines.Length; i++)
        {
            var l = lines[i].TrimStart(); UIElement card = null; int j = i;
            if (l.StartsWith("```"))
            {
                var code = new List<string>(); for (j = i + 1; j < lines.Length && !lines[j].TrimStart().StartsWith("```"); j++) code.Add(lines[j]); if (code.Exists(delegate(string x) { return x.Trim().Length > 0; })) card = CodeCard(l.Trim('`', ' '), string.Join("\n", code.ToArray()).Trim('\n'));
            }
            else if (l.IndexOf('|') >= 0 && i + 1 < lines.Length && lines[i + 1].IndexOf('|') >= 0 && Rule_.IsMatch(lines[i + 1]))
            {
                var head = Cells(l); var rows = new List<string[]>(); for (j = i + 2; j < lines.Length && lines[j].IndexOf('|') >= 0; j++) { var c = Cells(lines[j]); Array.Resize(ref c, head.Length); rows.Add(Array.ConvertAll(c, delegate(string x) { return x ?? ""; })); } j--;
                if (rows.Count > 0 && head.Length > 1 && head.Length < 6) card = FromTable(head, rows, q);
            }
            else if (HexCode.Matches(l).Count == 1)
            {
                var cols = new List<string[]>(); int k = i; for (; k < lines.Length; k++) { if (lines[k].Trim().Length == 0) continue; var m = HexCode.Matches(lines[k]); if (m.Count != 1) break; cols.Add(Swatch(lines[k], m[0].Value)); j = k; } if (cols.Count >= 2 && cols.Count <= 6) card = ColorCard(cols.ToArray()); else j = i;
            }
            else if (how && Item.IsMatch(l) && lines[i].Length - l.Length < 8)
            {
                var steps = new List<string>(); int k = i, pad = lines[i].Length - l.Length; for (; k < lines.Length; k++)
                {
                    var x = lines[k]; if (x.Trim().Length == 0) continue; int lead = x.Length - x.TrimStart().Length; if (lead < pad) break; x = x.Substring(pad); var m = Item.Match(x); if (m.Success) steps.Add(Bare(m.Groups[2].Value)); else if (char.IsWhiteSpace(x[0]) && steps.Count > 0) steps[steps.Count - 1] += (Regex.IsMatch(steps[steps.Count - 1], @"[.:;,!?]$") ? " " : ", ") + Bare(Regex.Replace(x.Trim(), @"^[-*•]\s+", "")); else break; j = k;
                }
                if (steps.Count >= 3 && steps.Count <= 10 && !steps.Exists(delegate(string x) { return x.Length > 420; })) card = StepsCard(steps.ToArray(), 0); else { for (; i <= j; i++) text.Add(lines[i]); i = j; continue; } // o tutta la lista o niente: a meta' ripartirebbe da 1
            }
            if (card != null) { drew = l.StartsWith("```") ? "codice" : l.IndexOf('|') >= 0 ? "tabella" : Item.IsMatch(l) && how ? "passi" : "colori"; flush(); all.Add(card); i = j; } else text.Add(lines[i]);
        }
        flush(); if (all.Count == 1) return all[0]; var p = new StackPanel(); foreach (var e in all) p.Children.Add(e); return p;
    }
    static string[] Swatch(string line, string hex) { var n = Regex.Replace(Bare(line.Replace(hex, " ")), @"^[\s\-*•\d.)]+|\(\s*\)", " "); n = Regex.Split(n.Trim(' ', ':', '-', '–', '—', ',', '(', ')', '|'), @"\s*[:(–—|,]\s*|\s+-\s+")[0].Trim(' ', ')', '('); return new[] { hex, n.Length > 22 ? n.Substring(0, 21) + "…" : Cap(n) }; }
    UIElement FromTable(string[] head, List<string[]> rows, string q)
    {
        if (rows.Count >= 2 && rows.Count <= 6 && rows.TrueForAll(delegate(string[] r) { return HexCode.Matches(string.Join(" ", r)).Count == 1; })) return ColorCard(rows.ConvertAll(delegate(string[] r) { return Swatch(string.Join(" | ", r), HexCode.Match(string.Join(" ", r)).Value); }).ToArray());
        if (Regex.IsMatch(q, @"\b(grafic|istogramm|diagramm)", RegexOptions.IgnoreCase) && head.Length == 2 && rows.Count >= 2 && rows.Count <= 12)
        {
            var v = rows.ConvertAll(delegate(string[] r) { var m = Regex.Match(r[1], @"^\W*(\d[\d.,]*)\s*(\S{0,8})\W*$"); return m.Success ? Italian(m.Groups[1].Value) : double.NaN; }); var w = new Work(); var unit = Regex.Match(rows[0][1] + head[1], @"€|\$|£|\bkm\b|\bkg\b|%").Value;
            if (!v.Exists(double.IsNaN)) try { Bars(w, Bare(head[1]), rows.ConvertAll(delegate(string[] r) { return Bare(r[0]); }).ToArray(), v.ToArray(), unit); return w.Card(); } catch (AiError) { }
        }
        var wins = rows.ConvertAll(delegate(string[] r) { int at = 0, n = 0; for (int c = 1; c < r.Length; c++) if (r[c].StartsWith("**") && r[c].EndsWith("**")) { at = c; n++; } return n == 1 ? at : 0; }); // il primo campo in grassetto e' solo il nome della riga
        return CompareCard(Array.ConvertAll(head, Bare), rows.ConvertAll(delegate(string[] r) { return Array.ConvertAll(r, Bare); }).ToArray(), wins.ToArray());
    }
    static double Max_(List<double> l) { double m = double.MinValue; foreach (var v in l) m = Math.Max(m, v); return m; }
    static bool AllPhotos(List<string> l) { return l.Count >= 2 && l.TrueForAll(delegate(string p) { return Lettore.Photos.Contains(System.IO.Path.GetExtension(p)); }); }
}
