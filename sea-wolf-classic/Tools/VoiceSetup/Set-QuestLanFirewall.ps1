#requires -Version 5.1
<#
.SYNOPSIS
Creates or updates the two SeaWolf Quest-to-WSL firewall rules.
.DESCRIPTION
Run from Windows. -WhatIf previews changes without administrator rights.
Applying or removing rules requires an Administrator PowerShell.
This script does not edit .wslconfig, restart WSL, or change firewall defaults.
#>
[CmdletBinding(SupportsShouldProcess = $true, DefaultParameterSetName = 'Configure')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Configure')]
    [string]$LaptopAddress,

    [Parameter(Mandatory = $true, ParameterSetName = 'Configure')]
    [string]$QuestAddress,

    [Parameter(Mandatory = $true, ParameterSetName = 'Remove')]
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function ConvertTo-PrivateIPv4([string]$Value, [string]$Label) {
    $valueToParse = $Value.Trim()
    $parsed = $null
    if ($valueToParse -notmatch '^([0-9]{1,3}\.){3}[0-9]{1,3}$' -or
        -not [System.Net.IPAddress]::TryParse($valueToParse, [ref]$parsed) -or
        $parsed.AddressFamily -ne [System.Net.Sockets.AddressFamily]::InterNetwork -or
        $parsed.ToString() -ne $valueToParse) {
        throw "$Label must be a complete IPv4 address, without a URL, port, or subnet."
    }
    $bytes = $parsed.GetAddressBytes()
    $private = $bytes[0] -eq 10 -or
        ($bytes[0] -eq 172 -and $bytes[1] -ge 16 -and $bytes[1] -le 31) -or
        ($bytes[0] -eq 192 -and $bytes[1] -eq 168)
    if (-not $private) {
        throw "$Label must be a private LAN IPv4 address (10.x, 172.16-31.x, or 192.168.x)."
    }
    return $parsed.ToString()
}

if ($env:OS -ne 'Windows_NT') { throw 'Run this script in Windows PowerShell or PowerShell on Windows.' }
$build = [int](Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').CurrentBuildNumber
if ($build -lt 22621) { throw 'This setup requires Windows 11 22H2 or newer.' }
foreach ($command in @('Get-NetFirewallHyperVRule', 'New-NetFirewallHyperVRule',
                       'Set-NetFirewallHyperVRule', 'Remove-NetFirewallHyperVRule')) {
    if (-not (Get-Command $command -ErrorAction SilentlyContinue)) {
        throw "Missing $command. Install current Windows/WSL updates before continuing."
    }
}

$wslCreator = '{40E0AC32-46A5-438A-A0B2-2B479E8F2E90}'
$rules = @(
    @{ Name = 'SeaWolf-Pipecat-Quest-Signaling'; DisplayName = 'SeaWolf Pipecat - Quest signaling';
       Protocol = 'TCP'; LocalPorts = '7860' },
    @{ Name = 'SeaWolf-Pipecat-Quest-Media'; DisplayName = 'SeaWolf Pipecat - Quest WebRTC audio';
       Protocol = 'UDP'; LocalPorts = '1024-65535' }
)
$names = @($rules | ForEach-Object { $_.Name })
$existing = @(Get-NetFirewallHyperVRule | Where-Object { $names -contains $_.Name })
foreach ($current in $existing) {
    $definition = $rules | Where-Object { $_.Name -eq $current.Name } | Select-Object -First 1
    if ($current.DisplayName -ne $definition.DisplayName -or
        $current.VMCreatorId.Trim('{}') -ne $wslCreator.Trim('{}')) {
        throw "Rule $($current.Name) is not a recognized SeaWolf rule; it was left untouched."
    }
}

if ($Remove) {
    if ($existing.Count -eq 0) {
        Write-Output 'No SeaWolf Quest firewall rules are installed.'
        return
    }
    $target = ($existing.Name -join ', ')
    $action = 'Remove only the SeaWolf Quest firewall rules'
} else {
    $LaptopAddress = ConvertTo-PrivateIPv4 $LaptopAddress 'LaptopAddress'
    $QuestAddress = ConvertTo-PrivateIPv4 $QuestAddress 'QuestAddress'
    if ($LaptopAddress -eq $QuestAddress) { throw 'LaptopAddress and QuestAddress must identify different devices.' }
    $localAddresses = @(Get-NetIPAddress -AddressFamily IPv4 -IPAddress $LaptopAddress -ErrorAction SilentlyContinue |
        Where-Object { $_.AddressState.ToString() -eq 'Preferred' })
    if ($localAddresses.Count -ne 1) {
        throw 'LaptopAddress must be assigned to exactly one active Windows network interface.'
    }
    $profiles = @(Get-NetConnectionProfile -InterfaceIndex $localAddresses[0].InterfaceIndex)
    if ($profiles.Count -ne 1 -or $profiles[0].NetworkCategory.ToString() -ne 'Private') {
        throw 'The laptop interface must already use the Private network profile. Its profile was not changed.'
    }
    $target = "$LaptopAddress from Quest $QuestAddress on the Private network"
    $action = 'Create or update the two scoped WSL firewall rules'
}

if (-not $PSCmdlet.ShouldProcess($target, $action)) {
    if (-not $Remove) {
        $rules | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; Protocol = $_.Protocol; LocalPorts = $_.LocalPorts;
                LaptopAddress = $LaptopAddress; QuestAddress = $QuestAddress; Profile = 'Private' }
        }
    }
    return
}

$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
$principal = [System.Security.Principal.WindowsPrincipal]::new($identity)
if (-not $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Open PowerShell as Administrator to apply changes, or use -WhatIf for a preview.'
}

if ($Remove) {
    foreach ($current in $existing) {
        Remove-NetFirewallHyperVRule -Name $current.Name -Confirm:$false
    }
    Write-Output 'Removed the SeaWolf Quest rules. WSL configuration and other firewall rules were left untouched.'
    return
}

foreach ($rule in $rules) {
    $parameters = @{
        VMCreatorId = $wslCreator; Direction = 'Inbound'; Action = 'Allow'; Enabled = 'True';
        Profiles = 'Private'; LocalAddresses = $LaptopAddress; RemoteAddresses = $QuestAddress;
        Protocol = $rule.Protocol; LocalPorts = $rule.LocalPorts; RemotePorts = 'Any'; RulePriority = 2
    }
    $current = $existing | Where-Object { $_.Name -eq $rule.Name } | Select-Object -First 1
    if ($null -eq $current) {
        New-NetFirewallHyperVRule -Name $rule.Name -DisplayName $rule.DisplayName @parameters -Confirm:$false | Out-Null
    } else {
        Set-NetFirewallHyperVRule -Name $rule.Name @parameters -Confirm:$false | Out-Null
    }
}

Get-NetFirewallHyperVRule -PolicyStore ActiveStore |
    Where-Object { $names -contains $_.Name } |
    Select-Object Name, Protocol, LocalPorts, LocalAddresses, RemoteAddresses,
        @{ Name = 'Profiles'; Expression = { $_.Profiles.ToString() } },
        @{ Name = 'Action'; Expression = { $_.Action.ToString() } }
