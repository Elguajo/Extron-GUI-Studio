<#
Compares the committed shared core of two local repositories.

  ./tools/shared/compare.ps1 'D:\DEV\Extron GUI Studio'
  ./tools/shared/compare.ps1 ../studio -HereRef HEAD -OtherRef main

The manifest comes from each selected commit. Exit 0 means equal, 1 means
different, and 2 means the comparison could not be made.
#>
param(
    [Parameter(Mandatory, Position = 0)][string]$Other,
    [string]$Here = (Join-Path $PSScriptRoot '../..'),
    [string]$HereRef = 'HEAD',
    [string]$OtherRef = 'HEAD'
)
$ErrorActionPreference = 'Stop'
$manifest = 'tools/shared/paths.txt'

function Invoke-Git([string]$Repository, [string[]]$Arguments) {
    $said = & git -C $Repository @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git -C $Repository $($Arguments -join ' '): $said" }
    $said
}

function Get-ManifestEntry([string]$Repository, [string]$Commit) {
    $entry = @(Invoke-Git $Repository @('ls-tree', '--full-tree', $Commit, '--', $manifest))
    if ($entry.Count -ne 1 -or $entry[0] -notmatch '^100(644|755) blob ') {
        throw "Missing or invalid manifest $manifest in $Repository at $Commit."
    }
    $entry[0]
}

function Get-SharedTree([string]$Repository, [string]$Commit, [string[]]$Included, [string[]]$Excluded) {
    # Git's quoted paths are unambiguous even with tabs, newlines, or non-ASCII names.
    # Use literal pathspecs so path names in the manifest cannot select unrelated files.
    $command = @('--literal-pathspecs', '-c', 'core.quotePath=true', 'ls-tree', '-r', '--full-tree', $Commit, '--')
    $tree = [System.Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($entry in @(Invoke-Git $Repository ($command + $Included))) {
        $separator = $entry.IndexOf("`t")
        $tree.Add($entry.Substring($separator + 1), $entry.Substring(0, $separator))
    }
    # ls-tree does not support exclude pathspecs; ask Git for the excluded paths separately.
    if ($Excluded.Count -gt 0) {
        foreach ($entry in @(Invoke-Git $Repository ($command + $Excluded))) {
            $tree.Remove($entry.Substring($entry.IndexOf("`t") + 1)) | Out-Null
        }
    }
    return ,$tree
}

try {
    $hereCommit = Invoke-Git $Here @('rev-parse', '--verify', '--end-of-options', "$HereRef^{commit}")
    $otherCommit = Invoke-Git $Other @('rev-parse', '--verify', '--end-of-options', "$OtherRef^{commit}")
    "Here:  $Here ($HereRef $hereCommit)"
    "Other: $Other ($OtherRef $otherCommit)"

    $hereManifest = Get-ManifestEntry $Here $hereCommit
    $otherManifest = Get-ManifestEntry $Other $otherCommit
    if ($hereManifest -cne $otherManifest) {
        "Manifest differs: $manifest"
        "  Here:  $hereManifest"
        Invoke-Git $Here @('show', "${hereCommit}:$manifest") | ForEach-Object { "    $_" }
        "  Other: $otherManifest"
        Invoke-Git $Other @('show', "${otherCommit}:$manifest") | ForEach-Object { "    $_" }
        exit 1
    }
    $lines = @(Invoke-Git $Here @('show', "${hereCommit}:$manifest") | Where-Object { $_ })
    $included = @($lines | Where-Object { $_ -notlike '!*' })
    $excluded = @($lines | Where-Object { $_ -like '!*' } | ForEach-Object { $_.Substring(1) })
    if ($included.Count -eq 0 -or $excluded -contains '') { throw "Invalid paths in $manifest." }

    $left = Get-SharedTree $Here $hereCommit $included $excluded
    $right = Get-SharedTree $Other $otherCommit $included $excluded
    $paths = [System.Collections.Generic.HashSet[string]]::new($left.Keys, [StringComparer]::Ordinal)
    $paths.UnionWith($right.Keys)
    $different = 0
    foreach ($path in ($paths | Sort-Object)) {
        if (-not $left.ContainsKey($path)) {
            "+ $path (only Other)"
        }
        elseif (-not $right.ContainsKey($path)) {
            "- $path (only Here)"
        }
        elseif ($left[$path] -cne $right[$path]) {
            "M $path"
            "  Here:  $($left[$path])"
            "  Other: $($right[$path])"
        }
        else { continue }
        $different++
    }
    if ($different -gt 0) {
        "$different shared paths differ (Here: $($left.Count), Other: $($right.Count))."
        exit 1
    }
    "Shared core matches: $($left.Count) paths."
    exit 0
}
catch {
    "Comparison failed: $($_.Exception.Message)"
    exit 2
}
