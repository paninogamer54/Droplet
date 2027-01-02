// Le foto HEIC e WebP del ripiano diventano JPG con un clic. L'originale resta dov'e'.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WI = Windows.Graphics.Imaging;

partial class NotchWindow
{
    static readonly HashSet<string> Odd = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".heic", ".heif", ".hif", ".webp" };
    readonly HashSet<string> converting = new HashSet<string>(); readonly Dictionary<string, string> jpgError = new Dictionary<string, string>();
    readonly HashSet<string> made = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // fatti da noi: non sono download
    static bool CanJpg(string p) { try { return Odd.Contains(System.IO.Path.GetExtension(p)) && File.Exists(p); } catch { return false; } }

    UIElement JpgBadge(string path)
    {
        bool busy = converting.Contains(path); string error; jpgError.TryGetValue(path, out error);
        var word = new TextBlock { Text = busy ? "…" : error != null ? Lang.T("Errore", "Error") : "JPG", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(error != null ? Coral : Lagoon), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Child = word, Height = 20, MinWidth = 34, Padding = new Thickness(7, 0, 7, 1), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(error != null ? CoralDeep : LagoonDeep), BorderBrush = new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x18)), BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 3, 0), Cursor = Cursors.Hand, ToolTip = error ?? Lang.T("Converti in JPG. L'originale resta dov'è", "Convert to JPG. The original stays where it is") };
        if (error == null && !busy)
        {
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(Lagoon); word.Foreground = new SolidColorBrush(LagoonDeep); };
            b.MouseLeave += delegate { b.Background = new SolidColorBrush(LagoonDeep); word.Foreground = new SolidColorBrush(Lagoon); };
        }
        b.MouseDown += delegate(object s, MouseButtonEventArgs e) { if (e.ChangedButton != MouseButton.Left) return; e.Handled = true; var t = ToJpg(new[] { path }); };
        return b;
    }

    async Task ToJpg(string[] paths)
    {
        var todo = Array.FindAll(paths, delegate(string p) { return CanJpg(p) && !converting.Contains(p); });
        foreach (var p in todo) { converting.Add(p); jpgError.Remove(p); }
        RefreshShelf();
        foreach (var p in todo)
        {
            string to = null, why = null; var from = p;
            try { to = await Task.Run(delegate { return Jpg(from); }); }
            catch (Exception e) { why = e.HResult == unchecked((int)0x88982F50) || e.HResult == unchecked((int)0xC00D5212) ? Lang.T("Windows non la riconosce: o è rovinata, o manca l'estensione HEVC del Microsoft Store", "Windows can't read it: it's damaged, or the HEVC extension from the Microsoft Store is missing") : e is UnauthorizedAccessException ? Lang.T("Non posso scrivere in quella cartella", "Can't write to that folder") : Lang.T("Non riesco a leggere questa immagine", "Can't read this image"); }
            converting.Remove(p); int i = files.IndexOf(p);
            if (why != null) jpgError[p] = why;
            else if (i >= 0) // il JPG prende il posto dell'originale nel ripiano
            {
                files[i] = to; DateTime when; if (visiting.TryGetValue(p, out when)) { visiting.Remove(p); visiting[to] = when; }
            }
            RefreshShelf();
        }
    }

    // Una foto aperta, di qualsiasi formato, gia' dritta e senza trasparenza
    class Photo
    {
        public BitmapSource Img; public string When, Maker, Camera;
        public byte[] Jpeg(BitmapSource b, int quality)
        {
            // Creati qui e non prima: dopo un await il thread puo' essere un altro
            var info = new BitmapMetadata("jpg"); if (When != null) info.DateTaken = When; if (Maker != null) info.CameraManufacturer = Maker; if (Camera != null) info.CameraModel = Camera;
            var enc = new JpegBitmapEncoder { QualityLevel = quality }; enc.Frames.Add(BitmapFrame.Create(b, null, info, null));
            using (var m = new MemoryStream()) { enc.Save(m); return m.ToArray(); }
        }
    }
    static async Task<Photo> Load(string path)
    {
        var f = await Await(Windows.Storage.StorageFile.GetFileFromPathAsync(path)).ConfigureAwait(false);
        byte[] px; int w, h; string when = null, maker = null, camera = null;
        using (var s = (await Await(f.OpenReadAsync()).ConfigureAwait(false)))
        {
            var d = (await Await(WI.BitmapDecoder.CreateAsync(s)).ConfigureAwait(false)); w = (int)d.OrientedPixelWidth; h = (int)d.OrientedPixelHeight;
            var data = await Await(d.GetPixelDataAsync(WI.BitmapPixelFormat.Bgra8, WI.BitmapAlphaMode.Straight, new WI.BitmapTransform(), WI.ExifOrientationMode.RespectExifOrientation, WI.ColorManagementMode.ColorManageToSRgb)).ConfigureAwait(false);
            px = data.DetachPixelData();
            // Resta quando e con cosa e' stata scattata, non dove
            try
            {
                var p = await Await(d.BitmapProperties.GetPropertiesAsync(new[] { "System.Photo.DateTaken", "System.Photo.CameraManufacturer", "System.Photo.CameraModel" })).ConfigureAwait(false);
                if (p.ContainsKey("System.Photo.DateTaken")) when = ((DateTimeOffset)p["System.Photo.DateTaken"].Value).LocalDateTime.ToString(System.Globalization.CultureInfo.CurrentCulture);
                if (p.ContainsKey("System.Photo.CameraManufacturer")) maker = (string)p["System.Photo.CameraManufacturer"].Value;
                if (p.ContainsKey("System.Photo.CameraModel")) camera = (string)p["System.Photo.CameraModel"].Value;
            }
            catch { }
        }
        // Il JPG non ha la trasparenza: sotto ci va il bianco, non il nero
        for (int i = 0; i < px.Length; i += 4) { int a = px[i + 3]; if (a < 255) for (int c = 0; c < 3; c++) px[i + c] = (byte)((px[i + c] * a + 255 * (255 - a) + 127) / 255); }
        var img = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); img.Freeze();
        return new Photo { Img = img, When = when, Maker = maker, Camera = camera };
    }

    async Task<string> Jpg(string path)
    {
        var f = await Load(path); var data = f.Jpeg(f.Img, 92); // prima in memoria: su disco non resta mai un file a meta'
        {
            var name = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), System.IO.Path.GetFileNameWithoutExtension(path)); var to = name + ".jpg";
            for (int i = 2; File.Exists(to); i++) to = name + " (" + i + ").jpg";
            lock (made) made.Add(to);
            File.WriteAllBytes(to, data);
            try { File.SetLastWriteTime(to, File.GetLastWriteTime(path)); } catch { }
            return to;
        }
    }
}
