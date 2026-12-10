# 抓取卡带(CMusic)主窗口截图:PrintWindow 直接渲染窗口内容——不抢前台、不被别的窗口遮挡。
# 用法: pwsh tools/shot-cmusic.ps1 [输出路径(缺省 tools/cmusic-shot.png)]
param(
    [string]$Out = "D:\github\apps\CMusic\tools\cmusic-shot.png"
)

Add-Type -AssemblyName System.Drawing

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
    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
}
'@

$r = New-Object RECT
[void][Win32Shot]::GetWindowRect($proc.MainWindowHandle, [ref]$r)
$w = $r.Right - $r.Left
$h = $r.Bottom - $r.Top
if ($w -le 0 -or $h -le 0) {
    Write-Output "BAD-RECT"
    exit 1
}

$bmp = New-Object System.Drawing.Bitmap($w, $h)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
# PW_RENDERFULLCONTENT(2):DirectComposition/硬件加速窗口(Avalonia)也抓得到
[void][Win32Shot]::PrintWindow($proc.MainWindowHandle, $hdc, 2)
$g.ReleaseHdc($hdc)
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bmp.Dispose()
Write-Output "SAVED $Out ${w}x${h}"
