# Gives the sideloaded build its own identity so it cannot be mistaken for, or clash with, Microsoft's Calculator.
param([Parameter(Mandatory)][string]$Manifest, [Parameter(Mandatory)][string]$Version)

$path = (Resolve-Path $Manifest).Path
$xml = [xml](Get-Content $path -Raw -Encoding UTF8)
$package = $xml.Package

$package.Identity.Name = 'Vumixoff.CalculatorPro'
$package.Identity.Publisher = 'CN=vumixoff'
$package.Identity.Version = $Version
$package.Properties.DisplayName = 'Calculator Pro'
$package.Properties.PublisherDisplayName = 'vumixoff'

$application = $package.Applications.Application
$application.VisualElements.DisplayName = 'Calculator Pro'
# White logo on Windows blue, also behind the splash screen.
$application.VisualElements.BackgroundColor = '#0078D4'
$application.VisualElements.SplashScreen.SetAttribute('BackgroundColor', '#0078D4')
$application.VisualElements.DefaultTile.ShortName = 'Calculator Pro'
# The calculator: and ms-calculator: protocols stay with the system app.
if ($application.Extensions) { [void]$application.RemoveChild($application['Extensions']) }

$xml.Save($path)
