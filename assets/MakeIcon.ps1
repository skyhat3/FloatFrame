# Draw the multi-resolution application/tray icon from geometric primitives.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
function Round([float]$x,[float]$y,[float]$w,[float]$r) {
    $p=[Drawing.Drawing2D.GraphicsPath]::new()
    $p.AddArc($x,$y,2*$r,2*$r,180,90)
    $p.AddArc($x+$w-2*$r,$y,2*$r,2*$r,270,90)
    $p.AddArc($x+$w-2*$r,$y+$w-2*$r,2*$r,2*$r,0,90)
    $p.AddArc($x,$y+$w-2*$r,2*$r,2*$r,90,90)
    $p.CloseFigure()
    return $p
}
$sizes=16,20,24,32,40,48,64,96,128,256
$parts=[Collections.Generic.List[byte[]]]::new()
foreach ($size in $sizes) {
    $b=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode='AntiAlias'
    $s=$size/32.0
    $g.ScaleTransform($s,$s)
    $bg=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.PointF]::new(2,0),[Drawing.PointF]::new(28,32),[Drawing.Color]::FromArgb(45,155,255),[Drawing.Color]::FromArgb(0,96,209))
    $path=Round 0.25 0.25 31.5 8.5
    $g.FillPath($bg,$path)
    $rim=[Drawing.Pen]::new([Drawing.Color]::FromArgb(72,255,255,255),0.8)
    $g.DrawPath($rim,$path)
    $rim.Dispose();$path.Dispose();$bg.Dispose()
    $stroke=[Drawing.Pen]::new([Drawing.Color]::White,2.55)
    $stroke.LineJoin='Round';$stroke.StartCap='Round';$stroke.EndCap='Round'
    $g.DrawLines($stroke,[Drawing.PointF[]]@([Drawing.PointF]::new(6.8,17.2),[Drawing.PointF]::new(6.8,7.4),[Drawing.PointF]::new(16.8,7.4)))
    $g.DrawLines($stroke,[Drawing.PointF[]]@([Drawing.PointF]::new(25.2,14.8),[Drawing.PointF]::new(25.2,24.6),[Drawing.PointF]::new(15.2,24.6)))
    $shape=Round 11.25 11.25 9.5 2.6
    $g.FillPath([Drawing.Brushes]::White,$shape)
    $dot=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,209,102))
    $g.FillEllipse($dot,20.6,5.2,4.8,4.8)
    $shape.Dispose();$dot.Dispose();$stroke.Dispose();$g.Dispose()
    $m=[IO.MemoryStream]::new()
    $b.Save($m,[Drawing.Imaging.ImageFormat]::Png)
    $parts.Add($m.ToArray())
    $m.Dispose();$b.Dispose()
}
$file=[IO.File]::Create((Join-Path $PSScriptRoot 'FloatFrame.ico'))
$writer=[IO.BinaryWriter]::new($file)
try {
    $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$parts.Count)
    $off=6+16*$parts.Count
    for ($i=0;$i -lt $parts.Count;$i++) {
        $writer.Write([byte]($sizes[$i]%256));$writer.Write([byte]($sizes[$i]%256))
        $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32)
        $writer.Write([int]$parts[$i].Length);$writer.Write([int]$off)
        $off+=$parts[$i].Length
    }
    foreach ($part in $parts) { $writer.Write($part) }
} finally { $writer.Dispose(); $file.Dispose() }
Get-Item (Join-Path $PSScriptRoot 'FloatFrame.ico') | Format-List FullName,Length
