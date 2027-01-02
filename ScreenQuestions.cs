// Chiedere all'AI di quello che si vede: un pezzo di schermo (o un'immagine incollata) allegato alla domanda.
using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// L'immagine come parte per l'AI (JPEG in base64) e com'e' da mostrare in piccolo
class Shot_
{
    public string Data; public BitmapSource Small;
    const double Longest = 1568; // oltre non leggono meglio: costa solo di piu'
    public static Shot_ Of(BitmapSource img)
    {
        Func<double, BitmapSource> fit = delegate(double max)
        {
            double k = Math.Min(1, max / Math.Max(img.PixelWidth, img.PixelHeight));
            var b = new FormatConvertedBitmap(k < 1 ? new TransformedBitmap(img, new ScaleTransform(k, k)) : img, PixelFormats.Bgr24, null, 0);
            var own = new WriteableBitmap(b); own.Freeze(); return own; // copia vera: lo schermo intero non resta in memoria
        };
        var enc = new JpegBitmapEncoder { QualityLevel = 90 }; enc.Frames.Add(BitmapFrame.Create(fit(Longest)));
        using (var m = new MemoryStream()) { enc.Save(m); return new Shot_ { Data = Convert.ToBase64String(m.ToArray()), Small = fit(160) }; }
    }
}

partial class NotchWindow
{
    Shot_ shot; // allegata alla prossima domanda
    static readonly string JustLook = Lang.T("Spiegami cosa si vede.", "Explain what you see.");

    void BuildSee()
    {
        F<Button>("AiSee").Click += delegate { SeeScreen(); };
        F<Border>("ChatSee").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; SeeScreen(); };
        var b = F<Border>("ChatShot"); var x = F<Border>("ChatShotX");
        b.MouseEnter += delegate { Fade(x, 1, 90, 0); }; b.MouseLeave += delegate { Fade(x, 0, 140, 0); };
        b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Attach(null); };
    }

    void Attach(Shot_ s) { shot = s; if (s != null) F<Border>("ChatShot").Background = new ImageBrush(s.Small) { Stretch = Stretch.UniformToFill }; RefreshAi(); }

    async void SeeScreen()
    {
        if (capturing || Recording || countdown > 0 || asking != null) return;
        bool back = chatting; if (chatting) StopChat(true, true);
        capturing = true; picked = null; captureError = null; Shot_ got = null; string why = null;
        try
        {
            HideFromCapture();
            var r = await Choose(2);
            if (r == null) StepAside(.6);
            else
            {
                var img = await Take(r.Value); StepAside(2.4);
                Drink(img, r.Value, null, true);
                got = await Task.Run(delegate { return Shot_.Of(img); });
                while (flight != null) await Task.Delay(10);
            }
        }
        catch (Exception e) { why = e.Message; }
        finally { capturing = false; picked = null; HideFromCapture(); }
        if (why != null) { Fail(why); return; }
        if (got != null) Attach(got);
        if ((got != null || back) && !chatting) StartChat();
    }

    // Ctrl+V con un'immagine negli appunti
    bool PasteShot()
    {
        try
        {
            if (Clipboard.ContainsText() || !Clipboard.ContainsImage()) return false;
            var img = Clipboard.GetImage(); if (img == null) return false;
            Attach(Shot_.Of(img)); return true;
        }
        catch { return false; }
    }
}
