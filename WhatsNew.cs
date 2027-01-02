// Dopo un aggiornamento la notch si allunga una volta sola e racconta cosa c'e' di nuovo, cosa e' migliorato e cosa e' stato corretto.
// Le parole sono quelle di CHANGELOG.md, messo dentro il programma: funziona anche senza internet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

partial class NotchWindow
{
    const double NewsH = 300; bool telling;
    static string ChangeLog() { using (var s = typeof(NotchWindow).Assembly.GetManifestResourceStream(Lang.En ? "CHANGELOG.en.md" : "CHANGELOG.md")) { if (s == null) return ""; using (var r = new StreamReader(s)) return r.ReadToEnd(); } }

    // Gruppo ("Nuovo"), titolo e testo di ogni voce di quella versione
    static List<string[]> NewsOf(string log, string version)
    {
        var l = new List<string[]>(); string group = Lang.T("Nuovo", "New"); bool mine = false;
        foreach (var raw in log.Replace("\r", "").Split('\n'))
        {
            if (raw.StartsWith("## ")) { mine = Regex.IsMatch(raw, "^## " + Regex.Escape(version) + @"\b(?!\.)"); continue; } if (!mine) continue;
            if (raw.StartsWith("### ")) { group = raw.Substring(4).Trim(); continue; } if (!raw.StartsWith("- ")) continue;
            var m = Regex.Match(raw, @"^- (?:\*\*(.+?):?\*\*:?\s*)?(.+)$"); if (!m.Success) continue; var t = m.Groups[1].Value; if (t == "Corretto" || t == "Fixed") { l.Add(new[] { t, "", Said(m.Groups[2].Value) }); continue; } l.Add(new[] { group, t, Said(m.Groups[2].Value) });
        }
        return l;
    }
    static string Said(string s) { s = s.Replace("`", "").Trim(); return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }

    // Solo a chi aggiorna: chi la apre per la prima volta ha gia' il suo giro
    bool JustUpdated { get { return prefs["versione.vista"] != Version && NewsOf(ChangeLog(), Version).Count > 0; } }
    async void TellNews(bool asked = false)
    {
        prefs["versione.vista"] = Version; var news = NewsOf(ChangeLog(), Version); if (news.Count == 0) return; if (!asked) { await System.Threading.Tasks.Task.Delay(1200); for (int i = 0; i < 1200 && !Calm_; i++) await System.Threading.Tasks.Task.Delay(1000); if (!Calm_) return; }
        OfferSay(Lang.T("Ora hai Droplet ", "You now have Droplet ") + Version, Lang.T("Ecco cosa è cambiato", "Here's what changed"), Lang.T("Ho capito", "Got it"), Lang.T("Tutte le versioni", "All versions"), CloseOffer, delegate { CloseOffer(); try { launch("https://github.com/paninogamer54/Droplet/blob/main/" + (Lang.En ? "CHANGELOG.en.md" : "CHANGELOG.md"), ""); } catch { } }, NewsList(news));
        offeredAt = DateTime.Now; LeaveOffer(offeredAt, 45);
    }

    UIElement NewsList(List<string[]> news)
    {
        var list = new StackPanel { Margin = new Thickness(18, 0, 18, 14) }; string group = null;
        foreach (var n in news)
        {
            if (n[0] != group) { group = n[0]; var tint = group == "Corretto" || group == "Fixed" ? Color.FromRgb(0xC7, 0xC7, 0xCC) : group == "Migliorato" || group == "Improved" ? Amber : Lagoon; list.Children.Add(new TextBlock { Text = group, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(tint), Margin = new Thickness(0, list.Children.Count == 0 ? 0 : 12, 0, 5) }); }
            var t = new TextBlock { FontSize = 13, LineHeight = 18.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7), Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE2, 0xE7)) };
            if (n[1].Length > 0) t.Inlines.Add(new Run(n[1] + "  ") { FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }); t.Inlines.Add(new Run(n[2])); list.Children.Add(t);
        }
        var v = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Margin = new Thickness(0, OfferH - 8, 0, 6) };
        v.ScrollChanged += delegate { bool more = v.ScrollableHeight - v.VerticalOffset > 2; if (more != (v.OpacityMask != null)) v.OpacityMask = more ? below : null; };
        v.PreviewMouseWheel += delegate(object s, System.Windows.Input.MouseWheelEventArgs e) { e.Handled = true; v.ScrollToVerticalOffset(v.VerticalOffset - e.Delta * .5); offeredAgain = DateTime.Now; }; return v;
    }
    DateTime offeredAgain; // sta leggendo: il tempo per ritirarsi riparte
}
