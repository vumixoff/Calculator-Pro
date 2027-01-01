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
Set-WinUserLanguageList ru-RU -Force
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
function DateMode { $c = Find 'DateCalculationOption'; if ($c) { $c.SetFocus(); Start-Sleep 1; Keys '{DOWN}' } else { Write-Host '::warning::no date combo' } }
function Restart {
    Get-Process | Where-Object { $_.Path -like "$($app.InstallLocation)*" } | Stop-Process -Force; Start-Sleep 3
    Start-Process "shell:AppsFolder\$($app.PackageFamilyName)!App"; Start-Sleep 10
    $script:window = $A::RootElement.FindFirst($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Calculator Pro')))
    $script:handle = [IntPtr]$script:window.Current.NativeWindowHandle
}
# The keyboard button crashed 1.8, so a dead app here stops the release.
function Assert-Alive($step) {
    if (-not (Get-Process | Where-Object { $_.Path -like "$($app.InstallLocation)*" })) { Write-Host "::error::The app died: $step"; exit 1 }
}
Size 1600 900
$null = Go 'Standard'
foreach ($press in 1..4) {
    Press-Button 'KeyboardToggleButton'; Assert-Alive "keyboard button, press $press"; Shot "w-keyboard-$press"
}
Size 420 700; Press-Button 'KeyboardToggleButton'; Assert-Alive 'keyboard button, narrow'; Shot 'n-keyboard-hidden'; Press-Button 'KeyboardToggleButton'
Write-Host '::notice::keyboard button pressed six times, app alive'
$min = (Get-AppxPackageManifest $app).Package.Dependencies.TargetDeviceFamily.MinVersion
if ([version]$min -gt [version]'10.0.17763.0') { Write-Host "::error::The package needs Windows $min"; exit 1 }
Write-Host "::notice::The package runs on Windows $min and later"
# Enter must walk from the numerator to the denominator and on to the next fraction.
if (Go 'Fraction') {
    $edit = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
    $boxes = @($window.FindAll($Scope::Descendants, $edit) | Where-Object { -not $_.Current.IsOffscreen })
    [Win]::SetForegroundWindow($handle) | Out-Null
    $boxes[1].SetFocus(); Start-Sleep 1
    Keys '3{ENTER}4{ENTER}1{ENTER}6'
    Shot 'w-enter'
    $typed = ($boxes | ForEach-Object { $_.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }) -join ','
    if ($typed -ne ',3,4,,1,6') { Write-Host "::error::Enter moved wrongly: $typed"; exit 1 }
    Write-Host '::notice::Enter moves between fraction cells'
}
foreach ($size in @(@(1600, 900, 'w'), @(420, 700, 'n'), @(900, 420, 's'))) {
    Size $size[0] $size[1]
    if (Go 'Date') { Shot "$($size[2])-date-diff"; DateMode; Shot "$($size[2])-date-add"; DateMode; Keys '{UP}' }
}
$tools = [ordered]@{
    Fraction = @(@('1', '2', '3', '', '5', '6'), @('', '3', '4', '', '5', '7'))
    Algebra = @(@('1','-5','6'), @('2','3','8','1','-1','-1'), @('12 18 30'), @('360'), @('2','3','10'), @('3','2','8'), @('5 4 3 5 5 4'))
    Geometry = @(@('3','4','5'), @('3','4'), @('5'), @('4','6'), @('8','4','3'), @('2','3','4'), @('3','5'), @('3','4'), @('5'))
    Trigonometry = @(@('30'), @('pi/6'), @('0,5'), @('0,5'), @('0,5'), @('1'))
    Calculus = @(@('x^2 + 3x','2'), @('x^2','0','3'), @('x^2 - 4','-10','10'), @('x^3 - 3x','-2','3'))
}
function NextTask { $c = Find 'SchoolTask'; if ($c) { $c.SetFocus(); Start-Sleep -Milliseconds 500; Keys '{DOWN}' } else { Write-Host '::warning::no task combo' } }
Size 1600 900
foreach ($mode in $tools.Keys) {
    if (Go $mode) {
        Shot "w-$mode-empty"
        for ($i = 0; $i -lt $tools[$mode].Count; $i++) {
            if ($i -gt 0) { NextTask }
            Fill $tools[$mode][$i]; Shot "w-$mode-$i"
        }
    }
}
Start-Sleep 3; Press-Button 'JournalButton'; Shot 'w-school-journal'; Press-Button 'JournalButton'
if (Go 'Fraction') { Fill @('', '1', '0', '', '1', '2'); Shot 'w-Fraction-bad' }
Size 420 700; if (Go 'Fraction') { Fill @('1', '2', '3', '', '5', '6'); Shot 'n-Fraction' }; Size 1600 900
Size 420 700
if (Go 'Algebra') { Shot 'n-Algebra' }
if (Go 'Calculus') { Shot 'n-Calculus' }
$toggle = Find 'TogglePaneButton'; Press-Button 'TogglePaneButton'; Shot 'n-menu'; Press-Button 'TogglePaneButton'
Size 1600 900
if (Go 'Graphing') { Fill @('sqrt(4-x^2)', 'ln(x)', 'sqrt(x)'); Start-Sleep 2; Shot 'w-graph-edges' }
Press-Button 'SettingsItem'
if (-not (Find 'BinaryUnitsSwitch')) { Press-Button 'TogglePaneButton'; Press-Button 'SettingsItem' }
Press-Button 'AppThemeExpander'; Press-Button 'DarkThemeRadioButton'; Shot 'w-settings-dark'
Press-Button 'BackButton'
if (Go 'Geometry') { Fill @('3','4','5'); Shot 'w-dark-geometry' }
Restart; Size 1600 900; Shot 'w-restart'
if (Go 'Fraction') { Restart; Size 1600 900; Shot 'w-restart-fraction' }
if (Go 'Bmi') { Restart; Size 1600 900; Shot 'w-restart-bmi' }
if (Go 'Length') { Restart; Size 1600 900; Shot 'w-restart-length' }
function PickLanguage($key) {
    Press-Button 'SettingsItem'
    if (-not (Find 'LanguageBox')) { Press-Button 'TogglePaneButton'; Press-Button 'SettingsItem' }
    $box = Find 'LanguageBox'
    if (-not $box) { Write-Host '::warning::no language box'; return }
    $box.SetFocus(); Start-Sleep 1; Keys $key; Shot "w-language-$script:step"
}
$script:step = 'picked'; PickLanguage '{HOME}{DOWN 2}'
Press-Button 'RestartButton'; Start-Sleep 12
$script:window = $A::RootElement.FindFirst($Scope::Children, (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Calculator Pro')))
if ($script:window) { $script:handle = [IntPtr]$script:window.Current.NativeWindowHandle; Size 1600 900; Shot 'w-english-after-button' } else { Write-Host '::warning::the restart button did not reopen the app' }
Restart; Size 1600 900; Shot 'w-english-after-restart'
if (Go 'Algebra') { Fill @('1','-5','6'); Shot 'w-english-algebra' }
$script:step = 'back'; PickLanguage 'Deutsch'
Restart; Size 1600 900; Press-Button 'TogglePaneButton'; Shot 'w-german-menu'; Press-Button 'TogglePaneButton'; Assert-Alive 'German'
$script:step = 'new'; PickLanguage 'Kiswahili'
Restart; Size 1600 900; if (Go 'Fraction') { Fill @('1', '2', '3', '', '5', '6'); Shot 'w-swahili-fraction' }; Press-Button 'TogglePaneButton'; Shot 'w-swahili-menu'; Press-Button 'TogglePaneButton'; Assert-Alive 'new language'
$script:step = 'system'; PickLanguage '{HOME}'
Restart; Size 1600 900; Shot 'w-russian-again'
Write-Host "::notice::alive=$(@(Get-Process | Where-Object { $_.ProcessName -like 'Calculator*' }).Count)"

Push-Location $shots
git init -q
git checkout -q -b ci-screenshots
git add .
git -c user.name=ci -c user.email=ci@users.noreply.github.com commit -qm screenshots
git push -qf "https://x-access-token:$($env:GH_TOKEN)@github.com/$($env:GITHUB_REPOSITORY).git" ci-screenshots
Write-Host "::notice::screenshots: $((Get-ChildItem *.png).Count)"
Pop-Location
