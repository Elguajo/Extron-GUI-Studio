#Requires -Version 7.0
# Checks of RuntimeCheck.ps1 without the network: pwsh desktop/Installer/RuntimeCheck.Tests.ps1
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'RuntimeCheck.ps1')

function Check([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
    Write-Host "PASS $message"
}
function Fails([scriptblock]$action, [string]$expected, [string]$message) {
    try { & $action | Out-Null } catch { Check ("$_".Contains($expected)) "$message ($_)"; return }
    throw "Accepted: $message"
}

# The newest release is not the first in the list on purpose, and the two frameworks have numbers of their own
$index = @'
{ "latest-release": "10.0.16", "latest-sdk": "10.0.405", "releases": [
  { "release-version": "10.0.9", "runtime": { "version": "10.0.9" }, "windowsdesktop": { "version": "10.0.9" } },
  { "release-version": "10.0.16", "runtime": { "version": "10.0.16" }, "windowsdesktop": { "version": "10.0.17" } } ] }
'@ | ConvertFrom-Json -AsHashtable
function Package([string]$core, [string]$desktop) {
    @(@{ name = 'Microsoft.NETCore.App'; version = $core }, @{ name = 'Microsoft.WindowsDesktop.App'; version = $desktop })
}

Check (!(Get-OutdatedRuntime (Package '10.0.16' '10.0.17') $index)) 'the latest patch passes'
Check (!(Get-OutdatedRuntime (Package '10.0.20' '10.0.20') $index)) 'a patch newer than the list passes'
$old = @(Get-OutdatedRuntime (Package '10.0.9' '10.0.16') $index)
Check ($old.Count -eq 2 -and $old[0] -eq 'Microsoft.NETCore.App 10.0.9, the latest is 10.0.16') '10.0.9 is older than 10.0.16, each framework has its own latest'
Check (@(Get-OutdatedRuntime (Package '10.0.16-rtm.1' '10.0.17') $index).Count -eq 1) 'a preview of the latest patch is older than the patch'
Fails { Get-OutdatedRuntime @(@{ name = 'Microsoft.AspNetCore.App'; version = '10.0.16' }) $index } 'No rule' 'a framework nobody checks stops the build'
Fails { Get-OutdatedRuntime (Package '10.0.16' '10.0.17') @{ 'latest-release' = '10.0.18'; releases = @() } } 'does not describe' 'a list without its latest release stops the build'

$file = [IO.Path]::GetTempFileName()
try {
    '{ "runtimeOptions": { "framework": { "name": "Microsoft.WindowsDesktop.App", "version": "10.0.0" } } }' | Set-Content -LiteralPath $file
    Fails { Assert-CurrentRuntime $file } 'does not carry .NET' 'a package that relies on an installed .NET stops the build'

    # The whole check with the list given instead of fetched
    function Invoke-WebRequest { param($Uri, $TimeoutSec) if ($script:offline) { throw 'no network' } $script:asked = $Uri; @{ Content = ($index | ConvertTo-Json -Depth 5) } }
    $script:offline = $false
    @{ runtimeOptions = @{ includedFrameworks = (Package '10.0.14' '10.0.14') } } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $file
    Fails { Assert-CurrentRuntime $file } 'Install .NET SDK 10.0.405' 'an outdated package stops the build and names the SDK to install'
    Check ($script:asked.EndsWith('/10.0/releases.json')) 'the list of the package''s own channel is asked'
    @{ runtimeOptions = @{ includedFrameworks = (Package '10.0.16' '10.0.17') } } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $file
    Assert-CurrentRuntime $file
    $script:offline = $true
    Fails { Assert-CurrentRuntime $file } 'is unknown' 'without the list the build stops instead of guessing'
} finally { Remove-Item -LiteralPath $file }
