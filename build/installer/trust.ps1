$ErrorActionPreference = 'Stop'
try {
    Import-Certificate -FilePath "$PSScriptRoot\CalculatorPro.cer" -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null

    # Before Windows 10 2004, apps from outside the Store are refused unless this is switched on.
    if ([Environment]::OSVersion.Version.Build -lt 19041) {
        $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
        if (-not (Test-Path $key)) { New-Item $key -Force | Out-Null }
        Set-ItemProperty $key -Name AllowAllTrustedApps -Value 1 -Type DWord
    }
}
catch {
    # Setup shows this text to the user. Separate files: the two scripts may run as different users.
    $_.Exception.Message | Set-Content "$env:PUBLIC\CalculatorPro-trust.log" -Encoding UTF8
    exit 1
}
