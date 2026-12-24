# Removes the Windows Firewall rule that add-firewall-rule.ps1 made, and nothing else. -WhatIf only shows it.
[CmdletBinding(SupportsShouldProcess = $true)]
param([switch]$Elevated)
$ErrorActionPreference = 'Stop'
$name = 'Claude Campfire: no internet'

function Stop-Script([string]$Text, [int]$Code) {
    Write-Host $Text
    if ($Elevated) { Read-Host 'Press Enter to close this window' | Out-Null }
    exit $Code
}

try {
    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $WhatIfPreference -and -not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        if ($Elevated) { Stop-Script 'Nothing was changed, because this window has no administrator rights.' 1 }
        $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Elevated"
        if ($PSBoundParameters['Confirm']) { $arguments += ' -Confirm' }
        try { $child = Start-Process "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" $arguments -Verb RunAs -Wait -PassThru }
        catch { Stop-Script 'Nothing was changed, because Windows did not give administrator rights.' 1 }
        exit $child.ExitCode
    }

    $old = @()
    try { $old = @(Get-NetFirewallRule -DisplayName $name) }
    catch { if ($_.CategoryInfo.Category -ne 'ObjectNotFound') { throw } }
    if ($old.Count -eq 0) { Stop-Script "There is no firewall rule called '$name', so there is nothing to remove." 0 }
    if (-not $PSCmdlet.ShouldProcess($name, 'Remove the firewall rule')) { Stop-Script 'No rule was removed.' 0 }
    Remove-NetFirewallRule -DisplayName $name -Confirm:$false
    Stop-Script "Done. The firewall rule '$name' was removed." 0
}
catch { Stop-Script "It did not work: $($_.Exception.Message)" 1 }
