# Adds the one Windows Firewall rule that keeps Claude Campfire off the internet. -WhatIf only shows it.
[CmdletBinding(SupportsShouldProcess = $true)]
param([string]$Program, [switch]$Elevated)
$ErrorActionPreference = 'Stop'
$name = 'Claude Campfire: no internet'
$removed = $false
$gone = 'There is now no firewall rule for the widget, so run this script again.'

function Stop-Script([string]$Text, [int]$Code) {
    Write-Host $Text
    if ($Elevated) { Read-Host 'Press Enter to close this window' | Out-Null }
    exit $Code
}

try {
    if (-not $Program) { $Program = Join-Path (Split-Path $PSScriptRoot) 'build\ClaudeCampfire.exe' }
    $Program = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Program))
    if (-not (Test-Path -LiteralPath $Program -PathType Leaf)) { Stop-Script "Nothing was changed, because there is no program at $Program." 1 }

    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    if (-not $WhatIfPreference -and -not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        if ($Elevated) { Stop-Script 'Nothing was changed, because this window has no administrator rights.' 1 }
        # A Windows path cannot hold a double quote, and -File takes each quoted value as it is.
        $arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Program `"$Program`" -Elevated"
        if ($PSBoundParameters['Confirm']) { $arguments += ' -Confirm' }
        try { $child = Start-Process "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" $arguments -Verb RunAs -Wait -PassThru }
        catch { Stop-Script 'Nothing was changed, because Windows did not give administrator rights.' 1 }
        exit $child.ExitCode
    }

    $old = @()
    try { $old = @(Get-NetFirewallRule -DisplayName $name) }
    catch { if ($_.CategoryInfo.Category -ne 'ObjectNotFound') { throw } }
    if ($old.Count -gt 0 -and $PSCmdlet.ShouldProcess($name, 'Remove the old firewall rule')) {
        Remove-NetFirewallRule -DisplayName $name -Confirm:$false
        $removed = $true
    }
    if (-not $PSCmdlet.ShouldProcess("$name ($Program)", 'Add a firewall rule that blocks outbound connections')) {
        if ($removed) { Stop-Script "No rule was added. $gone" 1 }
        Stop-Script 'No rule was added.' 0
    }
    New-NetFirewallRule -DisplayName $name -Direction Outbound -Action Block -Program $Program -Profile Any -Enabled True `
        -Description 'Stops the Claude Campfire widget from connecting to the internet.' -Confirm:$false | Out-Null
    $removed = $false

    $rule = @(Get-NetFirewallRule -DisplayName $name)
    $blocked = @($rule | Get-NetFirewallApplicationFilter)[0].Program
    if ($rule.Count -ne 1 -or "$($rule[0].Action)" -ne 'Block' -or "$($rule[0].Enabled)" -ne 'True' -or $blocked -ne $Program) {
        Stop-Script "The rule '$name' does not read back as expected. Look at it in Windows Firewall." 1
    }
    Stop-Script "Done. While Windows Firewall is on, it blocks every connection that this program starts: $blocked`nClaude Code itself is not blocked, because it is another program." 0
}
catch {
    $text = "It did not work: $($_.Exception.Message)"
    if ($removed) { $text += "`n$gone" }
    Stop-Script $text 1
}
