// Il meteo nella chat: icona viva a sinistra, cosa succede a destra. I dati sono di Open-Meteo: riceve solo il nome della citta'.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Args = System.Collections.Generic.IDictionary<string, object>;
using Path = System.Windows.Shapes.Path;

enum Cielo { Sole, Luna, Poco, PocoNotte, Nuvole, Nebbia, Pioggia, Rovesci, Neve, Temporale }

// L'icona, disegnata su una griglia 64x64. Si muove solo mentre la vedi
sealed class IconaCielo : Viewbox
{
    static readonly Brush Sun = Br(0xFF, 0xC5, 0x3D), Moon = Br(0xE6, 0xE8, 0xF4), Light = Grad(0xFF, 0xFF, 0xFF, 0xC9, 0xCE, 0xD9), Dark = Grad(0xB4, 0xBA, 0xC8, 0x7C, 0x83, 0x94), Water = Br(0x4D, 0xE8, 0xC2), Fog = Br(0xAE, 0xB4, 0xC2);
    static Brush Br(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static Brush Grad(byte r, byte g, byte b, byte r2, byte g2, byte b2) { var x = new LinearGradientBrush(Color.FromRgb(r, g, b), Color.FromRgb(r2, g2, b2), 90); x.Freeze(); return x; }
    static readonly Geometry Cloud = Geometry.Parse("M17,46 A10.500,10.500 0 0 1 15.500,25.200 A15.500,15.500 0 0 1 45.200,21.500 A12.400,12.400 0 0 1 47.500,46 Z"), Drop = Geometry.Parse("M0,-4.600 C.9,-2.300 2.700,-.6 2.700,1.500 A2.700,2.700 0 0 1 -2.700,1.500 C-2.700,-.6 -.9,-2.300 0,-4.600 Z"), Bolt = Geometry.Parse("M34,34 L25,49 H32 L29,61 L41,44.500 H33.500 L38,34 Z"), Crescent = Geometry.Parse("M38,10 A22,22 0 1 0 54,40 A18.500,18.500 0 0 1 38,10 Z");
    readonly Canvas c = new Canvas { Width = 64, Height = 64 }; readonly List<Action<bool>> moves = new List<Action<bool>>();

    public IconaCielo(Cielo k, double size, bool alive)
    {
        Width = Height = size; Child = c; IsHitTestVisible = false; bool sun = k == Cielo.Poco || k == Cielo.Rovesci, moon = k == Cielo.PocoNotte, wet = k == Cielo.Pioggia || k == Cielo.Rovesci || k == Cielo.Temporale, low = wet || k == Cielo.Neve || k == Cielo.Nebbia;
        if (k == Cielo.Sole) Sunny(32, 32, 13.5, 1); else if (sun) Sunny(43, low ? 17 : 21, 10, .74);
        if (k == Cielo.Luna) c.Children.Add(new Path { Data = Crescent, Fill = Moon, RenderTransform = new TranslateTransform(-3, 3) }); else if (moon) c.Children.Add(new Path { Data = Crescent, Fill = Moon, RenderTransform = new MatrixTransform(.62, 0, 0, .62, 22, 0) });
        if (k != Cielo.Sole && k != Cielo.Luna)
        {
            var g = new Canvas(); double up = low ? -9 : sun || moon ? 6 : 1;
            if (k == Cielo.Nuvole) g.Children.Add(new Path { Data = Cloud, Fill = Dark, RenderTransform = new MatrixTransform(.72, 0, 0, .72, 23, 1) });
            if (k == Cielo.Pioggia || k == Cielo.Temporale) g.Children.Add(new Path { Data = Cloud, Fill = Dark, RenderTransform = new TranslateTransform(0, up) }); else g.Children.Add(new Path { Data = Cloud, Fill = Light, RenderTransform = new TranslateTransform(sun || moon ? -4 : 0, up) });
            Sway(g, 1.3, 3.6); c.Children.Add(g);
        }
        if (k == Cielo.Nebbia) for (int i = 0; i < 3; i++) { var l = new Rectangle { Width = 38 - i % 2 * 10, Height = 3.4, RadiusX = 1.7, RadiusY = 1.7, Fill = Fog }; Canvas.SetLeft(l, 13 + i % 2 * 5); Canvas.SetTop(l, 42 + i * 7); Sway(l, i % 2 == 0 ? 3 : -3, 2.8 + i * .5); c.Children.Add(l); }
        if (wet) { var at = k == Cielo.Temporale ? new[] { 17.0, 47 } : new[] { 18.0, 31, 44 }; for (int i = 0; i < at.Length; i++) Fall(new Path { Data = Drop, Fill = Water }, at[i], 44, 15, .95, i * .32, i); }
        if (k == Cielo.Neve) for (int i = 0; i < 3; i++) Fall(new Ellipse { Width = 5, Height = 5, Fill = Brushes.White, Margin = new Thickness(-2.5) }, 18 + i * 13, 43, 16, 2.3, i * .75, i);
        if (k == Cielo.Temporale)
        {
            var b = new Path { Data = Bolt, Fill = Sun, RenderTransform = new TranslateTransform(-1, -1) }; c.Children.Add(b);
            var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(3.4) }; foreach (var f in new[] { new[] { 0.0, 1 }, new[] { 2.1, 1 }, new[] { 2.16, .25 }, new[] { 2.24, 1 }, new[] { 2.32, .4 }, new[] { 2.44, 1 }, new[] { 3.4, 1 } }) a.KeyFrames.Add(new LinearDoubleKeyFrame(f[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(f[0]))));
            moves.Add(delegate(bool on) { b.BeginAnimation(OpacityProperty, on ? a : null); });
        }
        // Un orologio che gira anche da nascosta consumerebbe per niente
        if (alive) IsVisibleChanged += delegate { foreach (var m in moves) m(IsVisible); };
    }
    void Sunny(double x, double y, double r, double k)
    {
        var rays = new Path { Stroke = Sun, StrokeThickness = 4 * k, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; var g = new GeometryGroup();
        for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, p = r + 6.5 * k, q = r + 12.5 * k; g.Children.Add(new LineGeometry(new Point(x + Math.Cos(a) * p, y + Math.Sin(a) * p), new Point(x + Math.Cos(a) * q, y + Math.Sin(a) * q))); }
        rays.Data = g; var t = new RotateTransform(0, x, y); rays.RenderTransform = t; c.Children.Add(rays); c.Children.Add(new Path { Data = new EllipseGeometry(new Point(x, y), r, r), Fill = Sun });
        moves.Add(delegate(bool on) { t.BeginAnimation(RotateTransform.AngleProperty, on ? Smooth(new DoubleAnimation(0, 45, TimeSpan.FromSeconds(5)) { RepeatBehavior = RepeatBehavior.Forever }) : null); });
    }
    void Sway(UIElement e, double by, double s)
    {
        var t = new TranslateTransform(); e.RenderTransform = t;
        moves.Add(delegate(bool on) { t.BeginAnimation(TranslateTransform.XProperty, on ? Smooth(new DoubleAnimation(-by, by, TimeSpan.FromSeconds(s)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }) : null); });
    }
    void Fall(Shape e, double x, double y, double by, double s, double wait, int i)
    {
        var t = new TranslateTransform(x, y + new[] { 6, 11, 5 }[i]); e.RenderTransform = t; c.Children.Add(e); // da ferma le gocce stanno sfalsate
        moves.Add(delegate(bool on)
        {
            if (!on) { t.BeginAnimation(TranslateTransform.YProperty, null); e.BeginAnimation(OpacityProperty, null); return; }
            var d = TimeSpan.FromSeconds(s); t.BeginAnimation(TranslateTransform.YProperty, Smooth(new DoubleAnimation(y - 2, y + by, d) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(-wait), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } }));
            var o = new DoubleAnimationUsingKeyFrames { Duration = d, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(-wait) }; foreach (var f in new[] { new[] { 0.0, 0 }, new[] { .22, 1 }, new[] { .72, 1 }, new[] { 1.0, 0 } }) o.KeyFrames.Add(new LinearDoubleKeyFrame(f[1], KeyTime.FromPercent(f[0]))); e.BeginAnimation(OpacityProperty, Smooth(o));
        });
    }
    static T Smooth<T>(T a) where T : AnimationTimeline { Timeline.SetDesiredFrameRate(a, 60); return a; }
}

