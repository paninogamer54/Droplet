// Il contagocce: lo schermo si ferma, una lente segue il mouse e un clic copia il colore.
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Point = System.Windows.Point;

class Dropper
{
    const int Cells = 11; const double Cell = 12, Lens = Cells * Cell, Ring = 9;
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    readonly Window window; readonly Canvas stage; readonly BitmapSource screen; readonly double k, sw, sh;
    readonly TaskCompletionSource<Color?> done = new TaskCompletionSource<Color?>();
    readonly Canvas lens = new Canvas { Width = Lens, Height = Lens, IsHitTestVisible = false };
    readonly ImageBrush zoom; readonly Ellipse ring; readonly TextBlock code = new TextBlock { Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.SemiBold };
    readonly Border tag;
    public Color Now; public Point At; // in pixel veri

    public Dropper(BitmapSource screen, double k)
    {
        this.screen = screen; this.k = k; sw = screen.PixelWidth / k; sh = screen.PixelHeight / k;
        stage = new Canvas { Width = sw, Height = sh, Background = Brushes.Black, ClipToBounds = true };
        var img = new Image { Source = screen, Width = sw, Height = sh, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        stage.Children.Add(img); stage.Children.Add(lens);
        // Bordo: un filo scuro, l'anello del colore puntato, un filo scuro. Si vede su qualsiasi sfondo
        Disc(Lens + 2 * Ring + 3, new SolidColorBrush(Color.FromArgb(0x59, 0, 0, 0))); ring = Disc(Lens + 2 * Ring, Brushes.White); Disc(Lens + 2, new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0))); Disc(Lens, Brushes.Black);
        zoom = new ImageBrush(screen) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
        var glass = Disc(Lens, zoom); RenderOptions.SetBitmapScalingMode(glass, BitmapScalingMode.NearestNeighbor); RenderOptions.SetBitmapScalingMode(zoom, BitmapScalingMode.NearestNeighbor);
        double c = (Lens - Cell) / 2; Box(c - 1, Cell + 2, Brushes.Black, 1); Box(c, Cell, Brushes.White, 1.5);
        tag = new Border { Child = code, Background = new SolidColorBrush(Color.FromArgb(0xE0, 0, 0, 0)), CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 4, 12, 5) }; lens.Children.Add(tag);
        window = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, Left = 0, Top = 0, Width = sw, Height = sh, Content = stage, Cursor = Cursors.None, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), Title = Lang.T("Droplet: scegli un colore", "Droplet: pick a color") };
        window.KeyDown += delegate(object s, KeyEventArgs e)
        {
            int x = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0, y = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;
            if (e.Key == Key.Escape) End(null); else if (e.Key == Key.Enter) End(Now);
            else if (x != 0 || y != 0) { Aim((int)At.X + x, (int)At.Y + y); SetCursorPos((int)At.X, (int)At.Y); } // le frecce spostano di un pixel
        };
        window.MouseMove += delegate(object s, MouseEventArgs e) { var p = e.GetPosition(stage); Aim((int)Math.Floor(p.X * k + .01), (int)Math.Floor(p.Y * k + .01)); };
        window.MouseLeftButtonUp += delegate { End(Now); };
        window.MouseRightButtonUp += delegate { End(null); };
        window.Deactivated += delegate { End(null); };
    }
    Ellipse Disc(double size, Brush fill) { var e = new Ellipse { Width = size, Height = size, Fill = fill }; Canvas.SetLeft(e, (Lens - size) / 2); Canvas.SetTop(e, (Lens - size) / 2); lens.Children.Add(e); return e; }
    void Box(double at, double size, Brush ink, double thick) { var r = new Rectangle { Width = size, Height = size, Stroke = ink, StrokeThickness = thick, RadiusX = 2, RadiusY = 2 }; Canvas.SetLeft(r, at); Canvas.SetTop(r, at); lens.Children.Add(r); }

    public Canvas Stage { get { return stage; } }
    public static string Hex(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }

    public Task<Color?> Pick()
    {
        window.Show(); window.Activate(); window.Focus();
        Native.POINT p; Native.GetCursorPos(out p); Aim(p.X, p.Y);
        return done.Task;
    }

    public void Aim(int x, int y)
    {
        x = Math.Max(0, Math.Min(screen.PixelWidth - 1, x)); y = Math.Max(0, Math.Min(screen.PixelHeight - 1, y)); At = new Point(x, y);
        var px = new byte[4]; screen.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0); Now = Color.FromRgb(px[2], px[1], px[0]);
        zoom.Viewbox = new Rect(x - Cells / 2, y - Cells / 2, Cells, Cells); ring.Fill = new SolidColorBrush(Now); code.Text = Hex(Now);
        Canvas.SetLeft(lens, (x + .5) / k - Lens / 2); Canvas.SetTop(lens, (y + .5) / k - Lens / 2);
        // Il codice sta sotto la lente, o sopra se in fondo non c'e' posto; mai fuori dai lati
        tag.Measure(new Size(300, 60)); double w = tag.DesiredSize.Width, left = Canvas.GetLeft(lens), want = (Lens - w) / 2;
        Canvas.SetLeft(tag, Math.Max(6 - left, Math.Min(sw - 6 - w - left, want)));
        Canvas.SetTop(tag, Canvas.GetTop(lens) + Lens + Ring + 44 < sh ? Lens + Ring + 8 : -Ring - 8 - tag.DesiredSize.Height);
    }
    public void End(Color? c) { if (done.TrySetResult(c)) window.Close(); }
}

partial class NotchWindow
{
    async void PickColor()
    {
        if (capturing || Recording || countdown > 0) return;
        capturing = true; captureError = null;
        try
        {
            HideFromCapture(); var before = Native.GetForegroundWindow();
            var img = await Task.Run(delegate { Grab.DwmFlush(); Grab.DwmFlush(); return Grab.Image(Grab.Screen); });
            var d = new Dropper(img, PxPerDip); var c = await d.Pick();
            SetForegroundWindow(before);
            if (c == null) { StepAside(.6); return; }
            StepAside(2.4); await Swallow(c.Value, d.At);
        }
        catch (Exception e) { Fail(e.Message); }
        finally { capturing = false; HideFromCapture(); }
    }

    // Una goccia di quel colore si stacca da dove hai cliccato e finisce nella notch
    async Task Swallow(Color c, Point at)
    {
        var ink = new SolidColorBrush(c); var hex = Dropper.Hex(c); double k = PxPerDip; var s = Grab.Screen;
        if (testDir == null && PutClip(new Clip { Text = hex })) { ownCopy = 0; ClipboardChanged(); }
        if (flight != null) flight.Close();
        flight = new Flight(Paint(96, 96, delegate(DrawingContext x) { x.PushTransform(new ScaleTransform(6, 6)); x.DrawGeometry(ink, null, (Geometry)host.FindResource("Drop")); }), new Rect(at.X / k - 24, at.Y / k - 24, 48, 48), s.Width / k, s.Height / k, hwnd, testDir != null, .1) { Silent = true };
        HideFromCapture(); Retarget();
        while (flight != null) await Task.Delay(10);
        Notice(Paint(84, 54, delegate(DrawingContext x) { x.DrawRectangle(ink, null, new Rect(0, 0, 84, 54)); }), hex, null);
    }
    static BitmapSource Paint(int w, int h, Action<DrawingContext> draw)
    {
        var v = new DrawingVisual(); using (var x = v.RenderOpen()) draw(x);
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r;
    }
}
