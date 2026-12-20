param([int[]]$Ids)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class WinRect {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    public struct RECT { public int Left, Top, Right, Bottom; }
}
"@
$fg = [WinRect]::GetForegroundWindow()
foreach ($id in $Ids) {
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if (-not $p) { Write-Output "pid=$id gone"; continue }
    $r = New-Object WinRect+RECT
    [WinRect]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
    $isFg = ($p.MainWindowHandle -eq $fg)
    Write-Output ("pid={0} title='{1}' hwnd={2} fg={3} rect={4},{5} {6}x{7}" -f $id, $p.MainWindowTitle, $p.MainWindowHandle, $isFg, $r.Left, $r.Top, ($r.Right-$r.Left), ($r.Bottom-$r.Top))
}
