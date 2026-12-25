Get-AppxPackage -Name Vumixoff.CalculatorPro | Remove-AppxPackage
Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Subject -eq 'CN=vumixoff' | Remove-Item
