<#
Takes the work of a sister repository into this one (docs/shared-core.ru.md): the folders of paths.txt are merged as Git
does, everything else stays as it is here. One local commit, nothing is pushed.

  git remote add studio https://github.com/Elguajo/Extron-GUI-Studio.git     # once
  ./tools/shared/take.ps1 studio/main
#>
param([Parameter(Mandatory)][string]$From)
$ErrorActionPreference = 'Stop'
Set-Location (git rev-parse --show-toplevel)

function Invoke-Git {
    $said = & git -c core.safecrlf=false @args 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' '): $said" }
    $said
}

if (Invoke-Git status --porcelain) { throw 'Commit or put aside your changes first: the merge must start from a clean tree.' }
$commit = Invoke-Git rev-parse --verify "$From^{commit}"
if (-not (git merge-base HEAD $commit)) { throw "$From has no common history with this repository." }
git merge-base --is-ancestor $commit HEAD
if ($LASTEXITCODE -eq 0) { "Everything of $From is here already."; exit }

# A line with "!" is a file each repository keeps for itself inside a shared folder: its guides
$lines = @(Get-Content (Join-Path $PSScriptRoot paths.txt) | Where-Object { $_ })
$others = @('.') + ($lines | Where-Object { $_ -notlike '!*' } | ForEach-Object { ":(exclude)$_" })
$own = @($lines | Where-Object { $_ -like '!*' } | ForEach-Object { $_.Substring(1) })
function Restore-Here([string[]]$paths) {
    Invoke-Git reset --quiet HEAD '--' @paths | Out-Null
    if (Invoke-Git diff --name-only '--' @paths) { Invoke-Git checkout --quiet '--' @paths | Out-Null }
    Invoke-Git clean -fdq '--' @paths | Out-Null
}
# A conflict ends it with an error too; those in the shared folders are left to resolve
& git -c core.safecrlf=false merge --no-commit --no-ff --quiet $commit 2>&1 | Out-Null
if (-not (Test-Path (Invoke-Git rev-parse --git-path MERGE_HEAD))) { throw "The merge of $From did not start." }
# The tree was clean, so what differs outside the shared folders came with the merge
Restore-Here $others
foreach ($path in $own) { Restore-Here $path }

$open = @(Invoke-Git diff --name-only --diff-filter=U)
if ($open) {
    "Conflicts to resolve, then git commit (or git merge --abort):"
    $open
    exit 1
}
Invoke-Git commit --quiet -m "Take the shared core from $From ($("$commit".Substring(0, 7)))" | Out-Null
"Taken from ${From}:"
Invoke-Git diff --shortstat HEAD~1 HEAD
