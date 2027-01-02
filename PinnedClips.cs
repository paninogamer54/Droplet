// Gli appunti che servono sempre (IBAN, indirizzo, email): fissati restano in testa anche dopo un riavvio. Link e colori copiati si riconoscono.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.Windows.Shapes.Path;

partial class NotchWindow
{
    const int MaxPins = 12; string pinFile; // pinFile: nelle prove
    string PinFile { get { return pinFile ?? (testDir != null ? null : DataFile("fissati.dat")); } }

    // Solo testo, e cifrato da Windows per questo account: un IBAN non deve finire in chiaro su disco
    void LoadPins()
    {
        if (PinFile == null || !File.Exists(PinFile)) return;
        try
        {
            var all = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<string>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(PinFile), null, DataProtectionScope.CurrentUser)));
            foreach (var t in all) if (!string.IsNullOrWhiteSpace(t) && clips.Count < MaxPins) clips.Add(new Clip { Text = t, Key = "t" + t, Pin = true });
        }
        catch { } // copiato da un altro PC: non si puo' aprire
    }
    void SavePins()
    {
        if (PinFile == null) return; var all = new List<string>(); foreach (var c in clips) if (c.Pin) all.Add(c.Text);
        try { if (all.Count == 0) File.Delete(PinFile); else File.WriteAllBytes(PinFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(all)), null, DataProtectionScope.CurrentUser)); } catch { }
    }
    // I fissati stanno in testa nell'ordine in cui li hai fissati; gli altri dal piu' recente
    void PlaceClip(Clip c)
    {
        if (c.Pin && clips.Contains(c)) return; clips.Remove(c); int at = 0; while (at < clips.Count && clips[at].Pin) at++; clips.Insert(at, c);
    }
    void TogglePin(Clip c)
    {
        if (c.Text == null) return; if (!c.Pin && clips.FindAll(delegate(Clip x) { return x.Pin; }).Count >= MaxPins) { Fail(Lang.T("Ne puoi fissare ", "You can pin ") + MaxPins); return; }
        bool on = !c.Pin; c.Pin = false; PlaceClip(c); c.Pin = on; SavePins(); RefreshClips();
    }

    static readonly Regex JustLink = new Regex(@"^(https?://|www\.)[^\s]{4,2000}$", RegexOptions.IgnoreCase), JustColor = new Regex(@"^#?([0-9a-f]{6})$", RegexOptions.IgnoreCase);
    static string LinkOf(string t) { t = (t ?? "").Trim(); Uri u; if (!JustLink.IsMatch(t) || !Uri.TryCreate(t.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + t : t, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https") return null; return u.AbsoluteUri; }
    static Color? ColorOf(string t) { t = (t ?? "").Trim(); var m = JustColor.Match(t); if (!m.Success || !t.StartsWith("#") && Regex.IsMatch(t, @"^\d+$")) return null; int v = Convert.ToInt32(m.Groups[1].Value, 16); return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }

    // Un link si riconosce dal sito, un colore si vede
    bool SpecialFace(Border card, string text)
    {
        var c = ColorOf(text); if (c != null)
        {
            bool light = c.Value.R * .3 + c.Value.G * .59 + c.Value.B * .11 > 150; card.Background = new SolidColorBrush(c.Value);
            card.Child = new TextBlock { Text = text.Trim().ToUpperInvariant(), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = light ? Brushes.Black : Brushes.White, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 8, 11) }; return true;
        }
        var link = LinkOf(text); if (link == null) return false; var u = new Uri(link); var host_ = u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host; var rest = Uri.UnescapeDataString(u.PathAndQuery).Trim('/');
        var sp = new StackPanel { Margin = new Thickness(12, 11, 9, 8) }; sp.Children.Add(new TextBlock { Text = host_, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Lagoon), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 18, 4) });
        if (rest.Length > 0) sp.Children.Add(new TextBlock { Text = rest.Length > 90 ? rest.Substring(0, 90) : rest, FontSize = 11.5, LineHeight = 15.5, MaxHeight = 47, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Color.FromRgb(0xC7, 0xC7, 0xCC)) }); card.Child = sp; return true;
    }

    // I due tastini tondi sulla scheda: compaiono al passaggio. Fissato resta acceso
    Border ClipDot(string icon, double size, string tip, bool on, Action click)
    {
        var p = new Path { Data = Icon(icon), Stretch = Stretch.Uniform, Width = size, Height = size, Fill = new SolidColorBrush(on ? LagoonDeep : Lagoon), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(on ? Lagoon : LagoonDeep), Child = p, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, ToolTip = tip, Opacity = on ? 1 : 0 };
        b.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton != MouseButton.Left) return; e.Handled = true; click(); }; b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; }; return b;
    }
    void ClipDots(Grid g, Clip c)
    {
        if (c.Text == null) return; var dots = new List<Border>(); var pin = ClipDot("PinIcon", 10.5, c.Pin ? Lang.T("Non tenerlo più in testa", "Unpin it") : Lang.T("Tienilo sempre, anche dopo un riavvio", "Keep it forever, even after a restart"), c.Pin, delegate { TogglePin(c); }); pin.VerticalAlignment = VerticalAlignment.Bottom; pin.Margin = new Thickness(0, 0, 14, 6); g.Children.Add(pin); if (!c.Pin) dots.Add(pin);
        var link = LinkOf(c.Text); if (link != null) { var go = ClipDot("OpenIcon", 10, Lang.T("Apri il link", "Open the link"), false, delegate { StepAside(.8); try { launch(link, ""); } catch { Fail(Lang.T("Non si apre il browser", "The browser won't open")); } }); go.Margin = new Thickness(0, 6, 14, 0); g.Children.Add(go); dots.Add(go); }
        g.MouseEnter += delegate { foreach (var d in dots) Fade(d, 1, 110, 0); }; g.MouseLeave += delegate { foreach (var d in dots) Fade(d, 0, 160, 0); };
    }
}
