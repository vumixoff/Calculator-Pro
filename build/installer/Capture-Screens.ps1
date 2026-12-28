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
function Alive($where) { if (-not @(Get-Process | Where-Object { $_.ProcessName -like 'Calculator*' }).Count) { Write-Host "::error::app died at $where"; return $false }; return $true }
function DateMode { $c = Find 'DateCalculationOption'; if ($c) { $c.SetFocus(); Start-Sleep 1; Keys '{DOWN}' } else { Write-Host '::warning::no date combo' } }
foreach ($size in @(@(1600, 900, 'w'), @(420, 700, 'n'), @(900, 520, 's'))) {
    Size $size[0] $size[1]
    if (Go 'Date') { Shot "$($size[2])-03-date-diff"; DateMode; Shot "$($size[2])-03-date-add"; DateMode; Keys '{UP}' }
}
Size 1600 900
$n = 0
foreach ($mode in 'Standard','Scientific','Programmer','Volume','Length','Weight','Temperature','Energy','Area','Speed','Time','Power','Data','Pressure','Angle','Currency','Age','Discount','Bmi','Loan','Investment','Vat','Percent','Split','Numeral','Fuel') {
    $n++
    if (Go $mode) {
        switch ($mode) {
            'Discount' { Fill @('2500','15') }
            'Bmi' { Fill @('25','75','180') }
            'Loan' { Fill @('1000000','12','24') }
            'Investment' { Fill @('1000','100','10','5') }
            'Vat' { Fill @('1000','20') }
            'Percent' { Fill @('200','15') }
            'Split' { Fill @('3000','4','10') }
            'Numeral' { Fill @('255') }
            'Fuel' { Fill @('500','8','60') }
            'Age' { }
            default { Keys '12' }
        }
        $id = '{0:d2}' -f $n
        Shot "w-m$id-$mode"
        Size 420 700; Shot "n-m$id-$mode"; Size 1600 900
        if (-not (Alive $mode)) { break }
    }
}
Write-Host '::notice::sweep done'

Push-Location $shots
git init -q
git checkout -q -b ci-screenshots
git add .
git -c user.name=ci -c user.email=ci@users.noreply.github.com commit -qm screenshots
git push -qf "https://x-access-token:$($env:GH_TOKEN)@github.com/$($env:GITHUB_REPOSITORY).git" ci-screenshots
Write-Host "::notice::screenshots: $((Get-ChildItem *.png).Count)"
Pop-Location
