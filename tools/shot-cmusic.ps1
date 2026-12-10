# 抓取卡带(CMusic)主窗口截图:运行中的应用窗口按矩形拷屏落 PNG。
# 用法: pwsh tools/shot-cmusic.ps1 [输出路径(缺省 tools/cmusic-shot.png)]
param(
    [string]$Out = "D:\github\apps\CMusic\tools\cmusic-shot.png"
)

Add-Type -AssemblyName System.Windows.Forms, System.Drawing

$proc = Get-Process -Name CMusic -ErrorAction SilentlyContinue |
    Where-Object { $_.MainWindowHandle -ne 0 } |
    Select-Object -First 1
if (-not $proc) {
    Write-Output "NO-WINDOW"
    exit 1
}

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public struct RECT { public int Left, Top, Right, Bottom; }
public class Win32Shot {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@

$r = New-Object RECT
[void][Win32Shot]::GetWindowRect($proc.MainWindowHandle, [ref]$r)
[void][Win32Shot]::SetForegroundWindow($proc.MainWindowHandle)
Start-Sleep -Milliseconds 700

$w = $r.Right - $r.Left
$h = $r.Bottom - $r.Top
if ($w -le 0 -or $h -le 0) {
    Write-Output "BAD-RECT"
    exit 1
}

$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
Write-Output "SAVED $Out ${w}x${h}"
