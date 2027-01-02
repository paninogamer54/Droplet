// Prove della finestra delle impostazioni (--test <cartella> 30): vera sullo schermo, con un mouse finto. DROPLET_SFONDO: l'immagine da metterle dietro.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;

partial class NotchWindow
{
    static void Tap(UIElement e) { foreach (var r in new[] { UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent }) e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = r }); }
    async Task TestSettings()
    {
        var wall = Environment.GetEnvironmentVariable("DROPLET_SFONDO"); var what = Environment.GetEnvironmentVariable("DROPLET_COSA") ?? "fp"; var s = Grab.Screen; double k = PxPerDip;
        var mouse = new Point(s.Width / k / 2, 700); bool down = false; where = delegate { return mouse; }; pressed = delegate { return down; }; Left = (s.Width / k - HostW) / 2; Top = 0; cursor = delegate { return new Point(mouse.X - Left, mouse.Y); };
        var g0 = new Grid { Background = Brushes.White }; if (wall != null) { var img = new BitmapImage(); img.BeginInit(); img.StreamSource = new MemoryStream(File.ReadAllBytes(wall)); img.EndInit(); g0.Children.Add(new Image { Source = img, Stretch = Stretch.UniformToFill }); } else g0.Children.Add(Page_(false));
        var bg = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, Left = 0, Top = 0, Width = s.Width / k, Height = s.Height / k, Content = g0 }; bg.Show(); SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); SetWindowPos(new WindowInteropHelper(bg).Handle, hwnd, 0, 0, 0, 0, 0x13);
        var half = new Int32Rect(s.Width / 2 - 300, 0, s.Width / 2 + 300, 660); Func<string, Task> snap = async delegate(string n) { var b = await Task.Run(delegate { Grab.DwmFlush(); return Grab.Image(half); }); var t_ = Task.Run(delegate { var e = new JpegBitmapEncoder { QualityLevel = 93 }; e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path_(testDir, n + ".jpg"))) e.Save(f); }); if (!n.StartsWith("f")) await t_; };
        var gaps = new List<double>(); TimeSpan p0 = TimeSpan.Zero; EventHandler tick = delegate(object o, EventArgs e) { var at = ((RenderingEventArgs)e).RenderingTime; if (at == p0) return; if (p0 != TimeSpan.Zero) gaps.Add((at - p0).TotalMilliseconds); p0 = at; };
        Action<string> told = delegate(string n) { gaps.Sort(); if (gaps.Count > 4) log.AppendLine(n + ": " + gaps.Count + " fotogrammi, mediana " + gaps[gaps.Count / 2].ToString("0.0") + " ms, 95% " + gaps[gaps.Count * 95 / 100].ToString("0.0") + ", peggiore " + gaps[gaps.Count - 1].ToString("0.0")); gaps.Clear(); p0 = TimeSpan.Zero; };
        Func<string, Setting> named = delegate(string n) { return settings.Find(delegate(Setting x) { return x.Name == n; }); };
        try
        {
            await Task.Delay(300); SelectPage("Timer"); { var me = System.Diagnostics.Process.GetCurrentProcess(); log.AppendLine("memoria prima " + me.PrivateMemorySize64 / 1048576 + " MB"); }
            if (what == "l") // con la tastiera vera: si scrive solo se davanti c'e' davvero la finestra
            {
                var front = Native.GetForegroundWindow(); OpenSettings(1); await Task.Delay(1100); bool mine = Native.GetForegroundWindow() == stageHwnd; Check("appena aperta la tastiera e' sua", mine && panel.Find.IsKeyboardFocused);
                WatchForeground(); await Task.Delay(700); await snap("l-notch"); Check("con la finestra aperta la notch resta, normale: " + w.X + "x" + h.X, !fullscreen && !maximized && h.X == 30 && w.X == 180 && F<Grid>("Notch").Visibility == Visibility.Visible);
                Action<byte[]> keys_ = delegate(byte[] t) { string app, id; Front.Describe(Native.GetForegroundWindow(), out app, out id); if (Native.GetForegroundWindow() != stageHwnd) { log.AppendLine("davanti c'e' " + app); return; } foreach (var c in t) { keybd_event(c, 0, 0, UIntPtr.Zero); keybd_event(c, 0, 2, UIntPtr.Zero); } };
                keys_(new byte[] { 0x54, 0x49, 0x4D, 0x45, 0x52 }); await Task.Delay(400); Check("scrivendo cerca: " + panel.Find.Text + ", " + panel.Title.Text, panel.Find.Text == "timer" && panel.Title.Text == "Trovate"); keys_(new byte[] { 0x1B }); await Task.Delay(300); Check("Esc svuota", SettingsOpen && panel.Find.Text == ""); keys_(new byte[] { 0x28 }); await Task.Delay(300); Check("freccia: gruppo dopo", settingsGroup == 2); keys_(new byte[] { 0x1B }); await Until(delegate { return panel == null; }, 3000); Check("Esc chiude", panel == null); await Task.Delay(200); Check("la tastiera torna a chi l'aveva", Native.GetForegroundWindow() == front);
                return;
            }
            if (what == "m")
            {
                Func<string> ram = delegate { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); var me = System.Diagnostics.Process.GetCurrentProcess(); return me.PrivateMemorySize64 / 1048576 + " (in uso " + me.WorkingSet64 / 1048576 + ", oggetti " + GC.GetTotalMemory(true) / 1048576 + ")"; };
                log.AppendLine("prima " + ram()); for (int i = 0; i < 2; i++) { var d = Born(delegate { }); d.Body.Size(200, 60, 21); d.Body.Go(900, 400, 110, 16); await Task.Delay(1000); d.Return(); await Until(delegate { return gocce.Count == 0; }, 3000); log.AppendLine("goccia piccola: " + ram()); }
                var weak = new List<WeakReference>(); for (int i = 0; i < 9; i++) { OpenSettings(0); weak.Add(new WeakReference(panel.Face)); await Task.Delay(900); for (int j = 0; j < 7; j++) { ShowSettings(j); await Task.Delay(120); } var o = ram(); CloseSettings(); await Until(delegate { return panel == null; }, 3000); await Task.Delay(400); log.AppendLine("aperta " + o + ", chiusa " + ram() + ", finestre ancora vive " + weak.FindAll(delegate(WeakReference x) { return x.IsAlive; }).Count); }
                return;
            }
            for (int go = 0; go < 2; go++)
            {
                bool film = go == 0 && what.Contains("f"); mouse = new Point(Middle + 214, 72); SetOpen(true); await Task.Delay(700); if (!film) CompositionTarget.Rendering += tick; var sw = System.Diagnostics.Stopwatch.StartNew(); F<Button>("TabSettings").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                if (film) for (int i = 0; i < 62; i++) { await snap("f1-" + i.ToString("000") + "-" + sw.ElapsedMilliseconds); } await Until(delegate { return !flowing && panel != null && panel.Wide && !open && page == "Timer"; }, 3000);
                if (!film) { log.AppendLine("aperta in " + sw.ElapsedMilliseconds + " ms"); CompositionTarget.Rendering -= tick; told("apertura"); }
                Check("la finestra e' aperta e la notch e' chiusa", SettingsOpen && panel.Wide && !open && page == "Timer"); double x = panel.Drop.Body.X.X - panel.W / 2; log.AppendLine("finestra " + panel.W + "x" + panel.H + " a " + x + "," + (panel.Drop.Body.Y.X - panel.H / 2) + ", vetro: " + panel.Drop.State()); Check("sta a destra della notch", x > Middle + 90);
                if (go == 0) { await Task.Delay(250); await snap("p0"); }
                if (go == 1 && what.Contains("p"))
                {
                    for (int i = 1; i < GroupNames.Length; i++) { ShowSettings(i); await Task.Delay(480); await snap("p" + i); }
                    ShowSettings(0); await Task.Delay(400); Tap(named("Come si apre").Row); await Task.Delay(500); await snap("q-scelta"); var list = (StackPanel)((StackPanel)named("Come si apre").Row.Child).Children[1]; Tap(list.Children[2]); await Task.Delay(600); Check("scelto: solo con un clic, e la riga si richiude", prefs["apertura"] == "clic" && list.Height < 2); prefs["apertura"] = null;
                    bool before = prefs.On("assottiglia"); Tap(named("Si assottiglia").Row); await Task.Delay(300); Check("l'interruttore scatta", prefs.On("assottiglia") != before); Tap(named("Si assottiglia").Row); Check("e torna", prefs.On("assottiglia") == before);
                    ShowSettings(2); await Task.Delay(300); Tap(named("Foto rapida").Row); await Task.Delay(400); var keys = (StackPanel)((StackPanel)named("Foto rapida").Row.Child).Children[1]; Tap(keys.Children[1]); await Task.Delay(500); Check("tasti scelti: " + shotKey.Name, shotKey.Name == "Ctrl+Alt+C" && prefs["scorciatoia.foto"] == "Ctrl+Alt+C"); await snap("q-tasti");
                    panel.Find.Text = "micro"; await Task.Delay(300); await snap("q-cerca"); Check("cercando micro si trovano: " + Found("micro").Count, Found("micro").Count >= 3 && named("Muto rapido").Row != null); panel.Find.Text = "zzz"; await Task.Delay(200); await snap("q-niente"); panel.Find.Text = ""; await Task.Delay(300); Check("e si torna al gruppo di prima", settingsGroup == 2 && panel.Title.Text == "Cattura");
                    ShowSettings(5); await Task.Delay(300); Tap(named("Timer").Row); Check("sezione nascosta", Array.IndexOf(Pages, "Timer") < 0); Tap(named("Timer").Row); Check("e di nuovo visibile", Array.IndexOf(Pages, "Timer") >= 0); SelectPage("Timer");
                    OpenSettings(4, named("AI sul testo")); await Task.Delay(250); await snap("q-lampeggia");
                    ShowSettings(6); mouse = new Point(x + 100, 500); await Task.Delay(700); await snap("q-info");
                    var cpu = System.Diagnostics.Process.GetCurrentProcess(); ShowSettings(0); await Task.Delay(900); int f0 = flowed; var c0 = cpu.TotalProcessorTime; await Task.Delay(2000); cpu.Refresh(); GC.Collect(); cpu.Refresh(); log.AppendLine("da ferma: processore " + ((cpu.TotalProcessorTime - c0).TotalMilliseconds / 2000 * 100 / Environment.ProcessorCount).ToString("0.00") + "%, memoria " + cpu.PrivateMemorySize64 / 1048576 + " MB"); Check("da ferma non ridisegna", flowed == f0);
                    mouse = new Point(x + 400, 40); down = true; panel.Drop.Hold(mouse); CompositionTarget.Rendering += tick; for (int i = 0; i < 60; i++) { mouse = new Point(x + 400 - i * 12, 40 + i * 4); await Task.Delay(8); } CompositionTarget.Rendering -= tick; told("trascinata"); down = false; await Until(delegate { return !flowing; }, 3000); await snap("q-spostata"); Check("resta dove la lasci", SettingsOpen && Math.Abs(panel.Drop.Body.X.X - panel.W / 2 - (x - 708)) < 60); mouse = new Point(300, 900);
                }
                sw.Restart(); if (!film) CompositionTarget.Rendering += tick; CloseSettings(); if (film) for (int i = 0; i < 44; i++) await snap("f2-" + i.ToString("000") + "-" + sw.ElapsedMilliseconds); await Until(delegate { return panel == null; }, 3000); if (!film) { CompositionTarget.Rendering -= tick; told("chiusura"); log.AppendLine("chiusa in " + sw.ElapsedMilliseconds + " ms"); } Check("rientrata nella notch", panel == null && gocce.Count == 0 && !SettingsOpen); await Task.Delay(700);
            }
            mouse = new Point(Middle, 60); SetOpen(true); await Task.Delay(300); SelectPage("Settings"); lastStep = DateTime.Now; await Task.Delay(300); await snap("r-notch"); StepPage(-1); await Task.Delay(700); Check("passando con la rotellina non si apre", panel == null); StepPage(1); await Task.Delay(1300); Check("fermandosi si'", SettingsOpen); CloseSettings(); await Until(delegate { return panel == null; }, 3000); await Task.Delay(300);
        }
        finally { bg.Close(); }
    }
}
