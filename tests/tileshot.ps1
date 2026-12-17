# Captures one screen rectangle twice, $Gap ms apart. -Rect is "at LEFT TOP WIDTH HEIGHT" (the word keeps a negative number from looking like an option).
param([string]$Rect, [string]$Out1, [string]$Out2, [int]$Gap = 700)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System.Runtime.InteropServices;
public static class V { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }
'@
[void][V]::SetProcessDPIAware(); $v = $Rect.Split(" "); $x = [int]$v[1]; $y = [int]$v[2]; $size = New-Object Drawing.Size([int]$v[3], [int]$v[4])
$shots = foreach ($i in 1, 2) {
    if ($i -eq 2) { Start-Sleep -Milliseconds $Gap }
    $b = New-Object Drawing.Bitmap($size.Width, $size.Height); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($x, $y, 0, 0, $size); $g.Dispose(); $b
}
$shots[0].Save($Out1, [Drawing.Imaging.ImageFormat]::Bmp); $shots[1].Save($Out2, [Drawing.Imaging.ImageFormat]::Bmp); $shots | ForEach-Object { $_.Dispose() }
