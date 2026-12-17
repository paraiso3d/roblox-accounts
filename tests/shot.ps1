param([long]$Handle, [string]$Out)
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class V { [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Rt,B; }
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }
'@
[void][V]::SetProcessDPIAware(); $h = [IntPtr]$Handle; $r = New-Object V+R; [void][V]::GetWindowRect($h, [ref]$r)
$b = New-Object Drawing.Bitmap(($r.Rt-$r.L), ($r.B-$r.T)); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][V]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $b.Save($Out); $g.Dispose(); $b.Dispose()
