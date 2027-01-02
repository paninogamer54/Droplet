// Il ritaglio a galla: appena ritagliato lo si tira giu' dalla notch e resta sopra a tutto. Rotellina per la misura, lanciato in alto sparisce.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Point = System.Windows.Point;

partial class NotchWindow
{
    const int MaxFloating = 4;
    BitmapSource fresh; DateTime freshEnd; bool tugging; Point tugAt; // fresh: l'ultimo ritaglio, finche' la notch lo mostra
    readonly System.Collections.Generic.List<Goccia> floating = new System.Collections.Generic.List<Goccia>();
    bool Tuggable { get { return fresh != null && ShotOn && !open && noteIcon == null && captureError == null; } }

    // Un file appena scaricato si prende direttamente dalla notch. Le foto HEIC e WebP con un clic diventano JPG
    string[] ready; bool ReadyHere { get { return ready != null && ShotOn && !open && noteIcon == null && captureError == null; } }
    void FreshFiles(string[] paths) { ready = paths; freshEnd = DateTime.Now.AddSeconds(12); shotUntil = DateTime.Now.AddSeconds(4.5); }
    string ReadyHint { get { return Array.Exists(ready, CanJpg) ? Lang.T("Clic: diventa JPG", "Click: turn it into JPG") : Lang.T("Trascinalo dove ti serve", "Drag it where you need it"); } }
    void ReadyHover() { if (!ReadyHere || !hover || note == ReadyHint) return; note = ReadyHint; RefreshCompact(); }
    void DragReady()
    {
        tugging = false; var n = F<Grid>("Notch"); n.ReleaseMouseCapture(); var paths = Array.FindAll(ready, System.IO.File.Exists); ready = null; shotUntil = DateTime.Now; hover = false; StepAside(1.2); RefreshCompact(); if (paths.Length == 0) { Fail(Lang.T("Quel file non c'è più", "That file is gone")); return; }
        draggingOut = true; try { DragDrop.DoDragDrop(n, new DataObject(DataFormats.FileDrop, paths), DragDropEffects.Copy); } catch { } finally { draggingOut = false; }
    }
    async void ReadyJpg(string[] paths)
    {
        ready = null; shotUntil = DateTime.Now; StepAside(1.2); await ToJpg(paths); var bad = Array.Find(paths, delegate(string p) { return jpgError.ContainsKey(p); }); if (bad != null) { Fail(Lang.T("Non riesco a convertirla", "Can't convert it")); return; }
        var made_ = files.FindAll(delegate(string p) { return visiting.ContainsKey(p) && p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase); }); if (made_.Count == 0) return; var now = made_.GetRange(0, Math.Min(paths.Length, made_.Count)).ToArray();
        Notice(Native.Thumbnail(now[0], 96) as BitmapSource, now.Length > 1 ? now.Length + Lang.T(" foto in JPG", " photos to JPG") : System.IO.Path.GetFileName(now[0]), null); FreshFiles(now);
    }

    void Fresh(BitmapSource img) { fresh = img; freshEnd = DateTime.Now.AddSeconds(9); }
    // Sotto il mouse la notch si sporge un po' (si capisce che li' c'e' qualcosa da tirare) e il ritaglio aspetta
    void KeepFresh() { ReadyHover(); if ((Tuggable || ReadyHere) && hover && DateTime.Now < freshEnd) { var t = DateTime.Now.AddSeconds(.5); if (t > shotUntil) shotUntil = t; Wake(); } }

    void BuildFloat()
    {
        var notch = F<Grid>("Notch");
        notch.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (!Tuggable && !ReadyHere) return; e.Handled = true; tugging = true; tugAt = Where(); notch.CaptureMouse(); };
        notch.PreviewMouseMove += delegate { if (tugging) Tug(Where()); };
        notch.PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (!tugging) return; e.Handled = true; tugging = false; notch.ReleaseMouseCapture(); if (ReadyHere) { var odd = Array.FindAll(ready, CanJpg); if (odd.Length > 0) { ReadyJpg(odd); return; } } Enter(); OpenHere(); };
        notch.LostMouseCapture += delegate { tugging = false; };
    }
    void Tug(Point p)
    {
        if ((p - tugAt).Length < 7) return; if (ReadyHere) { DragReady(); return; } if (fresh == null) return;
        tugging = false; F<Grid>("Notch").ReleaseMouseCapture(); var img = fresh; fresh = null; shotUntil = DateTime.Now; RefreshCompact(); hover = false; StepAside(1.2); Retarget(); Float(img, p);
    }

    // Una copia vera: il ritaglio non deve tenere in memoria tutto lo schermo
    static BitmapSource Own_(BitmapSource img) { var b = new WriteableBitmap(new FormatConvertedBitmap(img, PixelFormats.Bgr32, null, 0)); b.Freeze(); return b; }

    Goccia Float(BitmapSource img, Point at)
    {
        img = Own_(img); double k = PxPerDip, iw = img.PixelWidth / k, ih = img.PixelHeight / k; Goccia g = null;
        g = Born(delegate { floating.Remove(g); }); floating.Add(g); if (floating.Count > MaxFloating) floating[0].Return();
        g.Stretch = .35; g.Body.Fit = true; if (g.Lens != null) g.Lens.Idle = 150;
        // Parte comodo da tenere accanto: mai piu' largo di un terzo di schermo
        double scale = Math.Min(1, Math.Min(Floor.Width * .32 / iw, Floor.Height * .42 / ih)), least = Math.Min(scale, Math.Max(70 / iw, 44 / ih)), most = Math.Max(scale, Math.Min(4, Math.Min(Floor.Width * .9 / iw, Floor.Height * .9 / ih)));
        Action fit = delegate { double gw = iw * scale + 14, gh = ih * scale + 14; g.Body.Size(gw, gh, Math.Min(20, Math.Min(gw, gh) * .3)); };
        var pic = new Image { Source = img, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        var x = Cross(delegate { g.Return(); }); x.Margin = new Thickness(0, 6, 6, 0);
        var face = new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeAll }; face.Children.Add(pic); face.Children.Add(x);
        g.Put(g.Body, face, 0, 0); fit();
        face.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; g.Hold(Where()); };
        face.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; g.Return(); } };
        face.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            e.Handled = true; double was = scale; scale = Math.Max(least, Math.Min(most, scale * Math.Pow(1.0012, e.Delta))); if (Math.Abs(scale - 1) < .035) scale = 1; fit(); // vicino alla misura vera ci si ferma li': e' nitido
            var p = Where(); double z = scale / was; if (!g.Held) g.Body.Go(p.X + (g.Body.X.Target - p.X) * z, p.Y + (g.Body.Y.Target - p.Y) * z, 230, 23); Flow();
        };
        g.Hover = delegate(bool on) { Fade(x, on ? 1 : 0, on ? 110 : 180, 0); };
        g.Body.X.X = Middle + Math.Max(-60, Math.Min(60, at.X - Middle)); g.Body.X.Target = g.Body.X.X; g.Hold(new Point(at.X, at.Y)); g.Grab(new Vector(0, 18)); return g;
    }
}
