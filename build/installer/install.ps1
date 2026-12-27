$ErrorActionPreference = 'Stop'
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    # Frameworks (VCLibs, WinUI, .NET Native) are shared with other apps. Pass only the missing ones:
    # touching one that is already there, or newer, fails with 0x80073D02 while other apps use it.
    $missing = @()
    foreach ($file in Get-ChildItem "$PSScriptRoot\Dependencies\*.appx") {
        $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
        try {
            $reader = New-Object IO.StreamReader($zip.GetEntry('AppxManifest.xml').Open())
            $identity = ([xml]$reader.ReadToEnd()).Package.Identity
            $reader.Dispose()
        }
        finally { $zip.Dispose() }

        $present = Get-AppxPackage -Name $identity.Name | Where-Object {
            "$($_.Architecture)" -eq $identity.ProcessorArchitecture -and [version]$_.Version -ge [version]$identity.Version
        }
        if (-not $present) { $missing += $file.FullName }
    }

    $bundles = @(Get-ChildItem "$PSScriptRoot\*.msixbundle")
    if ($bundles.Count -ne 1) { throw "Рядом со скриптами установки должен быть один пакет, найдено: $($bundles.Count)." }
    $arguments = @{ Path = $bundles[0].FullName }
    if ($missing) { $arguments.DependencyPath = $missing }

    # A rebuilt package with the same version number cannot be installed over the old one.
    Get-AppxPackage -Name Vumixoff.CalculatorPro | Remove-AppxPackage
    Add-AppxPackage @arguments
}
catch {
    # Setup shows this text to the user. Separate files: the two scripts may run as different users.
    $_.Exception.Message | Set-Content "$env:PUBLIC\CalculatorPro-install.log" -Encoding UTF8
    exit 1
}