class Tempo
{
    public class Ora { public DateTime T; public double Deg, Wet; public Cielo K; public string Say; }
    public string City; public DateTime Now; public Ora Current; public double Feels, Wind, Shift; public List<Ora> Hours = new List<Ora>(); public List<Ora> Days = new List<Ora>(); public List<double> Low = new List<double>();

    static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
    static readonly Dictionary<string, Tempo> kept = new Dictionary<string, Tempo>(); static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static double N(object o, params object[] p) { var v = Ai.At(o, p); return v == null ? 0 : Convert.ToDouble(v, Inv); }
    static async Task<object> Get(string url, CancellationToken stop)
    {
        try { var r = await http.GetAsync(url, stop).ConfigureAwait(false); var t = await r.Content.ReadAsStringAsync().ConfigureAwait(false); if (r.IsSuccessStatusCode) return new JavaScriptSerializer().DeserializeObject(t); }
        catch (OperationCanceledException) { if (stop.IsCancellationRequested) throw; } catch (HttpRequestException) { }
        throw new AiError(Lang.T("Il servizio meteo non risponde: controlla la connessione", "The weather service isn't responding: check your connection"));
    }
    public static async Task<Tempo> Of(string city, CancellationToken stop)
    {
        var key = city.Trim().ToLowerInvariant(); lock (kept) { Tempo k; if (kept.TryGetValue(key, out k) && (DateTime.UtcNow - k.got).TotalMinutes < 15) return k; }
        var g = Ai.At(await Get("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + (Lang.En ? "en" : "it") + "&name=" + Uri.EscapeDataString(city.Trim()), stop).ConfigureAwait(false), "results", 0); if (g == null) throw new AiError("Non conosco nessuna città che si chiama \"" + city + "\"");
        var o = await Get(string.Format(Inv, "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,apparent_temperature,weather_code,is_day,wind_speed_10m&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=7", N(g, "latitude"), N(g, "longitude")), stop).ConfigureAwait(false);
        var t = Read(o, Ai.Str(Ai.At(g, "name"))); lock (kept) kept[key] = t; return t;
    }
    DateTime got;
    public static Tempo Read(object o, string city)
    {
        var t = new Tempo { Shift = N(o, "utc_offset_seconds"), City = city, got = DateTime.UtcNow, Now = DateTime.Parse(Ai.Str(Ai.At(o, "current", "time")), Inv), Feels = N(o, "current", "apparent_temperature"), Wind = N(o, "current", "wind_speed_10m") }; int code = (int)N(o, "current", "weather_code"); t.Current = new Ora { T = t.Now, Deg = N(o, "current", "temperature_2m"), K = Kind(code, N(o, "current", "is_day") > 0), Say = Words(code) };
        var h = Ai.At(o, "hourly", "time") as object[]; for (int i = 0; i < h.Length; i++) { code = (int)N(o, "hourly", "weather_code", i); t.Hours.Add(new Ora { T = DateTime.Parse((string)h[i], Inv), Deg = N(o, "hourly", "temperature_2m", i), Wet = N(o, "hourly", "precipitation_probability", i), K = Kind(code, N(o, "hourly", "is_day", i) > 0), Say = Words(code) }); }
        var d = Ai.At(o, "daily", "time") as object[]; for (int i = 0; i < d.Length; i++) { code = (int)N(o, "daily", "weather_code", i); t.Days.Add(new Ora { T = DateTime.Parse((string)d[i], Inv), Deg = N(o, "daily", "temperature_2m_max", i), Wet = N(o, "daily", "precipitation_probability_max", i), K = Kind(code, true), Say = Words(code) }); t.Low.Add(N(o, "daily", "temperature_2m_min", i)); }
        return t;
    }
    static Cielo Kind(int c, bool day) { return c == 0 ? day ? Cielo.Sole : Cielo.Luna : c <= 2 ? day ? Cielo.Poco : Cielo.PocoNotte : c == 3 ? Cielo.Nuvole : c <= 48 ? Cielo.Nebbia : c >= 95 ? Cielo.Temporale : c >= 71 && c <= 77 || c == 85 || c == 86 ? Cielo.Neve : c >= 80 && day ? Cielo.Rovesci : Cielo.Pioggia; }
    static string Words(int c)
    {
        switch (c)
        {
            case 0: return Lang.T("Sereno", "Clear"); case 1: return Lang.T("Quasi sereno", "Mostly clear"); case 2: return Lang.T("Poco nuvoloso", "Partly cloudy"); case 3: return Lang.T("Nuvoloso", "Cloudy"); case 45: case 48: return Lang.T("Nebbia", "Fog"); case 51: case 53: case 55: return Lang.T("Pioviggine", "Drizzle"); case 56: case 57: case 66: case 67: return Lang.T("Pioggia gelata", "Freezing rain"); case 61: return Lang.T("Pioggia leggera", "Light rain"); case 63: return Lang.T("Pioggia", "Rain"); case 65: return Lang.T("Pioggia forte", "Heavy rain");
            case 71: return Lang.T("Neve leggera", "Light snow"); case 73: return Lang.T("Neve", "Snow"); case 75: return Lang.T("Neve forte", "Heavy snow"); case 77: return Lang.T("Nevischio", "Snow grains"); case 80: return Lang.T("Rovesci leggeri", "Light showers"); case 81: return Lang.T("Rovesci", "Showers"); case 82: return Lang.T("Rovesci forti", "Heavy showers"); case 85: case 86: return Lang.T("Rovesci di neve", "Snow showers"); case 95: return Lang.T("Temporale", "Thunderstorm"); case 96: case 99: return Lang.T("Temporale con grandine", "Thunderstorm with hail");
        }
        return Lang.T("Variabile", "Variable");
    }
}

partial class NotchWindow
{
    static readonly CultureInfo Ita = Lang.Culture, Italy = new CultureInfo("it-IT"), World = new CultureInfo("en-US");
    static bool DayIn(string q, DateTime d) { return Regex.IsMatch(q, @"\b(" + Plain(d.ToString("dddd", Italy)) + "|" + Plain(d.ToString("dddd", World)) + @")\b"); } // un giorno della settimana, scritto in una delle due lingue
    static string Deg_(double d) { return Math.Round(d) + 0.0 + "°"; }

