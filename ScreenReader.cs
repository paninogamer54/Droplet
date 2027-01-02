// Cosa c'e' sullo schermo e dove: i pulsanti veri, chiesti a Windows, e le parole lette dall'immagine.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class Cosa { public string Id, Kind, Name; public Rect Box; public bool Page, Away, Secret; } // Page: dentro una pagina web. Away: c'e' ma bisogna scorrere. Secret: ci si scrive una password // Box in pixel dello schermo

static class Occhi
{
    delegate bool Each(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [StructLayout(LayoutKind.Sequential)] struct Gui { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Move, Caret; public Native.RECT Rc; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread, ref Gui g);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Native.POINT p);

    static readonly object one = new object(); // una domanda alla volta
    public static string Error; public static long Took; // per le prove
    // Le app possono metterci tanto a rispondere, o non rispondere affatto: si lavora a parte e si aspetta solo fino a un certo punto
    static Task<T> Apart<T>(Func<T> f, int ms, T otherwise)
    {
        var done = new TaskCompletionSource<T>(); var t = new Thread(delegate() { T v = otherwise; try { lock (one) v = f(); } catch (Exception e) { Error = e.ToString(); } done.TrySetResult(v); }) { IsBackground = true, Name = "Occhi" };
        t.SetApartmentState(ApartmentState.MTA); t.Start(); Task.Delay(ms).ContinueWith(delegate { done.TrySetResult(otherwise); }); return done.Task;
    }

    // ---------- Dov'e' il testo selezionato ----------

