# 审问卡带窗口当前页的控件几何(UIA):窗口矩形 + 指定纵向区间的全部按钮/编辑框。
# 用法: pwsh tools/inspect-radio-uia.ps1 [上界(窗口相对 y,默认 320)]
param([int]$MaxY = 320)

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$p = Get-Process -Name CMusic -ErrorAction SilentlyContinue |
    Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { Write-Output "NO-WINDOW"; exit 1 }

$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
$wr = $root.Current.BoundingRectangle
Write-Output ("WINDOW " + [math]::Round($wr.X) + "," + [math]::Round($wr.Y) + " " + [math]::Round($wr.Width) + "x" + [math]::Round($wr.Height))

foreach ($ctype in @([System.Windows.Automation.ControlType]::Button, [System.Windows.Automation.ControlType]::Edit)) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty, $ctype)
    $els = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
    foreach ($e in $els) {
        $r = $e.Current.BoundingRectangle
        $relY = $r.Y - $wr.Y
        if ($relY -gt 100 -and $relY -lt $MaxY -and $r.Width -gt 25) {
            Write-Output ($ctype.ProgrammaticName.Replace("ControlType.", "").ToUpper() + " '" + $e.Current.Name + "' " +
                [math]::Round($r.Width) + "x" + [math]::Round($r.Height) + " rel@" +
                [math]::Round($r.X - $wr.X) + "," + [math]::Round($relY))
        }
    }
}
