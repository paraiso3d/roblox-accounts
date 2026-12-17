# Draws app.ico: four game tiles in the app's colours, the first one "playing".
param([string]$Out)
Add-Type -AssemblyName System.Drawing
function Round($x, $y, $w, $h, $r) { $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = 2 * $r; $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90); $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90); $p.CloseFigure(); $p }
function Draw([int]$size) {
    $n = 1024; $b = New-Object Drawing.Bitmap($n, $n); $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = "AntiAlias"
    $small = $size -le 24; $m = if ($small) { 0 } else { 40 }
    $back = New-Object Drawing.Drawing2D.LinearGradientBrush((New-Object Drawing.Point(0, 0)), (New-Object Drawing.Point(0, $n)), [Drawing.Color]::FromArgb(47, 57, 82), [Drawing.Color]::FromArgb(20, 22, 30))
    $g.FillPath($back, (Round $m $m ($n - 2 * $m) ($n - 2 * $m) 210))
    $pad = if ($small) { 150 } else { 200 }; $gap = if ($small) { 90 } else { 64 }; $t = ($n - 2 * $pad - $gap) / 2
    $colors = @(@(66, 112, 235), @(226, 92, 126), @(46, 176, 136), @(168, 106, 232))
    for ($i = 0; $i -lt 4; $i++) {
        $x = $pad + ($i % 2) * ($t + $gap); $y = $pad + [math]::Floor($i / 2) * ($t + $gap); $c = $colors[$i]
        $g.FillPath((New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb($c[0], $c[1], $c[2]))), (Round $x $y $t $t 62))
        if ($i -eq 0 -and -not $small) {
            $cx = $x + $t * 0.54; $cy = $y + $t / 2; $s = $t * 0.25
            $g.FillPolygon([Drawing.Brushes]::White, [Drawing.PointF[]]@((New-Object Drawing.PointF(($cx - $s * 0.85), ($cy - $s))), (New-Object Drawing.PointF(($cx + $s), $cy)), (New-Object Drawing.PointF(($cx - $s * 0.85), ($cy + $s)))))
        }
    }
    $g.Dispose(); $r = New-Object Drawing.Bitmap($size, $size); $g = [Drawing.Graphics]::FromImage($r); $g.InterpolationMode = "HighQualityBicubic"; $g.PixelOffsetMode = "HighQuality"
    $g.DrawImage($b, 0, 0, $size, $size); $g.Dispose(); $b.Dispose(); $ms = New-Object IO.MemoryStream; $r.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $r.Dispose(); , $ms.ToArray()
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256; $pics = @(foreach ($s in $sizes) { , (Draw $s) })
$f = [IO.File]::Create($Out); $w = New-Object IO.BinaryWriter($f); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $d = [byte]($sizes[$i] % 256); $w.Write($d); $w.Write($d); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pics[$i].Length); $w.Write([uint32]$off); $off += $pics[$i].Length }
foreach ($p in $pics) { $w.Write([byte[]]$p) }; $w.Close()
# contact sheet to look at
$sheet = New-Object Drawing.Bitmap(620, 290); $g = [Drawing.Graphics]::FromImage($sheet); $g.Clear([Drawing.Color]::FromArgb(230, 232, 238)); $g.FillRectangle([Drawing.Brushes]::Black, 0, 0, 620, 10); $x = 10
foreach ($i in 8, 7, 6, 5, 3, 0) { $im = [Drawing.Image]::FromStream((New-Object IO.MemoryStream(, [byte[]]$pics[$i]))); $g.DrawImage($im, $x, 20, $im.Width, $im.Height); $x += $im.Width + 12 }
$g.Dispose(); $sheet.Save("$Out.preview.png")
