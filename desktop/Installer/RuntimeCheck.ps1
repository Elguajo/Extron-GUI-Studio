# The installer carries its own .NET, so Windows Update never repairs it: a setup with an old runtime keeps its holes
# until the next setup (05-008). Microsoft's list of releases says which patch is the latest of the channel.

# The frameworks of a self-contained build that are older than the channel's latest release, as text; empty when none.
# $included is includedFrameworks of the app's runtimeconfig.json, $index the parsed releases.json.
function Get-OutdatedRuntime($included, $index) {
    $latest = $index['releases'] | Where-Object { $_['release-version'] -eq $index['latest-release'] } | Select-Object -First 1
    if (!$latest) { throw "The list of .NET releases does not describe its latest release $($index['latest-release'])." }
    $parts = @{ 'Microsoft.NETCore.App' = 'runtime'; 'Microsoft.WindowsDesktop.App' = 'windowsdesktop' }
    foreach ($framework in $included) {
        $name = $framework['name']
        if (!$parts.ContainsKey($name)) { throw "No rule to check $name in the package." }
        $current = $latest[$parts[$name]]['version']
        # A preview is older than its release, as [semver] orders them; [version] cannot read it
        if ([semver]$framework['version'] -lt [semver]$current) { "$name $($framework['version']), the latest is $current" }
    }
}

# Stops the build when the package's .NET is not the latest patch, or when that cannot be found out.
function Assert-CurrentRuntime([string]$runtimeConfig) {
    $included = @((Get-Content -Raw -LiteralPath $runtimeConfig | ConvertFrom-Json -AsHashtable)['runtimeOptions']['includedFrameworks'] | Where-Object { $_ })
    if (!($included | Where-Object { $_['name'] -eq 'Microsoft.NETCore.App' })) { throw "The package does not carry .NET: $runtimeConfig" }
    $channel = ($included[0]['version'] -split '\.')[0..1] -join '.'
    $url = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$channel/releases.json"
    $skip = 'Use -SkipRuntimeCheck only for a build that is not published.'
    try { $index = (Invoke-WebRequest -Uri $url -TimeoutSec 60).Content | ConvertFrom-Json -AsHashtable }
    catch { throw "The latest .NET $channel is unknown, $url did not answer: $($_.Exception.Message) $skip" }
    $outdated = @(Get-OutdatedRuntime $included $index)
    if ($outdated) {
        throw "The package would carry an outdated .NET: $($outdated -join '; '). Install .NET SDK $($index['latest-sdk']) and build again. $skip"
    }
    Write-Host ".NET in the package: $($included[0]['version']), the latest of $channel"
}