    public static Task<Rect> Selection(IntPtr window, int ms) { Lines = new List<Rect>(); held = null; return Apart(delegate { return Selected(window); }, ms, Rect.Empty); }
    public static volatile List<Rect> Lines = new List<Rect>(); static TextPatternRange held; // le righe della selezione, in pixel, e la selezione stessa: resta valida anche se la pagina scorre
    static List<Rect> Rows(TextPatternRange r)
    {
        var l = new List<Rect>(); foreach (var x in r.GetBoundingRectangles())
        {
            if (x.Width <= 0 || x.Height <= 0) continue; int n = l.Count - 1; // i pezzi di una stessa riga diventano uno
            if (n >= 0 && Math.Min(l[n].Bottom, x.Bottom) - Math.Max(l[n].Top, x.Top) > .6 * Math.Min(l[n].Height, x.Height)) l[n] = Rect.Union(l[n], x); else l.Add(x);
        }
        return l;
    }
    public static Task<List<Rect>> Again(int ms) { return Apart<List<Rect>>(delegate { var r = held; return r == null ? null : Rows(r); }, ms, null); }
    // Dove sta il testo appena incollato: finisce al cursore. Se li' c'e' scritto altro non si indovina
    public static Task<List<Rect>> Landed(string text, int ms)
    {
        return Apart<List<Rect>>(delegate
        {
            var want = Bare(text); if (want.Length == 0) return null; var e = AutomationElement.FocusedElement;
            for (int i = 0; i < 4 && e != null; i++, e = TreeWalker.ControlViewWalker.GetParent(e))
            {
                object o; if (!e.TryGetCurrentPattern(TextPattern.Pattern, out o)) continue; var s = ((TextPattern)o).GetSelection(); if (s.Length == 0) continue;
                foreach (int len in new[] { text.Trim().Replace("\r\n", "\n").Length, text.Trim().Length, text.Length })
                {
                    var r = s[0].Clone(); r.MoveEndpointByRange(TextPatternRangeEndpoint.Start, r, TextPatternRangeEndpoint.End); r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -len);
                    var got = Bare(r.GetText(want.Length * 2 + 200)); int same = 0; while (same < Math.Min(got.Length, want.Length) && got[got.Length - 1 - same] == want[want.Length - 1 - same]) same++;
                    if (same >= want.Length * .9) return Rows(r);
                }
            }
            return null;
        }, ms, null);
    }
    static string Bare(string t) { var b = new System.Text.StringBuilder(); foreach (var c in t) if (!char.IsWhiteSpace(c) && c != '\u200B' && c != '\uFFFC') b.Append(c); return b.ToString(); }
    // Un browser appena aperto non sa ancora dire dove sta il testo: si sveglia alla prima domanda. Si insiste un poco, chiedendo alla pagina e non a chi ha la tastiera, che intanto siamo noi
    public static Task<Rect> InPage(IntPtr window, int ms)
    {
        return Apart(delegate
        {
            if (!Browser(window)) return Rect.Empty; var until = DateTime.UtcNow.AddMilliseconds(ms - 200);
            while (DateTime.UtcNow < until)
            {
                try
                {
                    foreach (AutomationElement d in AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)))
                    {
                        object o; if (d.Current.IsOffscreen || !d.TryGetCurrentPattern(TextPattern.Pattern, out o)) continue; var s = ((TextPattern)o).GetSelection(); if (s.Length == 0) continue;
                        var rows = Rows(s[0]); var all = Rect.Empty; foreach (var r in rows) all.Union(r); if (!all.IsEmpty && all.Width > 3) { held = s[0]; Lines = rows; return all; }
                    }
                }
                catch { }
                Thread.Sleep(90);
            }
            return Rect.Empty;
        }, ms, Rect.Empty);
    }
    static Rect Selected(IntPtr window)
    {
        try
        {
            var e = AutomationElement.FocusedElement;
            for (int i = 0; i < 4 && e != null; i++, e = TreeWalker.ControlViewWalker.GetParent(e))
            {
                object o; if (!e.TryGetCurrentPattern(TextPattern.Pattern, out o)) continue;
                var s = ((TextPattern)o).GetSelection(); if (s.Length == 0) continue; var all = Rect.Empty;
                var rows = Rows(s[0]); foreach (var r in rows) all.Union(r);
                if (!all.IsEmpty) { held = s[0]; Lines = rows; return all; }
            }
        }
        catch { }
        int pid; var g = new Gui { Size = Marshal.SizeOf(typeof(Gui)) }; // le app vecchie dicono almeno dov'e' il cursore
        if (GetGUIThreadInfo(GetWindowThreadProcessId(window, out pid), ref g) && g.Caret != IntPtr.Zero)
        {
            var p = new Native.POINT { X = g.Rc.Left, Y = g.Rc.Top }; ClientToScreen(g.Caret, ref p); int hh = g.Rc.Bottom - g.Rc.Top; if (hh > 4 && hh < 200) return new Rect(p.X, p.Y, 2, hh);
        }
        return Rect.Empty;
    }

    // ---------- Cosa si puo' premere ----------

    static readonly ControlType[] Kinds = { ControlType.Button, ControlType.MenuItem, ControlType.Hyperlink, ControlType.CheckBox, ControlType.RadioButton, ControlType.ComboBox, ControlType.Edit, ControlType.ListItem, ControlType.TabItem, ControlType.TreeItem, ControlType.SplitButton, ControlType.Slider, ControlType.DataItem };
    static readonly string[] Names = { "pulsante", "voce di menu", "link", "casella", "opzione", "elenco a discesa", "campo di testo", "voce", "scheda", "voce", "pulsante", "cursore", "riga" };

    public static Task<List<Cosa>> Things(IntPtr front, Rect screen, int ms)
    {
        var some = new List<Cosa>(); // se scade il tempo si tiene quello trovato fin li'
        return Apart<List<Cosa>>(delegate { Look(front, screen, some); return null; }, ms, null).ContinueWith(delegate(Task<List<Cosa>> t) { lock (some) return new List<Cosa>(some); });
    }
    static void Look(IntPtr front, Rect screen, List<Cosa> into)
    {
        int pid, me; GetWindowThreadProcessId(front, out pid); me = System.Diagnostics.Process.GetCurrentProcess().Id; var tops = new List<IntPtr>(); bool above = true;
        // Davanti alla finestra in uso ci sono i suoi menu aperti
        EnumWindows(delegate(IntPtr h, IntPtr p)
        {
            if (h == front) { above = false; return true; } int q; if (!above || !IsWindowVisible(h)) return true; GetWindowThreadProcessId(h, out q); int cloak; Native.RECT r;
            if (q == pid && q != me && DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak == 0 && Native.GetWindowRect(h, out r) && r.Right - r.Left > 20 && r.Bottom - r.Top > 20) tops.Add(h);
            return true;
        }, IntPtr.Zero);
        tops.Add(front); var bar = FindWindow("Shell_TrayWnd", null); if (bar != IntPtr.Zero && !tops.Contains(bar)) tops.Add(bar);
        var any = new List<System.Windows.Automation.Condition>(); foreach (var k in Kinds) any.Add(new PropertyCondition(AutomationElement.ControlTypeProperty, k));
        var what = new AndCondition(new OrCondition(any.ToArray()), new PropertyCondition(AutomationElement.IsOffscreenProperty, false), new PropertyCondition(AutomationElement.IsEnabledProperty, true));
        var c = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.None };
        foreach (var p in new[] { AutomationElement.NameProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.HelpTextProperty, AutomationElement.IsOffscreenProperty, AutomationElement.IsPasswordProperty, TogglePattern.ToggleStateProperty, SelectionItemPattern.IsSelectedProperty }) c.Add(p);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var h in tops)
        {
            Took = clock.ElapsedMilliseconds;
            AutomationElementCollection got; AutomationElement root; var sheet = Rect.Empty; try { root = AutomationElement.FromHandle(h); } catch (Exception e) { Error = e.ToString(); continue; }
            // I browser non dicono cosa c'e' nella pagina finche' qualcuno non lo chiede: la prima volta bisogna aspettare un attimo
            if (h == front && Browser(h)) { sheet = Page(root, c, any, screen, into); }
            try { using (c.Activate()) got = root.FindAll(TreeScope.Descendants, what); } catch (Exception e) { Error = e.ToString(); continue; }
            lock (into) foreach (AutomationElement e in got)
            {
                var b = e.Cached.BoundingRectangle; if (b.IsEmpty || b.Width < 4 || b.Height < 4) continue; b.Intersect(screen); if (b.IsEmpty || b.Width < 4 || b.Height < 4) continue; if (!sheet.IsEmpty && sheet.Contains(new Point(b.X + b.Width / 2, b.Y + b.Height / 2))) continue; // quelle della pagina ci sono gia'
                string name, kind; if (!Say(e, out name, out kind)) continue;
                if (into.Exists(delegate(Cosa x) { return x.Name == name && Math.Abs(x.Box.X - b.X) < 6 && Math.Abs(x.Box.Y - b.Y) < 6; })) continue;
                into.Add(new Cosa { Kind = kind, Name = name, Box = b, Secret = e.Cached.IsPassword }); if (into.Count >= 260) return;
            }
        }
    }

    static bool Say(AutomationElement e, out string name, out string kind)
    {
        kind = null; name = (e.Cached.Name ?? "").Trim(); if (name.Length == 0) name = (e.Cached.HelpText ?? "").Trim(); if (name.Length == 0 && e.Cached.IsPassword) name = "Password"; if (name.Length == 0) return false;
        name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", " "); if (name.Length > 60) name = name.Substring(0, 60) + "…";
        kind = Names[Math.Max(0, Array.IndexOf(Kinds, e.Cached.ControlType))]; var on = e.GetCachedPropertyValue(TogglePattern.ToggleStateProperty, true); if (on is ToggleState) kind += (ToggleState)on == ToggleState.On ? " acceso" : " spento";
        else if (e.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty, true) as bool? == true) kind += " già scelta";
        return true;
    }
    static bool Browser(IntPtr h) { var s = new StringBuilder(64); Native.GetClassName(h, s, 64); var n = s.ToString(); return n.StartsWith("Chrome_WidgetWin") || n.StartsWith("Mozilla"); }

    // Il contenuto della pagina web, compreso quello che si raggiunge scorrendo. Restituisce il riquadro della pagina
    static Rect Page(AutomationElement root, CacheRequest c, List<System.Windows.Automation.Condition> any, Rect screen, List<Cosa> into)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew(); var sheet = Rect.Empty; AutomationElementCollection got = null; int had = -1;
        while (clock.ElapsedMilliseconds < 4000)
        {
            try
            {
                AutomationElement doc = null; double most = 0; foreach (AutomationElement d in root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document))) { var q = d.Current; var r = q.BoundingRectangle; if (q.IsOffscreen || r.IsEmpty) continue; r.Intersect(screen); if (!r.IsEmpty && r.Width * r.Height > most) { most = r.Width * r.Height; doc = d; sheet = r; } }
                if (doc != null) { using (c.Activate()) got = doc.FindAll(TreeScope.Descendants, new OrCondition(any.ToArray())); if (got.Count > 2 && got.Count == had) break; had = got.Count; } // due volte lo stesso numero: ha finito di arrivare
            }
            catch (Exception e) { Error = e.ToString(); }
            Thread.Sleep(180);
        }
        if (got == null) return sheet; int away = 0;
        lock (into) foreach (AutomationElement e in got)
        {
            var b = e.Cached.BoundingRectangle; if (b.IsEmpty || b.Width < 4 || b.Height < 4 || b.Right < sheet.Left + 4 || b.X > sheet.Right - 4) continue; string name, kind; if (!Say(e, out name, out kind)) continue; var seen = b; seen.Intersect(sheet); bool far = seen.IsEmpty || seen.Height < Math.Min(10, b.Height * .5);
            if (far && (++away > 110 || b.Y < sheet.Top && b.Bottom > sheet.Top - 4) || !far && e.Cached.IsOffscreen && b.Height > sheet.Height) continue; if (into.Exists(delegate(Cosa x) { return x.Name == name && Math.Abs(x.Box.X - b.X) < 6 && Math.Abs(x.Box.Y - b.Y) < 6; })) continue;
            into.Add(new Cosa { Kind = kind, Name = name, Box = far ? b : seen, Page = true, Away = far, Secret = e.Cached.IsPassword }); if (into.Count >= 300) break;
        }
        return sheet;
    }
    // Appena si apre la chat davanti a un browser: cosi' quando serve la pagina e' gia' pronta a rispondere
    public static void Wake(IntPtr h) { if (h != IntPtr.Zero && Browser(h)) Apart(delegate { AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)); return 0; }, 3000, 0); }

    // Le parole che si vedono: servono nelle app che non dicono cosa contengono
    public static async Task<List<Cosa>> Words(BitmapSource img)
    {
        var l = new List<Cosa>(); var engine = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (engine == null) return l; int w = 0, h = 0; double k = 1;
        var px = await Task.Run(delegate
        {
            k = Math.Max(img.PixelWidth, img.PixelHeight) * 1.5 <= Windows.Media.Ocr.OcrEngine.MaxImageDimension ? 1.5 : 1; var b = new FormatConvertedBitmap(k > 1 ? new TransformedBitmap(img, new ScaleTransform(k, k)) : img, PixelFormats.Bgr32, null, 0);
            w = b.PixelWidth; h = b.PixelHeight; var d = new byte[w * h * 4]; b.CopyPixels(d, w * 4, 0); for (int i = 3; i < d.Length; i += 4) d[i] = 255; return d;
        });
        var writer = new Windows.Storage.Streams.DataWriter(); writer.WriteBytes(px);
        using (var bmp = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(), Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, w, h, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))
        {
            var r = await NotchWindow.Await(engine.RecognizeAsync(bmp));
            foreach (var line in r.Lines)
            {
                // Due scritte lontane sulla stessa riga sono due cose diverse
                var all = Rect.Empty; var t = new StringBuilder(); Action end = delegate { if (t.Length > 1 && !all.IsEmpty) l.Add(new Cosa { Kind = "scritta", Name = t.Length > 60 ? t.ToString(0, 60) + "…" : t.ToString(), Box = all }); all = Rect.Empty; t.Clear(); };
                foreach (var q in line.Words) { var b = new Rect(q.BoundingRect.X / k, q.BoundingRect.Y / k, q.BoundingRect.Width / k, q.BoundingRect.Height / k); if (!all.IsEmpty && b.X - all.Right > b.Height * 1.6) end(); all.Union(b); if (t.Length > 0) t.Append(' '); t.Append(q.Text); }
                end();
            }
        }
        return l;
    }
}
