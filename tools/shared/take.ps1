#requires -Version 7.0
<#
Takes the work of a sister repository into this one: the folders of paths.txt are merged as Git
does, everything else stays as it is here. One local commit, nothing is pushed.

The core is edited in Studio, and take-studio.yml of Jilo runs this script every hour. By hand:

  git remote add studio https://github.com/Elguajo/Extron-GUI-Studio.git     # once
  ./tools/shared/take.ps1 studio/main
#>
param([Parameter(Mandatory)][string]$From)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Set-Location (git rev-parse --show-toplevel)

function Invoke-Git {
    $said = & git -c core.safecrlf=false @args 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' '): $said" }
    $said
}

# Git uses NUL separators for names that may need quoting or contain spaces.
# They are UTF-8 whatever the console is set to.
function Read-GitFields {
    $console = [Console]::OutputEncoding
    try {
        [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
        $raw = (Invoke-Git @args) -join "`n"
    }
    finally { [Console]::OutputEncoding = $console }
    if ($raw) { $raw.Split([char]0, [StringSplitOptions]::RemoveEmptyEntries) }
}

function Assert-Ready {
    foreach ($state in @('MERGE_HEAD', 'CHERRY_PICK_HEAD', 'REVERT_HEAD', 'REBASE_HEAD',
            'rebase-merge', 'rebase-apply', 'sequencer', 'BISECT_START')) {
        if (Test-Path (Invoke-Git rev-parse --git-path $state)) {
            throw "Finish or abort the current Git operation ($state) before taking the shared core."
        }
    }
    if (Invoke-Git status --porcelain=v1 --untracked-files=all) {
        throw 'Commit or put aside your changes first: the merge must start from a clean tree.'
    }
}

Assert-Ready
$head = Invoke-Git rev-parse HEAD
$commit = Invoke-Git rev-parse --verify --end-of-options "$From^{commit}"
$bases = @(Invoke-Git merge-base --all $head $commit)
& git merge-base --is-ancestor $commit $head
if ($LASTEXITCODE -eq 0) {
    "The commit of $From is already in this branch's history. No merge was made. To restore a reverted merge, revert its revert."
    exit
}
if ($LASTEXITCODE -ne 1) { throw "Could not check the ancestry of $From." }

# Both programs must agree on the boundary before taking any content across it.
$manifest = 'tools/shared/paths.txt'
if ((Invoke-Git rev-parse "${head}:$manifest") -cne (Invoke-Git rev-parse "${commit}:$manifest")) {
    throw "The two versions of $manifest differ. Agree on the new shared paths before transferring changes."
}
$lines = @(Invoke-Git show "${head}:$manifest" | Where-Object { $_ })
$shared = @($lines | Where-Object { $_ -notlike '!*' })
$own = @($lines | Where-Object { $_ -like '!*' } | ForEach-Object { $_.Substring(1) })

function Is-Under([string]$path, [string[]]$folders) {
    foreach ($folder in $folders) {
        if ($path -ceq $folder -or $path.StartsWith("$folder/", [StringComparison]::Ordinal)) { return $true }
    }
    return $false
}

function Is-Shared([string]$path) {
    (Is-Under $path $shared) -and -not (Is-Under $path $own)
}

function Assert-NoBoundaryRename([string]$base, [string]$tip) {
    $renames = @(Read-GitFields diff --name-status -z --find-renames --diff-filter=R -l0 $base $tip --)
    for ($i = 0; $i -lt $renames.Count; $i += 3) {
        $fromPath = $renames[$i + 1]
        $toPath = $renames[$i + 2]
        if ((Is-Shared $fromPath) -ne (Is-Shared $toPath)) {
            throw "A rename crosses the shared boundary: $fromPath -> $toPath. Resolve that move before transferring."
        }
    }
}

function Assert-PrivatePathsUnchanged([string[]]$paths) {
    foreach ($path in $paths) {
        if (-not (Is-Shared $path)) { throw "The merge would change the private path $path." }
    }
}

function Assert-NoIgnoredCollision([string[]]$paths) {
    if (-not $paths) { return }
    $comparison = if ($IsWindows) { [StringComparison]::OrdinalIgnoreCase } else { [StringComparison]::Ordinal }
    foreach ($ignoredPath in @(Read-GitFields ls-files --others --ignored --exclude-standard --directory -z)) {
        $ignored = $ignoredPath.TrimEnd('/')
        foreach ($path in $paths) {
            if ($ignored.Equals($path, $comparison) -or
                $ignored.StartsWith("$path/", $comparison) -or $path.StartsWith("$ignored/", $comparison)) {
                throw "The merge would collide with the ignored local path $ignoredPath. Move it aside before transferring."
            }
        }
    }
}

foreach ($base in $bases) {
    Assert-NoBoundaryRename $base $head
    Assert-NoBoundaryRename $base $commit
}

# Build a tree with shared paths from the source and private paths from HEAD. The temporary
# index never touches the real index or worktree, including ignored files. Using a child of
# the original source preserves its merge bases when Git performs the three-way merge.
$changed = @(Read-GitFields diff --name-only -z --no-renames $head $commit -- |
    Where-Object { Is-Shared $_ })
$tempPrefix = Join-Path ([IO.Path]::GetTempPath()) ("take-shared-" + [guid]::NewGuid())
$indexFile = "$tempPrefix.index"
$pathFile = "$tempPrefix.paths"
$previousIndex = $env:GIT_INDEX_FILE
try {
    $env:GIT_INDEX_FILE = $indexFile
    Invoke-Git read-tree $head | Out-Null
    if ($changed) {
        [IO.File]::WriteAllText($pathFile, (($changed -join [char]0) + [char]0), [Text.UTF8Encoding]::new($false))
        Invoke-Git --literal-pathspecs restore "--source=$commit" --staged "--pathspec-from-file=$pathFile" --pathspec-file-nul | Out-Null
    }
    $tree = Invoke-Git write-tree
    Assert-PrivatePathsUnchanged @(Read-GitFields diff --name-only -z --no-renames $head $tree --)
    $projected = Invoke-Git commit-tree $tree -p $commit -m 'Shared paths only for transfer'
}
finally {
    $env:GIT_INDEX_FILE = $previousIndex
    Remove-Item -LiteralPath $indexFile, "$indexFile.lock", $pathFile -Force -ErrorAction SilentlyContinue
}

foreach ($base in $bases) { Assert-NoBoundaryRename $base $projected }
Assert-Ready
if ((Invoke-Git rev-parse HEAD) -cne $head) { throw 'HEAD changed while preparing the transfer. Run it again.' }
# Git may overwrite ignored files during a non-fast-forward merge even with --no-overwrite-ignore.
Assert-NoIgnoredCollision $changed

$message = "Take the shared core from $From ($($commit.Substring(0, 7)))"
$mergeHeadPath = Invoke-Git rev-parse --path-format=absolute --git-path MERGE_HEAD
$mergeOutput = & git -c core.safecrlf=false merge --no-commit --no-ff --no-overwrite-ignore --no-autostash --quiet -m $message $projected 2>&1
$mergeExit = $LASTEXITCODE
if (-not (Test-Path $mergeHeadPath) -or (Get-Content -LiteralPath $mergeHeadPath -Raw).Trim() -cne $projected) {
    throw "The merge of $From did not start: $mergeOutput"
}

try {
    # Git used the projected tree to merge. Restore the actual source as the merge parent
    # before exposing any conflicts to the user or committing the transfer.
    $mergeHeadTemp = "$mergeHeadPath.take-$([guid]::NewGuid())"
    try {
        [IO.File]::WriteAllText($mergeHeadTemp, "$commit`n", [Text.UTF8Encoding]::new($false))
        [IO.File]::Move($mergeHeadTemp, $mergeHeadPath, $true)
    }
    finally {
        Remove-Item -LiteralPath $mergeHeadTemp -Force -ErrorAction SilentlyContinue
    }
    $open = @(Read-GitFields diff --name-only -z --diff-filter=U)
    Assert-PrivatePathsUnchanged @(Read-GitFields diff --cached --name-only -z --no-renames $head --)
    Assert-PrivatePathsUnchanged @(Read-GitFields diff --name-only -z --no-renames --)
    Assert-PrivatePathsUnchanged @(Read-GitFields ls-files --others --exclude-standard -z)
    if ($mergeExit -ne 0 -and ($mergeExit -ne 1 -or -not $open)) {
        throw "The merge of $From failed: $mergeOutput"
    }
}
catch {
    Invoke-Git merge --abort | Out-Null
    throw
}

if ($open) {
    "Conflicts to resolve, then git commit (or git merge --abort):"
    $open
    exit 1
}
Invoke-Git commit --quiet -m $message | Out-Null
"Taken from ${From}:"
Invoke-Git diff --shortstat $head HEAD
