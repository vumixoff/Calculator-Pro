# Drives the installed app through UI Automation and saves screenshots to the ci-screenshots branch.
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type 'using System; using System.Runtime.InteropServices; public static class Win { [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int hh,bool r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint d,int e); }'
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch {}
$A = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$shots = New-Item -ItemType Directory -Force "$env:RUNNER_TEMP\shots"

# Check the Russian UI: switch the user language, then reinstall so its resources are added.
Add-Type -AssemblyName System.Windows.Forms
Set-WinUserLanguageList ru-RU, en-US -Force
Set-Culture ru-RU
Get-Process | Where-Object { $_.ProcessName -like 'Calculator*' } | Stop-Process -Force
Get-AppxPackage -Name Vumixoff.CalculatorPro | Remove-AppxPackage
Start-Process (Get-Item dist\*.exe).FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
$app = Get-AppxPackage -Name Vumixoff.CalculatorPro
Get-Process | Where-Object { $_.Path -like "$($app.InstallLocation)*" } | Stop-Process -Force
Start-Process "shell:AppsFolder\$($app.PackageFamilyName)!App"
Start-Sleep 12
$window = $A::RootElement.FindFirst($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Calculator Pro')))
if (-not $window) { Write-Host '::error::window not found'; exit 0 }
$handle = [IntPtr]$window.Current.NativeWindowHandle

function Find($id) { $window.FindFirst($Scope::Descendants, (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id))) }
function Size($w, $h) { [Win]::MoveWindow($handle, 0, 0, $w, $h, $true) | Out-Null; [Win]::SetForegroundWindow($handle) | Out-Null; Start-Sleep 2 }
function Shot($name) {
    $r = $window.Current.BoundingRectangle
    $bitmap = New-Object System.Drawing.Bitmap([int]$r.Width, [int]$r.Height)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bitmap.Size)
    $bitmap.Save("$shots\$name.png"); $g.Dispose(); $bitmap.Dispose()
}
function Go($mode) {
    $toggle = Find 'TogglePaneButton'
    $toggle.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1
    $item = Find $mode
    if (-not $item) {
        $scroller = Find 'MenuItemsScrollViewer'
        if ($scroller) { $scroller.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 100); Start-Sleep 1 }
        $item = Find $mode
    }
    if (-not $item) { Write-Host "::warning::no menu item $mode"; return $false }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 2
    return $true
}
function Fill($values) {
    $edit = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
    $boxes = @($window.FindAll($Scope::Descendants, $edit) | Where-Object { -not $_.Current.IsOffscreen })
    for ($i = 0; $i -lt [Math]::Min($values.Count, $boxes.Count); $i++) {
        $boxes[$i].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($values[$i])
    }
    Start-Sleep 1
}

function Keys($text) { [Win]::SetForegroundWindow($handle) | Out-Null; [System.Windows.Forms.SendKeys]::SendWait($text); Start-Sleep 2 }
function Press-Button($id) {
    $b = Find $id
    if (-not $b) { Write-Host '::warning::no button $id'; return }
    [Win]::SetForegroundWindow($handle) | Out-Null
    $r = $b.Current.BoundingRectangle
    Write-Host "::notice::$id $($r.X),$($r.Y) $($r.Width)x$($r.Height) enabled=$($b.Current.IsEnabled) offscreen=$($b.Current.IsOffscreen) window=$($window.Current.BoundingRectangle.Width)"
    [Win]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 300
    [Win]::mouse_event(2, 0, 0, 0, 0); [Win]::mouse_event(4, 0, 0, 0, 0)
    Start-Sleep 2
}
Size 1600 900
if (Go 'Date') { Shot '01-date-wide'; Size 420 750; Shot '02-date-narrow'; Size 1600 900 }
if (Go 'Length') {
    Keys '125'; Start-Sleep 2; Shot '03-length'
    Press-Button 'JournalButton'; Shot '04-length-journal'
}
if (Go 'Temperature') { Keys '100'; Start-Sleep 2; Shot '05-temperature-journal' }
if (Go 'Data') { Keys '1000'; Start-Sleep 2; Shot '06-data-journal' }
if (Go 'Discount') { Fill @('2500','15'); Start-Sleep 2; Shot '07-discount-journal' }
if (Go 'Bmi') { Fill @('25','75','180'); Start-Sleep 2; Shot '08-bmi-journal' }
if (Go 'Standard') { Shot '09-standard' }
if (Go 'Length') { Start-Sleep 3; Shot '10-length-still-docked'; Size 500 800; Shot '11-narrow'; Press-Button 'JournalButton'; Shot '12-narrow-flyout'; Keys '{ESC}'; Size 1600 900; Shot '13-wide-after-narrow' }
Press-Button 'TogglePaneButton'
$g = Find 'Graphing'
if (-not $g) { $sc = Find 'MenuItemsScrollViewer'; $g = Find 'Graphing' }
Write-Host "::notice::graphing item enabled=$($g.Current.IsEnabled)"
Shot '14-menu'
Keys '{ESC}'; Keys '%3'; Shot '15-after-alt3'
Write-Host "::notice::alive=$(@(Get-Process | Where-Object { $_.ProcessName -like 'Calculator*' }).Count)"

Push-Location $shots
git init -q
git checkout -q -b ci-screenshots
git add .
git -c user.name=ci -c user.email=ci@users.noreply.github.com commit -qm screenshots
git push -qf "https://x-access-token:$($env:GH_TOKEN)@github.com/$($env:GITHUB_REPOSITORY).git" ci-screenshots
Write-Host "::notice::screenshots: $((Get-ChildItem *.png).Count)"
Pop-Location
