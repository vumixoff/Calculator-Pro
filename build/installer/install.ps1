$ErrorActionPreference = 'Stop'
$bundle = (Get-Item "$PSScriptRoot\*.msixbundle").FullName
$dependencies = @(Get-ChildItem "$PSScriptRoot\Dependencies\*.appx" | ForEach-Object FullName)
Add-AppxPackage -Path $bundle -DependencyPath $dependencies -ForceUpdateFromAnyVersion
