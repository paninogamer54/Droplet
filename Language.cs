// La lingua di Droplet: italiano o inglese. Le due frasi stanno una accanto all'altra nel codice, con Lang.T("italiano", "english").
// Si sceglie dalle impostazioni; la prima volta segue Windows.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

static class Lang
{
    public static readonly bool En = Read();
    public static readonly CultureInfo Culture = new CultureInfo(En ? "en-US" : "it-IT");
    public static string T(string it, string en) { return En ? en : it; }

    // Si legge una volta sola, prima di tutto il resto: cambiandola Droplet si riapre
    static bool Read()
    {
        var want = Environment.GetEnvironmentVariable("DROPLET_LINGUA"); if (want != null) return want == "en";
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--test") >= 0) return false;
        try { foreach (var l in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "impostazioni.txt"))) if (l.StartsWith("lingua=")) return l.Substring(7) == "en"; } catch { }
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "it";
    }

    // Le scritte fisse della finestra
    static readonly Dictionary<string, string> Window = new Dictionary<string, string>
    {
        { "Impostazioni", "Settings" }, { "Seleziona prima un testo", "Select some text first" }, { "Trascina qui i file", "Drag files here" }, { "Li ritrovi da qualsiasi finestra", "Grab them from any window" },
        { "Converti tutte le foto in JPG. Gli originali restano dove sono", "Convert all photos to JPG. The originals stay where they are" }, { "Svuota il ripiano. I file originali restano dove sono.", "Clear the shelf. The original files stay where they are." },
        { "Copia qualcosa", "Copy something" }, { "Qui ritrovi le ultime 20 cose copiate", "Your last 20 copied things show up here" }, { "Foto", "Photo" }, { "Testo", "Text" }, { "Prendi un colore dallo schermo e copialo", "Pick a color from the screen and copy it" }, { "Colore", "Color" },
        { "Pausa", "Pause" }, { "Ferma", "Stop" }, { "Tempo scaduto", "Time's up" }, { "Clic per cambiare uscita audio", "Click to change audio output" }, { "Microfono", "Microphone" }, { "Schermo", "Screen" },
        { "Ritaglia un pezzo di schermo e chiedi quello che vuoi sapere", "Crop a piece of the screen and ask what you want to know" }, { "Seleziona un testo in qualsiasi app, poi clicca qui: lo correggi, traduci o riassumi", "Select text in any app, then click here to fix, translate or summarize it" },
        { "Cerca un file o un'app", "Search for a file or an app" }, { "Togli l'immagine", "Remove the image" }, { "Scegli chi risponde", "Choose who answers" }, { "Torna alla conversazione appena chiusa (freccia su)", "Back to the chat you just closed (up arrow)" }, { "Riprendi", "Resume" },
        { "Fagli vedere un pezzo di schermo", "Show it a piece of the screen" }, { "Se ragiona risponde meglio alle domande difficili, ma ci mette di più", "With reasoning it handles hard questions better, but takes longer" }, { "Togli la chiave", "Remove the key" }, { "Nuova conversazione", "New chat" },
        { "Con il piano gratuito Google può usare ciò che scrivi per migliorare i suoi prodotti", "With the free plan Google may use what you write to improve its products" }, { "Gratis con Google", "Free with Google" }, { "Ti guido io, 1 minuto", "I'll guide you, 1 minute" }, { "Ho una chiave", "I have a key" }, { "Sul mio PC", "On my PC" }, { "LM Studio o Ollama", "LM Studio or Ollama" }
    };
    public static string Xaml(string s)
    {
        return !En ? s : Regex.Replace(s, "(?<=\\b(?:Text|ToolTip|Content)=\")[^\"{&]+(?=\")", delegate(Match m) { string e; return Window.TryGetValue(m.Value, out e) ? e : m.Value; });
    }

    // Cosa la chat ammette di non aver fatto
    public static string Undone(string it)
    {
        if (!En) return it; switch (it) { case "creato nessun file": return "created any file"; case "rinominato nessun file": return "renamed any file"; case "spostato né copiato nessun file": return "moved or copied any file"; case "avviato nessun timer": return "started any timer"; default: return "done it"; }
    }

    // ---------- Cio' che si puo' scrivere anche in inglese, qualunque sia la lingua scelta ----------

    public static readonly string[] Months = { "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december" };
    public const string Please = @"^\W*(?:(?:can|could|would) you\s+|please\s+|hey\s+|ok\s+)*";

    // "remind me in 20 minutes to check the oven" diventa la frase che Droplet gia' capisce. null = non e' inglese
    public static string Timer(string q)
    {
        var o = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant; var s = Regex.Replace(q.Trim(), @"\s+", " ").Replace('’', '\'');
        var late = Regex.Match(s, @"^remind me (?:to |about )?(?<what>.+?) (?<when>(?:in|at) (?:\d|an? |half ).*)$", o); if (late.Success) s = "ricordami " + late.Groups["when"].Value + " " + late.Groups["what"].Value;
        s = Regex.Replace(s, @"^(?:please )?(?:set |start )?(?:an? |the )?(?:timer|alarm|countdown)\b(?: for| of)?", "timer", o); s = Regex.Replace(s, @"^wake me up\b", "svegliami", o); s = Regex.Replace(s, @"^remind me\b", "ricordami", o);
        s = Regex.Replace(s, @"(?:\bat )?\b(?<h>1[0-2]|0?[1-9])(?::(?<m>[0-5]\d))?\s?(?<p>am|pm)\b", delegate(Match m) { int h = int.Parse(m.Groups["h"].Value) % 12 + (m.Groups["p"].Value.ToLowerInvariant() == "pm" ? 12 : 0); return "alle " + h + ":" + (m.Groups["m"].Success ? m.Groups["m"].Value : "00"); }, o);
        s = Regex.Replace(s, @"\bat (?=\d{1,2}[:.]\d\d)", "alle ", o); s = Regex.Replace(s, @"\bhalf an hour\b", "mezz'ora", o); s = Regex.Replace(s, @"\ban hour\b", "1 ora", o);
        s = Regex.Replace(s, @"(?<=\d )(?:and a half hours|hours? and a half)\b|(?<=1 )ora and a half\b", "ore e mezza", o); s = Regex.Replace(s, @"(?<=\d) ?hours?\b(?: and)?", " ore", o); s = Regex.Replace(s, @"(?<=\d) ?minutes?\b", " minuti", o); s = Regex.Replace(s, @"(?<=\d) ?seconds?\b", " secondi", o);
        s = Regex.Replace(s, @"^(timer|ricordami|svegliami) (?:in|for) (?=\d|mezz)", "$1 ", o); s = Regex.Replace(s, @"^in (?=\d+ (?:ore|minuti|secondi)|mezz)", "timer ", o);
        return s == q.Trim() ? null : s;
    }

    // "what's 15% of 80", "12 times 4": gli stessi conti, con i segni
    public static string Sum(string q)
    {
        var o = RegexOptions.IgnoreCase; if (!Regex.IsMatch(q, @"\d")) return q; var s = Regex.Replace(q, @"^(?:what(?:'s|’s| is)|how much is|calculate)\s+", "", o);
        s = Regex.Replace(s, @"(?<=%\s*)of\b", "di", o); s = Regex.Replace(s, @"\btimes\b|\bmultiplied by\b", "×", o); s = Regex.Replace(s, @"\bdivided by\b", "÷", o); s = Regex.Replace(s, @"\bplus\b", "+", o); return Regex.Replace(s, @"\bminus\b", "-", o);
    }

    // Le misure, con i nomi inglesi al singolare e al plurale
    static readonly string[] Units =
    {
        "$:dollar,dollars,us dollars,bucks", "£:pound sterling,british pounds,sterling", "CHF:swiss francs,swiss franc", "CAD:canadian dollars", "AUD:australian dollars", "SEK:swedish kronor,swedish krona", "NOK:norwegian kroner,norwegian krone", "DKK:danish kroner,danish krone", "TRY:turkish lira,lira", "INR:rupees,rupee,indian rupees", "MXN:mexican pesos,pesos", "CZK:czech koruna", "HUF:forints,forint", "HKD:hong kong dollars", "SGD:singapore dollars", "NZD:new zealand dollars", "€:euros",
        "km:kilometer,kilometers,kilometre,kilometres", "m:meter,meters,metre,metres", "cm:centimeter,centimeters,centimetre,centimetres", "mm:millimeter,millimeters,millimetre,millimetres", "mi:mile", "nmi:nautical miles,nautical mile", "ft:foot", "yd:yard,yards",
        "kg:kilogram,kilograms,kilos,kilo", "g:gram,grams", "mg:milligram,milligrams", "t:ton,tons,tonne,tonnes", "lb:pound", "oz:ounce,ounces", "l:liter,liters,litre,litres", "ml:milliliter,milliliters,millilitre,millilitres", "cl:centiliter,centiliters", "dl:deciliter,deciliters", "m³:cubic meters,cubic metres", "gal:gallon,gallons", "pt:pint,pints", "fl oz:fluid ounces,fluid ounce",
        "°C:degrees celsius,degrees c", "°F:degrees fahrenheit,degrees f", "km/h:kilometers per hour,kph", "mph:miles per hour", "m/s:meters per second", "kn:knot,knots", "m²:square meters,square metres,sqm", "ha:hectare,hectares", "km²:square kilometers,square kilometres", "ac:acre,acres", "ft²:square feet,sq ft",
        "s:second,seconds", "min:minute,minutes", "h:hour,hours", "giorni:day,days", "settimane:week,weeks", "kcal:calorie,calories", "kJ:kilojoules", "kWh:kilowatt-hours,kilowatt hours", "CV:horsepower,hp", "atm:atmosphere,atmospheres", "GB:gigabytes,gigs", "MB:megabytes,megs", "TB:terabytes", "KB:kilobytes"
    };
    public static string Aliases(string sym) { foreach (var u in Units) { int i = u.IndexOf(':'); if (u.Substring(0, i) == sym) return "|" + u.Substring(i + 1).Replace(",", "|"); } return ""; }
    public static string Sign(string sym) { return !En ? sym : sym == "giorni" ? "days" : sym == "settimane" ? "weeks" : sym == "CV" ? "hp (metric)" : sym; }
}
