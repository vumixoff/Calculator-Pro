$ErrorActionPreference = 'Stop'
try {
    $bundle = (Get-Item "$PSScriptRoot\*.msixbundle").FullName
    $dependencies = @(Get-ChildItem "$PSScriptRoot\Dependencies\*.appx" | ForEach-Object FullName)
    Add-AppxPackage -Path $bundle -DependencyPath $dependencies -ForceUpdateFromAnyVersion
}
catch {
    # Setup shows this text to the user. Separate files: the two scripts may run as different users.
    $_.Exception.Message | Set-Content "$env:PUBLIC\CalculatorPro-install.log" -Encoding Default
    exit 1
}
