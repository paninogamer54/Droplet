# Ricrea Droplet.ico e logo.png dal disegno "Logo" in Droplet.xaml. Serve solo se cambi il logo o i colori.
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase, System.Xaml
$xaml = [IO.File]::ReadAllText("$PSScriptRoot\Droplet.xaml")
$logo = [Windows.Media.Geometry]::Parse([regex]::Match($xaml, 'x:Key="Logo">([^<]+)<').Groups[1].Value)
$color = [Windows.Media.ColorConverter]::ConvertFromString([regex]::Match($xaml, 'x:Key="Lagoon" Color="([^"]+)"').Groups[1].Value)

function Png([int]$size) {
  $v = New-Object Windows.Media.DrawingVisual
  $c = $v.RenderOpen()
  $c.PushTransform((New-Object Windows.Media.ScaleTransform ($size / 256), ($size / 256)))
  $tile = New-Object Windows.Media.RectangleGeometry (New-Object Windows.Rect 0, 0, 256, 256), 58, 58
  $c.PushClip($tile)
  $c.DrawRectangle([Windows.Media.Brushes]::Black, $null, (New-Object Windows.Rect 0, 0, 256, 256))
  $c.PushTransform((New-Object Windows.Media.MatrixTransform 7, 0, 0, 7, 16, 0))
  $c.DrawGeometry((New-Object Windows.Media.SolidColorBrush $color), $null, $logo)
  $c.Close()
  $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
  $b.Render($v)
  $e = New-Object Windows.Media.Imaging.PngBitmapEncoder
  $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
  $m = New-Object IO.MemoryStream
  $e.Save($m)
  , $m.ToArray()
}

$sizes = 16, 20, 24, 32, 48, 64, 256
$images = @{}
foreach ($s in $sizes) { $images[$s] = Png $s }
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($s in $sizes) {
  $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([uint16]0)
  $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$images[$s].Length); $w.Write([uint32]$offset)
  $offset += $images[$s].Length
}
foreach ($s in $sizes) { $w.Write([byte[]]$images[$s]) }
[IO.File]::WriteAllBytes("$PSScriptRoot\Droplet.ico", $out.ToArray())
[IO.File]::WriteAllBytes("$PSScriptRoot\logo.png", (Png 512))
