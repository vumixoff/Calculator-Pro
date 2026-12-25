$ErrorActionPreference = 'Stop'
try {
    Import-Certificate -FilePath "$PSScriptRoot\CalculatorPro.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
}
catch {
    # Setup shows this text to the user. Separate files: the two scripts may run as different users.
    $_.Exception.Message | Set-Content "$env:PUBLIC\CalculatorPro-trust.log" -Encoding Default
    exit 1
}
