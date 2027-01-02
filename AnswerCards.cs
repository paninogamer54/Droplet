// Le schede che la chat disegna al posto di un muro di testo. Quando usarle lo decide CardTools.cs
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

partial class NotchWindow
{
    static Brush Hex(string h) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)); b.Freeze(); return b; }
    static readonly Brush Lit_ = Hex("#4DE8C2"), Grey_ = Hex("#A3A3AA"), Line_ = Hex("#12FFFFFF"), Up_ = Hex("#12FFFFFF");

    Border Sheet(UIElement c, Thickness pad) { return new Border { Child = c, Padding = pad, CornerRadius = new CornerRadius(16), Background = (Brush)host.FindResource("Card"), Margin = new Thickness(0, 2, 0, 8) }; }
    TextBlock Big(string s, double size) { return new TextBlock { Text = s, FontFamily = (FontFamily)host.FindResource("Display"), FontSize = size, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; }
    static TextBlock Tiny_(string s, double size = 12.5) { return new TextBlock { Text = s, FontSize = size, Foreground = Grey_, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; }
    Path Sign(string res, double size, Brush b) { return new Path { Data = (Geometry)host.FindResource(res), Fill = b, Stretch = Stretch.Uniform, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    static StackPanel Pile(params UIElement[] e) { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var x in e) s.Children.Add(x); return s; }
    static T Put<T>(T e, int col) where T : UIElement { Grid.SetColumn(e, col); return e; }
    static Grid Cols(params GridLength[] w) { var g = new Grid(); foreach (var x in w) g.ColumnDefinitions.Add(new ColumnDefinition { Width = x }); return g; }
    static GridLength Px(double d) { return new GridLength(d); }
    static readonly GridLength Star = new GridLength(1, GridUnitType.Star);
    static void Later(int ms, Action a) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); a(); }; t.Start(); }
    static void Tap(UIElement e, Action a) { e.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs m) { m.Handled = true; a(); }; }
    void Copy_(string s) { if (testDir == null && PutClip(new Clip { Text = s })) { ownCopy = 0; ClipboardChanged(); } }
    static void Glide(Border x, Brush over) { var was = x.Background; x.Cursor = Cursors.Hand; x.MouseEnter += delegate { x.Background = over; }; x.MouseLeave += delegate { x.Background = was; }; }

    // 1. Conversioni: valute e misure. Il pulsante al centro le scambia
    UIElement ConvertCard(double x, Misura a, Misura b, Func<double, bool, double> turn, string note)
    {
        bool back = false; var g = Cols(Star, Px(56), Star); Func<bool, TextBlock[]> side = delegate(bool right) { var n = Big("", 26); var t = Tiny_(""); var p = Pile(n, t); if (right) { n.Foreground = Lit_; n.HorizontalAlignment = t.HorizontalAlignment = HorizontalAlignment.Right; } g.Children.Add(Put(p, right ? 2 : 0)); return new[] { n, t }; };
        var l = side(false); var r = side(true); var foot = Tiny_("", 11.5); foot.HorizontalAlignment = HorizontalAlignment.Center; foot.Margin = new Thickness(0, 10, 0, 0);
        Action draw = delegate { Misura p = back ? b : a, q = back ? a : b; l[0].Text = Fig(x, p.Sym); l[1].Text = p.Name; r[0].Text = Fig(turn(x, back), q.Sym); r[1].Text = q.Name; foreach (var t in new[] { l[0], r[0] }) t.FontSize = Math.Max(l[0].Text.Length, r[0].Text.Length) > 12 ? 19 : 26; foot.Text = a.Kind == "caldo" ? "" : Fig(1, p.Sym) + " = " + (p.Money ? turn(1, back).ToString("0.####", Ita) + " " + q.Sym : Fig(turn(1, back), q.Sym)) + (note.Length > 0 ? "   ·   " + note : ""); foot.Visibility = foot.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }; draw();
        var swap = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Up_, Child = Sign("SwapIcon", 14, Brushes.White), ToolTip = Lang.T("Inverti", "Swap") }; Glide(swap, Hex("#3A3A3C")); Tap(swap, delegate { back = !back; draw(); Arrive(l[0], 180, 0); Arrive(r[0], 180, 0); }); g.Children.Add(Put(swap, 1)); return Sheet(Pile(g, foot), new Thickness(18, 14, 18, 12));
    }

    // 2. Conti: il risultato in grande, i passaggi sotto
    UIElement SumCard(string what, string result, string[][] rows)
    {
        var top = new DockPanel(); var r = Big(result, result.Length > 14 ? 24 : 34); r.Margin = new Thickness(12, 0, 0, 0); DockPanel.SetDock(r, Dock.Right); top.Children.Add(r); top.Children.Add(Tiny_(what, 14)); var all = Pile(top);
        for (int i = 0; i < rows.Length; i++) { var row = new DockPanel { Margin = new Thickness(0, i == 0 ? 9 : 6, 0, 0) }; var v = new TextBlock { Text = rows[i][1], FontSize = 13, FontWeight = FontWeights.SemiBold }; Typography.SetNumeralAlignment(v, FontNumeralAlignment.Tabular); DockPanel.SetDock(v, Dock.Right); row.Children.Add(v); row.Children.Add(Tiny_(rows[i][0], 13)); if (i == 0) all.Children.Add(new Border { Height = 1, Background = Line_, Margin = new Thickness(0, 6, 0, 0) }); all.Children.Add(row); }
        return Sheet(all, new Thickness(18, 10, 18, rows.Length == 0 ? 12 : 14));
    }

    // 3. Timer: quello vero. Il liquido scende dentro la scheda, e da qui si mette in pausa o si annulla
    UIElement TimerCard(string name)
    {
        var mine = timerTotal; int turn = timerTurn; bool over = false; var l = new Liquid(Amber, 16, .42); var g = new Grid { Height = 84 }; g.Children.Add(l); var c = Cols(Star, Px(44), Px(8), Px(44)); c.Margin = new Thickness(18, 0, 16, 0); var t = Big("", 36); Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); var n = Tiny_(name); n.Foreground = Hex("#D8C9B0"); c.Children.Add(Pile(t, n)); var buttons = new Border[2];
        Action draw = null; for (int i = 0; i < 2; i++) { int at = i; var b = buttons[i] = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Hex("#33FFFFFF"), ToolTip = i == 0 ? Lang.T("Pausa", "Pause") : Lang.T("Annulla", "Cancel"), Child = Center(new TextBlock { Text = i == 0 ? "\uF8AE" : "\uE711", FontFamily = (FontFamily)host.FindResource("Icons"), FontSize = i == 0 ? 17 : 13 }) }; Glide(b, Hex("#4DFFFFFF")); Tap(b, delegate { if (!timerActive || turn != timerTurn) return; if (at == 0) TogglePause(); else StopTimer(); draw(); }); c.Children.Add(Put(b, 1 + i * 2)); }
        var clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        draw = delegate
        {
            bool live = timerActive && turn == timerTurn; if (live) { t.Text = Fmt(Remaining); l.Still = timerPaused; var left = timerPaused ? timerLeft : timerEnd - DateTime.Now; l.Flow(Math.Max(0, Math.Min(1, left.TotalSeconds / timerTotal.TotalSeconds)), 300); ((TextBlock)buttons[0].Child).Text = timerPaused ? "\uF5B0" : "\uF8AE"; buttons[0].ToolTip = timerPaused ? Lang.T("Riprendi", "Resume") : Lang.T("Pausa", "Pause"); n.Text = timerPaused ? name + Lang.T(", in pausa", ", paused") : name; return; }
            if (over) return; over = true; clock.Stop(); bool done = turn == timerTurn && timerDone; t.Text = done ? Lang.T("Finito", "Finished") : Fmt(mine); n.Text = done ? name : name + Lang.T(", annullato", ", cancelled"); l.Flow(0, 300); foreach (var b in buttons) b.Visibility = Visibility.Collapsed;
        };
        clock.Tick += delegate { draw(); }; draw(); g.IsVisibleChanged += delegate { if (g.IsVisible && !over) { draw(); if (!over) clock.Start(); } else clock.Stop(); }; g.Children.Add(c); return Sheet(g, new Thickness(0));
    }

    // 4. Colori: da bordo a bordo, clic e il codice e' copiato
    UIElement ColorCard(string[][] list)
    {
        var u = new UniformGrid { Rows = 1, UseLayoutRounding = true }; for (int i = 0; i < list.Length; i++)
        {
            var c = (Color)ColorConverter.ConvertFromString(list[i][0]); bool light = .299 * c.R + .587 * c.G + .114 * c.B > 150; var ink = new SolidColorBrush(light ? Color.FromArgb(215, 0, 0, 0) : Color.FromArgb(235, 255, 255, 255)); var code = new TextBlock { Text = list[i][0].ToUpperInvariant(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = ink }; var hex = list[i][0].ToUpperInvariant();
            var name = new TextBlock { Text = list[i][1], FontSize = 11.5, Foreground = ink, Opacity = .75, TextTrimming = TextTrimming.CharacterEllipsis }; var p = Pile(name, code); p.VerticalAlignment = VerticalAlignment.Bottom; p.Margin = new Thickness(11, 0, 4, 10); double a = i == 0 ? 16 : 0, z = i == list.Length - 1 ? 16 : 0;
            var b = new Border { Height = 96, Margin = new Thickness(0, 0, i == list.Length - 1 ? 0 : -1, 0), Background = new SolidColorBrush(c), CornerRadius = new CornerRadius(a, z, z, a), Child = p, Cursor = Cursors.Hand, ToolTip = Lang.T("Clic: copia ", "Click: copy ") + hex }; Tap(b, delegate { Copy_(hex); code.Text = Lang.T("Copiato", "Copied"); }); u.Children.Add(b);
        }
        return Sheet(u, new Thickness(0));
    }

    // 5. Confronti e tabelle: una colonna a testa, in evidenza chi vince quella riga
    UIElement CompareCard(string[] heads, string[][] rows, int[] wins)
    {
        var w = new List<GridLength>(); for (int i = 0; i < heads.Length; i++) w.Add(i == 0 ? new GridLength(.85, GridUnitType.Star) : Star); var g = Cols(w.ToArray()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 36 }); foreach (var r in rows) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 30 });
        double size = heads.Length > 4 ? 12 : 13; for (int c = 0; c < heads.Length; c++) { var h = c == 0 ? Tiny_(heads[c], 12) : Big(heads[c], heads.Length > 3 ? 13.5 : 15); h.TextWrapping = TextWrapping.Wrap; h.Margin = new Thickness(0, 5, 8, 6); g.Children.Add(Put(h, c)); }
        for (int r = 0; r < rows.Length; r++)
        {
            var line = new Border { Height = 1, Background = Line_, VerticalAlignment = VerticalAlignment.Top }; Grid.SetRow(line, r + 1); Grid.SetColumnSpan(line, 9); g.Children.Add(line);
            for (int c = 0; c < rows[r].Length; c++) { var t = c == 0 ? Tiny_(rows[r][0], 12.5) : new TextBlock { Text = rows[r][c], FontSize = size, FontWeight = wins[r] == c ? FontWeights.SemiBold : FontWeights.Normal, Foreground = wins[r] == c ? Lit_ : Brushes.White, VerticalAlignment = VerticalAlignment.Center }; t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 5, 8, 6); Grid.SetRow(t, r + 1); g.Children.Add(Put(t, c)); }
        }
        return Sheet(g, new Thickness(18, 4, 8, 6));
    }

    // 6. Grafico: una serie sola, il massimo in evidenza e il resto piu' quieto. Il valore di ognuna sta sotto il mouse
    UIElement ChartCard(string title, string total, string[] names, double[] vals, string unit)
    {
        double max = 0; foreach (var v in vals) max = Math.Max(max, v); var top = new DockPanel(); var tt = Big(total, 20); DockPanel.SetDock(tt, Dock.Right); top.Children.Add(tt); top.Children.Add(Tiny_(title, 13)); var u = new UniformGrid { Rows = 1, Margin = new Thickness(-4, 6, -4, 0) };
        for (int i = 0; i < vals.Length; i++)
        {
            bool best = vals[i] == max; string say = Fig(vals[i], unit); var bar = new Border { Height = Math.Max(3, 74 * vals[i] / max), Width = vals.Length > 8 ? 18 : 24, CornerRadius = new CornerRadius(4, 4, 0, 0), Background = best ? Lit_ : Hex("#3F7F70") }; var num = new TextBlock { Text = say, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(-16, 0, -16, 3), Opacity = best ? 1 : 0 };
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom }; col.Children.Add(num); col.Children.Add(bar); var cell = new Grid { Height = 95, Background = Brushes.Transparent }; cell.Children.Add(col); bool b_ = best; cell.MouseEnter += delegate { num.Opacity = 1; bar.Background = Lit_; }; cell.MouseLeave += delegate { num.Opacity = b_ ? 1 : 0; bar.Background = b_ ? Lit_ : Hex("#3F7F70"); };
            var n = Tiny_(names[i], 11.5); n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(0, 5, 0, 0); u.Children.Add(Pile(cell, new Border { Height = 1, Background = Hex("#38383A") }, n));
        }
        return Sheet(Pile(top, u), new Thickness(18, 10, 18, 11));
    }

    // 7. Passi: si spuntano mentre li fai
    UIElement StepsCard(string[] steps, int done)
    {
        var all = new StackPanel(); Action draw = null; draw = delegate
        {
            all.Children.Clear(); for (int i = 0; i < steps.Length; i++)
            {
                bool past = i < done, now = i == done; int at = i; var g = Cols(Px(34), Star); g.Background = Brushes.Transparent; g.Cursor = Cursors.Hand; g.MinHeight = 34; UIElement mark = past ? (UIElement)new Path { Data = Geometry.Parse("M0,4 L3.500,7.500 L10,0"), Stroke = Lit_, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : new TextBlock { Text = (i + 1).ToString(), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = now ? Brushes.Black : Grey_, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
                g.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Left, Background = past ? new SolidColorBrush(LagoonDeep) : now ? Lit_ : Up_, Child = mark });
                g.Children.Add(Put(new TextBlock { Text = steps[i], FontSize = 13.5, FontWeight = now ? FontWeights.SemiBold : FontWeights.Normal, Foreground = past ? Hex("#7C7C82") : Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 7) }, 1)); Tap(g, delegate { done = at < done ? at : at + 1; draw(); }); all.Children.Add(g);
            }
        }; draw(); return Sheet(all, new Thickness(16, 7, 14, 7));
    }

    // 8. Quanto manca: il foglio del calendario e i giorni
    UIElement DateCard(DateTime day, DateTime today, string name)
    {
        var g = Cols(Px(76), Star, GridLength.Auto); var leaf = new Border { Width = 62, Height = 64, CornerRadius = new CornerRadius(14), Background = Hex("#F2F2F4"), HorizontalAlignment = HorizontalAlignment.Left }; var inner = new Grid(); inner.Children.Add(new Border { Height = 20, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(14, 14, 0, 0), Background = new SolidColorBrush(Coral), Child = new TextBlock { Text = day.ToString("MMM", Ita).ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
        var num = Big(day.Day.ToString(), 28); num.Foreground = Hex("#1C1C1E"); num.HorizontalAlignment = HorizontalAlignment.Center; num.Margin = new Thickness(0, 19, 0, 0); inner.Children.Add(num); leaf.Child = inner; g.Children.Add(leaf); g.Children.Add(Put(Pile(Big(name, 19), Tiny_(day.ToString("dddd d MMMM yyyy", Ita))), 1));
        int n = (day - today).Days; var r = n == 0 ? Pile(Big(Lang.T("Oggi", "Today"), 26)) : Pile(Big(n.ToString("#,0", Ita), 36), Tiny_(n == 1 ? Lang.T("giorno", "day") : Lang.T("giorni", "days"))); foreach (TextBlock t in r.Children) t.HorizontalAlignment = HorizontalAlignment.Right; if (n > 0) ((TextBlock)r.Children[0]).Margin = new Thickness(0, -6, 0, -5); g.Children.Add(Put(r, 2)); return Sheet(g, new Thickness(14, 12, 18, 12));
    }

    // 9. Che ore sono altrove: quadrante chiaro di giorno, scuro di notte
    UIElement ClockCard(string city, DateTime there, DateTime here)
    {
        bool day = there.Hour >= 7 && there.Hour < 19; var ink = day ? Hex("#1C1C1E") : Brushes.White; var c = new Canvas { Width = 66, Height = 66 }; c.Children.Add(new Ellipse { Width = 66, Height = 66, Fill = day ? Hex("#F2F2F4") : Hex("#000000"), Stroke = day ? null : Hex("#38383A"), StrokeThickness = 1.5 });
        for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6, p = i % 3 == 0 ? 24.5 : 26.5; c.Children.Add(new Line { X1 = 33 + Math.Sin(a) * p, Y1 = 33 - Math.Cos(a) * p, X2 = 33 + Math.Sin(a) * 28.5, Y2 = 33 - Math.Cos(a) * 28.5, Stroke = i % 3 == 0 ? ink : Grey_, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); }
        Action<double, double, double, Brush> hand = delegate(double turn, double len, double thick, Brush b) { double a = turn * Math.PI * 2; c.Children.Add(new Line { X1 = 33, Y1 = 33, X2 = 33 + Math.Sin(a) * len, Y2 = 33 - Math.Cos(a) * len, Stroke = b, StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); };
        hand((there.Hour % 12 + there.Minute / 60.0) / 12, 14, 3.4, ink); hand(there.Minute / 60.0, 21, 2.4, ink); var dot = new Ellipse { Width = 6, Height = 6, Fill = Lit_ }; Canvas.SetLeft(dot, 30); Canvas.SetTop(dot, 30); c.Children.Add(dot); c.HorizontalAlignment = HorizontalAlignment.Left;
        int gap = (int)Math.Round((there - here).TotalHours); var when = there.Date > here.Date ? Lang.T("domani", "tomorrow") : there.Date < here.Date ? Lang.T("ieri", "yesterday") : Lang.T("oggi", "today"); var g = Cols(Px(82), Star, GridLength.Auto); g.Children.Add(c); g.Children.Add(Put(Pile(Big(city, 19), Tiny_(when + ", " + (gap == 0 ? Lang.T("stessa ora", "same time") : Math.Abs(gap) + (Math.Abs(gap) == 1 ? Lang.T(" ora ", " hour ") : Lang.T(" ore ", " hours ")) + (gap > 0 ? Lang.T("avanti", "ahead") : Lang.T("indietro", "behind"))))), 1)); var h_ = Big(there.ToString("HH:mm"), 38); Typography.SetNumeralAlignment(h_, FontNumeralAlignment.Tabular); g.Children.Add(Put(h_, 2)); return Sheet(g, new Thickness(14, 11, 18, 11));
    }

    // 10. Parole: come si dice, come si pronuncia, un esempio
    UIElement WordCard(string word, string sound, string kind, string means, string example, string lang)
    {
        var g = Cols(Star, Px(44)); var name = Big(word, word.Length > 22 ? 19 : 24); name.TextWrapping = TextWrapping.Wrap; var head = Pile(name); var bits = sound + (sound.Length > 0 && kind.Length > 0 ? "  ·  " : "") + kind; if (bits.Length > 0) head.Children.Add(Tiny_(bits, 13)); var all = Pile(g); g.Children.Add(head);
        var m = new TextBlock { Text = means, FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = Lit_, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) }; all.Children.Add(m); if (example.Length > 0) { var e = Tiny_(example, 13); e.TextWrapping = TextWrapping.Wrap; e.FontStyle = FontStyles.Italic; e.Margin = new Thickness(0, 3, 0, 0); all.Children.Add(e); }
        // Senza una voce di quella lingua su questo PC il pulsante non c'e'
        if (Voice(lang) != null) { var b = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(20), Background = Up_, Child = Sign("SpeakerIcon", 16, Brushes.White), ToolTip = Lang.T("Ascolta la pronuncia", "Hear the pronunciation") }; Glide(b, Hex("#3A3A3C")); Tap(b, delegate { Speak(word, lang); }); g.Children.Add(Put(b, 1)); } return Sheet(all, new Thickness(18, 9, 14, 14));
    }
    static Windows.Media.SpeechSynthesis.VoiceInformation Voice(string lang) { try { if (lang.Length < 2) return null; foreach (var v in Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices) if (v.Language.StartsWith(lang.Substring(0, 2), StringComparison.OrdinalIgnoreCase)) return v; } catch { } return null; }
    async void Speak(string word, string lang)
    {
        if (testDir != null) { did = Lang.T("voce ", "voice ") + word; return; }
        try { using (var s = new Windows.Media.SpeechSynthesis.SpeechSynthesizer { Voice = Voice(lang) }) { var r = await NotchWindow.Await(s.SynthesizeTextToStreamAsync(word)); var size = (uint)r.Size; using (var i = new Windows.Storage.Streams.DataReader(r.GetInputStreamAt(0))) { await NotchWindow.Await(i.LoadAsync(size)); var all = new byte[size]; i.ReadBytes(all); new System.Media.SoundPlayer(new System.IO.MemoryStream(all)).Play(); } } } catch { Fail(Lang.T("La voce non parte", "The voice won't start")); }
    }

    // 11. Codice: leggibile, e si copia solo il codice
    UIElement CodeCard(string lang, string code)
    {
        var id = lang.ToLowerInvariant(); var names = new Dictionary<string, string> { { "", Lang.T("Codice", "Code") }, { "py", "Python" }, { "python", "Python" }, { "js", "JavaScript" }, { "javascript", "JavaScript" }, { "ts", "TypeScript" }, { "typescript", "TypeScript" }, { "html", "HTML" }, { "css", "CSS" }, { "sql", "SQL" }, { "json", "JSON" }, { "bash", "Bash" }, { "sh", "Bash" }, { "powershell", "PowerShell" }, { "ps1", "PowerShell" }, { "cs", "C#" }, { "csharp", "C#" }, { "cpp", "C++" }, { "java", "Java" }, { "php", "PHP" }, { "text", Lang.T("Testo", "Text") }, { "txt", Lang.T("Testo", "Text") }, { "excel", "Formula" } }; string say; if (!names.TryGetValue(id, out say)) say = lang.Length > 16 ? Lang.T("Codice", "Code") : Cap(lang);
        var top = new DockPanel(); var copy = new TextBlock { Text = Lang.T("Copia codice", "Copy code"), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Lit_, Cursor = Cursors.Hand }; Tap(copy, delegate { Copy_(code); copy.Text = Lang.T("Copiato", "Copied"); }); DockPanel.SetDock(copy, Dock.Right); top.Children.Add(copy); top.Children.Add(Tiny_(say, 12)); var t = new TextBlock { FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 12.5, LineHeight = 19, Margin = new Thickness(0, 8, 0, 0), Foreground = Hex("#E5E5EA"), TextWrapping = TextWrapping.Wrap };
        string note = id == "sql" ? "--[^\n]*" : Array.IndexOf(new[] { "py", "python", "bash", "sh", "powershell", "ps1", "yaml", "yml", "ruby", "rb" }, id) >= 0 ? "#[^\n]*" : id == "html" || id == "xml" ? "<!--[\\s\\S]*?-->" : "//[^\n]*|/\\*[\\s\\S]*?\\*/";
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, @"(?<s>""[^""\n]*""|'[^'\n]*')|(?<c>" + note + @")|(?<k>\b(?:import|from|for|foreach|in|if|elif|else|def|return|as|with|not|and|or|while|class|function|const|let|var|new|try|except|catch|finally|public|static|void|int|string|async|await|true|false|True|False|None|null|SELECT|FROM|WHERE|JOIN|ON|GROUP|ORDER|BY|INSERT|INTO|VALUES|UPDATE|SET)\b)|(?<n>\b\d+(?:\.\d+)?\b)|\w+|[\s\S]")) t.Inlines.Add(new Run(m.Value) { Foreground = m.Groups["s"].Success ? Hex("#FFC98A") : m.Groups["c"].Success ? Hex("#7C7C82") : m.Groups["k"].Success ? Lit_ : m.Groups["n"].Success ? Hex("#FF9D94") : Hex("#E5E5EA") });
        return Sheet(Pile(top, t), new Thickness(18, 11, 16, 13));
    }

    // 12. Foto: quelle trovate, tutte insieme. Clic apre, trascinando si portano via
    UIElement PhotosCard(List<string> paths)
    {
        int n = Math.Min(4, paths.Count), more = paths.Count - n; var u = new UniformGrid { Rows = 1, Margin = new Thickness(-3, 2, -3, 8) }; for (int i = 0; i < n; i++)
        {
            var path = paths[i]; bool last = i == n - 1 && more > 0; var b = new Border { Height = n == 2 ? 140 : 102, CornerRadius = new CornerRadius(14), Margin = new Thickness(3, 0, 3, 0), Background = new ImageBrush(Native.Thumbnail(path, 320) ?? Tiny(path)) { Stretch = Stretch.UniformToFill }, Cursor = Cursors.Hand, ToolTip = System.IO.Path.GetFileName(path) + (last ? Lang.T("\nLe altre ", "\nThe other ") + more + Lang.T(" sono nel ripiano", " are on the shelf") : Lang.T("\nClic: apri   Trascina: portala dove vuoi", "\nClick: open   Drag: drop it anywhere")) };
            if (last) b.Child = new Border { CornerRadius = new CornerRadius(14), Background = Hex("#99000000"), Child = Center(Big("+" + (more + 1), 20)) }; Takeable(b, path); u.Children.Add(b);
        }
        return u;
    }
    static BitmapSource Tiny(string path) { try { return Small(path, 320); } catch { return null; } }
    static T Center<T>(T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }

    // 13. Quanto spazio c'e'
    UIElement SpaceCard(string free, string note, double used)
    {
        var g = Cols(Px(86), Star); var ring = new Grid { Width = 68, Height = 68, HorizontalAlignment = HorizontalAlignment.Left }; ring.Children.Add(new Ellipse { Stroke = Hex("#38383A"), StrokeThickness = 8 }); double a = used * Math.PI * 2; var f = new PathFigure { StartPoint = new Point(34, 4) }; f.Segments.Add(new ArcSegment(new Point(34 + 30 * Math.Sin(a), 34 - 30 * Math.Cos(a)), new Size(30, 30), 0, used > .5, SweepDirection.Clockwise, true)); var pg = new PathGeometry(); pg.Figures.Add(f);
        ring.Children.Add(new Path { Data = pg, Stroke = used > .9 ? new SolidColorBrush(Coral) : Lit_, StrokeThickness = 8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); ring.Children.Add(Center(Big(Math.Round(used * 100) + "%", 15))); g.Children.Add(ring); g.Children.Add(Put(Pile(Big(free, 22), Tiny_(note)), 1)); return Sheet(g, new Thickness(16, 12, 16, 12));
    }

    // 14. QR: il link passa al telefono senza mandarselo
    UIElement QrCard(string text, string title, string note)
    {
        var q = Qr.Of(text); int n = q.GetLength(0); double k = 104.0 / n; var geo = new GeometryGroup { FillRule = FillRule.Nonzero }; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (q[y, x]) geo.Children.Add(new RectangleGeometry(new Rect(x * k, y * k, k + .15, k + .15)));
        var g = Cols(Px(142), Star); var tile = new Border { Cursor = Cursors.Hand, ToolTip = Lang.T("Clic: copia l'immagine", "Click: copy the image"), Width = 126, Height = 126, CornerRadius = new CornerRadius(14), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, Child = Center(new Path { Data = geo, Fill = Brushes.Black, Width = 104, Height = 104 }) }; g.Children.Add(tile); var t = Big(title, 18); t.TextWrapping = TextWrapping.Wrap; var s = Tiny_(note, 13); s.TextWrapping = TextWrapping.Wrap; s.Margin = new Thickness(0, 3, 0, 0);
        s.MaxHeight = 56; g.Children.Add(Put(Pile(t, s), 1)); Tap(tile, delegate { var was = s.Text; if (testDir == null) { if (!PutClip(new Clip { Png = QrPng(q) })) return; ownCopy = 0; ClipboardChanged(); } s.Text = Lang.T("Immagine copiata", "Image copied"); Later(1600, delegate { s.Text = was; }); }); return Sheet(g, new Thickness(12, 12, 16, 12));
    }
    static byte[] QrPng(bool[,] q)
    {
        int n = q.GetLength(0), k = 12, m = 4 * k, size = n * k + 2 * m; var v = new DrawingVisual(); using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, size, size)); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (q[y, x]) c.DrawRectangle(Brushes.Black, null, new Rect(m + x * k, m + y * k, k, k)); }
        var r = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = new System.IO.MemoryStream()) { e.Save(f); return f.ToArray(); }
    }

    // 15. Quando deve chiederti qualcosa: si risponde con un clic invece di scrivere
    UIElement AskCard(string[][] options, Action<int> pick)
    {
        bool used = false; var u = new UniformGrid { Columns = options.Length == 3 ? 1 : 2, Margin = new Thickness(-4, 5, -4, 0) }; for (int i = 0; i < options.Length; i++)
        {
            var s = Pile(new TextBlock { Text = options[i][0], FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); if (options[i][1].Length > 0) s.Children.Add(Tiny_(options[i][1], 11.5)); s.Margin = new Thickness(14, 0, 10, 1); int at = i; var b = new Border { Height = options.Length == 3 ? 46 : 52, CornerRadius = new CornerRadius(14), Margin = new Thickness(4, 2, 4, 6), Background = (Brush)host.FindResource("Card"), Child = s, ToolTip = options[i][0] }; Glide(b, Up_);
            Tap(b, delegate { if (used || asking != null) return; used = true; foreach (UIElement x in u.Children) { x.IsHitTestVisible = false; if (x != b) x.Opacity = .4; } b.Background = new SolidColorBrush(LagoonDeep); ((TextBlock)s.Children[0]).Foreground = Lit_; pick(at); }); u.Children.Add(b);
        }
        return u;
    }

}
