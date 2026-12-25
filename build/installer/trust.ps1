$ErrorActionPreference = 'Stop'
Import-Certificate -FilePath "$PSScriptRoot\CalculatorPro.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