    // Che giorno interessa: lo dice la domanda, non il modello. -1 = adesso, -2 = la settimana
    static int WhichDay(string ask, string said, DateTime today)
    {
        var q = Plain((ask ?? "") + " "); if (Regex.IsMatch(q, @"\bdopodomani\b|\bday after tomorrow\b")) return 2; if (Regex.IsMatch(q, @"\bdomani\b|\btomorrow\b")) return 1; if (Regex.IsMatch(q, @"\b(settimana|prossimi giorni|weekend|fine settimana|week|next (few )?days)\b")) return -2;
        for (int i = 0; i < 7; i++) if (DayIn(q, today.AddDays(i))) return i == 0 ? -1 : i;
        said = Plain(said ?? ""); return said == "domani" ? 1 : said == "dopodomani" ? 2 : said == "settimana" ? -2 : -1;
    }

    async Task<Esito> Weather(Work w, string city, string when, CancellationToken stop)
    {
        city = city.Trim(); if (city.Length < 2 || Regex.IsMatch(Plain(city), @"^(qui|qua|casa|la mia citta|attuale|posizione.*|sconosciuta|here|home|my city|current.*|unknown)$")) city = prefs["meteo.citta"] ?? ""; if (city.Length == 0) throw new AiError("L'utente non ha detto la città: chiedigli di quale città vuole il meteo, in una frase");
        Say(w, Lang.T("Guardo il cielo…", "Checking the sky…")); var t = await Tempo.Of(city, stop); int day = WhichDay(w.Ask, when, t.Now.Date); Dispatcher.Invoke(new Action(delegate { prefs["meteo.citta"] = t.City; })); w.Card = delegate { return WeatherCard(t, day); };
        string s; if (day == -2) { s = ""; for (int i = 0; i < t.Days.Count; i++) s += t.Days[i].T.ToString("dddd d", Ita) + ": " + t.Days[i].Say + ", " + Deg_(t.Low[i]) + "/" + Deg_(t.Days[i].Deg) + ", pioggia " + t.Days[i].Wet + "%\n"; }
        else
        {
            var hours = t.Hours.FindAll(delegate(Tempo.Ora h) { return day < 0 ? h.T > t.Now && h.T < t.Now.AddHours(13) : h.T.Date == t.Days[day].T.Date && h.T.Hour >= 7; }); s = day < 0 ? "Adesso: " + t.Current.Say + ", " + Deg_(t.Current.Deg) + ", percepiti " + Deg_(t.Feels) + ", vento " + Math.Round(t.Wind) + " km/h.\n" : t.Days[day].T.ToString("dddd d MMMM", Ita) + ": " + t.Days[day].Say + ", da " + Deg_(t.Low[day]) + " a " + Deg_(t.Days[day].Deg) + ", pioggia al massimo " + t.Days[day].Wet + "%.\n";
            foreach (var h in hours) if (h.T.Hour % 3 == 0) s += "ore " + h.T.Hour + ": " + h.Say + ", " + Deg_(h.Deg) + ", pioggia " + h.Wet + "%\n";
        }
        return new Esito { Text = "Meteo di " + t.City + "\n" + s + "[L'utente vede già una scheda con icona, gradi e orari: non ripeterli. Rispondi solo con UNA frase breve e utile, per esempio se serve l'ombrello o la giacca e quando.]" };
    }

