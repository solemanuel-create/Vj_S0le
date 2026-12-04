Add-Type -AssemblyName System.Drawing
$size = 256
$bmp = New-Object System.Drawing.Bitmap $size, $size
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAlias'
$g.Clear([System.Drawing.Color]::FromArgb(7, 9, 12))
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(69, 200, 240)), 3
$g.DrawRectangle($pen, 14, 14, $size - 28, $size - 28)

$cx = $size / 2; $cy = $size / 2; $r = 78
$mkpts = {
    param($rad)
    @(
        (New-Object System.Drawing.Point ([int]($cx)), [int]($cy - $rad)) | ForEach-Object { $_ },
        (New-Object System.Drawing.Point ([int]($cx + $rad)), [int]$cy),
        (New-Object System.Drawing.Point ([int]$cx), [int]($cy + $rad)),
        (New-Object System.Drawing.Point ([int]($cx - $rad)), [int]$cy)
    )
}
# build diamond manually (Point ctor takes x,y)
$pts = @(
    (New-Object System.Drawing.Point ([int]$cx, [int]($cy - $r))),
    (New-Object System.Drawing.Point ([int]($cx + $r), [int]$cy)),
    (New-Object System.Drawing.Point ([int]$cx, [int]($cy + $r))),
    (New-Object System.Drawing.Point ([int]($cx - $r), [int]$cy))
)
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddPolygon($pts)
$brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Rectangle 20, 20, 216, 216), ([System.Drawing.Color]::FromArgb(69, 200, 240)), ([System.Drawing.Color]::FromArgb(61, 220, 151)), 45
$g.FillPath($brush, $path)

$r2 = 34
$hole = @(
    (New-Object System.Drawing.Point ([int]$cx, [int]($cy - $r2))),
    (New-Object System.Drawing.Point ([int]($cx + $r2), [int]$cy)),
    (New-Object System.Drawing.Point ([int]$cx, [int]($cy + $r2))),
    (New-Object System.Drawing.Point ([int]($cx - $r2), [int]$cy))
)
$hp = New-Object System.Drawing.Drawing2D.GraphicsPath
$hp.AddPolygon($hole)
$g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(7, 9, 12))), $hp)

$font = New-Object System.Drawing.Font('Consolas', [single]56, [System.Drawing.FontStyle]::Bold)
$sf = New-Object System.Drawing.StringFormat
$sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
$rect = New-Object System.Drawing.RectangleF 0, 118, 256, 80
$g.DrawString('S0', $font, [System.Drawing.Brushes]::White, $rect, $sf)

$ms = New-Object System.IO.MemoryStream
$bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
$png = $ms.ToArray()
$fs = [System.IO.File]::Create('Assets\VjS0le.ico')
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]1)
$bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([byte]0)
$bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$png.Length); $bw.Write([uint32]22)
$bw.Write($png); $bw.Close()
Write-Output ('ok ' + (Get-Item 'Assets\VjS0le.ico').Length)
