$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
$dir=Join-Path $PSScriptRoot 'resources\brand'
New-Item -ItemType Directory -Path $dir -Force | Out-Null
$icons=@()
foreach($size in 16,24,32,48,64,128,256){
 $drawing=[Windows.Media.DrawingVisual]::new()
 $ctx=$drawing.RenderOpen()
 $scale=$size/64
 $ctx.PushTransform([Windows.Media.ScaleTransform]::new($scale,$scale))
 $bg=[Windows.Media.LinearGradientBrush]::new([Windows.Media.Color]::FromRgb(119,96,251),[Windows.Media.Color]::FromRgb(58,45,189),55)
 $ctx.DrawRoundedRectangle($bg,$null,[Windows.Rect]::new(0,0,64,64),16,16)
 $ctx.DrawGeometry([Windows.Media.Brushes]::White,$null,[Windows.Media.Geometry]::Parse('M 12,47 L 22,15 H 52 L 49,24 H 29 L 27,30 H 39 L 36,38 H 24 L 21,47 Z'))
 $ctx.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString('#B6F887'),$null,[Windows.Media.Geometry]::Parse('M 31,49 L 34,41 H 51 L 48,49 Z'))
 $ctx.Close()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bitmap.Render($drawing)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $ms=[IO.MemoryStream]::new()
 $encoder.Save($ms)
 $icons+=,[byte[]]$ms.ToArray()
 if($size -eq 256){[IO.File]::WriteAllBytes((Join-Path $dir 'scrcpy.png'),$ms.ToArray())}
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'fl.ico')))
$writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$icons.Count)
$offset=6+16*$icons.Count;$i=0
foreach($size in 16,24,32,48,64,128,0){
 $writer.Write([byte[]]@($size,$size,0,0));$writer.Write([uint16]1);$writer.Write([uint16]32)
 $writer.Write([int]$icons[$i].Length);$writer.Write([int]$offset);$offset+=$icons[$i].Length;$i++
}
foreach($png in $icons){$writer.Write([byte[]]$png)}
$writer.Dispose()

$overlay=[Windows.Media.DrawingVisual]::new()
$ctx=$overlay.RenderOpen()
$ctx.DrawEllipse([Windows.Media.BrushConverter]::new().ConvertFromString('#DA282042'),$null,[Windows.Point]::new(64,64),62,62)
$pen=[Windows.Media.Pen]::new([Windows.Media.Brushes]::White,7)
$pen.StartLineCap=$pen.EndLineCap=[Windows.Media.PenLineCap]::Round
$ctx.DrawGeometry($null,$pen,[Windows.Media.Geometry]::Parse('M 34,55 L 34,43 Q 34,31 46,31 L 82,31 Q 94,31 94,43 L 94,65 M 94,86 Q 94,96 83,96 L 45,96 Q 34,96 34,85 L 34,76 M 55,82 L 68,82'))
$pen2=[Windows.Media.Pen]::new([Windows.Media.BrushConverter]::new().ConvertFromString('#BCF991'),8)
$ctx.DrawGeometry($null,$pen2,[Windows.Media.Geometry]::Parse('M 24,24 L 104,104'))
$ctx.Close()
$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(128,128,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($overlay)
$enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$file=[IO.File]::Create((Join-Path $dir 'disconnected.png'))
$enc.Save($file)
$file.Dispose()