    UIElement WeatherCard(Tempo t, int day)
    {
        bool now = day == -1, week = day == -2; var m = now || week ? t.Current : t.Days[day]; int di = now || week ? 0 : day; var disp = (FontFamily)host.FindResource("Display"); var dim = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA2));
        var all = new StackPanel(); var top = new DockPanel { LastChildFill = true, Margin = new Thickness(14, 10, 16, 0), Height = 74 }; var icon = new IconaCielo(m.K, 70, true) { Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(icon, Dock.Left); top.Children.Add(icon);
        var big = new TextBlock { Text = Deg_(m.Deg), FontFamily = disp, FontSize = 40, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 4) }; DockPanel.SetDock(big, Dock.Right); top.Children.Add(big);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(new TextBlock { Text = m.Say, FontFamily = disp, FontSize = 19, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        words.Children.Add(new TextBlock { Text = t.City + " · " + (now || week ? Lang.T("adesso", "now") : day == 1 ? Lang.T("domani", "tomorrow") : t.Days[day].T.ToString("dddd", Ita)), FontSize = 12.5, Foreground = dim, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
        var wet = t.Days[di].Wet; words.Children.Add(new TextBlock { Text = Lang.T("min ", "low ") + Deg_(t.Low[di]) + Lang.T("   max ", "   high ") + Deg_(t.Days[di].Deg) + (wet >= 20 ? Lang.T("   pioggia ", "   rain ") + wet + "%" : ""), FontSize = 12.5, Foreground = wet >= 50 ? new SolidColorBrush(Lagoon) : dim, Margin = new Thickness(0, 1, 0, 0) }); top.Children.Add(words); all.Children.Add(top);

        // Sotto: le ore di quel giorno, o i giorni se hai chiesto la settimana
        var strip = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(6, 6, 6, 11) }; var show = new List<KeyValuePair<string, Tempo.Ora>>(); var lows = new List<double>();
        if (week) for (int i = 0; i < t.Days.Count; i++) { show.Add(new KeyValuePair<string, Tempo.Ora>(i == 0 ? Lang.T("oggi", "today") : t.Days[i].T.ToString("ddd", Ita), t.Days[i])); lows.Add(t.Low[i]); }
        else { var start = now ? t.Now : t.Days[day].T.AddHours(6.5); int step = now ? 2 : 3; foreach (var h in t.Hours) if (show.Count < 6 && h.T > start && (h.T.Hour - start.AddMinutes(59).Hour + 48) % step == 0) show.Add(new KeyValuePair<string, Tempo.Ora>(h.T.Hour.ToString("00"), h)); }
        for (int i = 0; i < show.Count; i++)
        {
            var h = show[i].Value; var c = new StackPanel(); c.Children.Add(new TextBlock { Text = show[i].Key, FontSize = 11.5, Foreground = dim, HorizontalAlignment = HorizontalAlignment.Center }); c.Children.Add(new IconaCielo(h.K, 26, false) { Margin = new Thickness(0, 3, 0, 2), HorizontalAlignment = HorizontalAlignment.Center });
            var d = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }; d.Inlines.Add(Deg_(h.Deg)); if (week) d.Inlines.Add(new System.Windows.Documents.Run(" " + Deg_(lows[i])) { Foreground = dim, FontWeight = FontWeights.Normal }); c.Children.Add(d); c.ToolTip = h.Say + (h.Wet > 0 ? Lang.T(", pioggia ", ", rain ") + h.Wet + "%" : ""); strip.Children.Add(c);
        }
        all.Children.Add(strip); return new Border { Child = all, CornerRadius = new CornerRadius(16), Background = (Brush)host.FindResource("Card"), Margin = new Thickness(0, 2, 0, 8), ToolTip = Lang.T("Dati: Open-Meteo", "Data: Open-Meteo") };
    }
}
