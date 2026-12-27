# Exercise the actual merge command in disposable repositories, never in the checkout running CI.
param([string]$Script = (Join-Path $PSScriptRoot 'take.ps1'))
$ErrorActionPreference = 'Stop'
$Script = (Resolve-Path -LiteralPath $Script).Path
if ($env:GIT_DIR -or $env:GIT_WORK_TREE -or $env:GIT_INDEX_FILE -or $env:GIT_COMMON_DIR) {
    throw 'Run these tests outside Git hooks with the default repository environment.'
}

function Invoke-TestGit {
    $result = & git @args 2>&1
    if ($LASTEXITCODE) { throw "git $args failed: $result" }
    $result
}

function Assert-Equal($actual, $expected) {
    if ("$actual" -cne "$expected") { throw "Expected [$expected], got [$actual]" }
}

function Save-Revision($name) {
    Invoke-TestGit add -A
    Invoke-TestGit commit -qm $name
    Invoke-TestGit rev-parse HEAD
}

function Invoke-Transfer([bool]$success) {
    $log = & pwsh -NoProfile -File tools/shared/take.ps1 source 2>&1
    if (($LASTEXITCODE -eq 0) -ne $success) { throw "Unexpected exit $LASTEXITCODE from take.ps1: $log" }
}

function Test-Transfer($name, [scriptblock]$incoming, [scriptblock]$check) {
    $root = [IO.Directory]::CreateTempSubdirectory('shared take ').FullName
    Push-Location -LiteralPath $root
    try {
        Invoke-TestGit init -q -b local
        Invoke-TestGit config user.name 'Merge tests'
        Invoke-TestGit config user.email 'test@example.invalid'
        Invoke-TestGit config commit.gpgSign false
        Invoke-TestGit config core.hooksPath .git/no-hooks
        Invoke-TestGit config core.autocrlf false
        Invoke-TestGit config core.safecrlf false
        New-Item -ItemType Directory -Path tools/shared,desktop/Core,private | Out-Null
        Copy-Item -LiteralPath $Script -Destination tools/shared/take.ps1
        Copy-Item -LiteralPath "$PSScriptRoot/paths.txt" -Destination tools/shared/
        Set-Content .gitignore '/cache/'
        Set-Content desktop/Core/a 'base'
        Set-Content desktop/Core/AGENTS.md 'base guide'
        Set-Content private/product 'base product'
        $base = Save-Revision base
        Invoke-TestGit switch -qc source
        & $incoming
        $source = Save-Revision incoming
        Invoke-TestGit switch -q local
        Set-Content private/product 'our product'
        Set-Content desktop/Core/AGENTS.md 'our guide'
        $local = Save-Revision local
        & $check
        Assert-Equal (Invoke-TestGit status --porcelain) ''
        Assert-Equal (Get-Content private/product) 'our product'
        Assert-Equal (Get-Content desktop/Core/AGENTS.md) 'our guide'
        Write-Output "PASS $name"
    } catch {
        $script:failures++
        Write-Warning "$name failed: $_"
    } finally {
        Pop-Location
        # Only the directory returned by CreateTempSubdirectory belongs to this case.
        if ((Split-Path $root -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\','/') -and
            (Split-Path $root -Leaf) -like 'shared take *') {
            Remove-Item -LiteralPath $root -Recurse -Force
        }
    }
}

function Assert-Refused {
    Invoke-Transfer $false
    Assert-Equal (Invoke-TestGit rev-parse HEAD) $local
    Assert-Equal (Test-Path .git/MERGE_HEAD) $false
    Assert-Equal (Invoke-TestGit rev-parse 'HEAD^{tree}') (Invoke-TestGit write-tree)
}

$failures = 0
Test-Transfer 'merge only shared files, preserve ignored files and repeat safely' {
    Set-Content desktop/Core/a 'incoming'
    Set-Content 'desktop/Core/новый файл' 'added'
    Set-Content desktop/Core/AGENTS.md 'their guide'
    Set-Content private/product 'their product'
    New-Item -ItemType Directory cache | Out-Null
    Set-Content cache/local 'their file'
    Invoke-TestGit add -f cache/local
} {
    New-Item -ItemType Directory cache -Force | Out-Null
    Set-Content cache/local 'ours'
    Invoke-Transfer $true
    Assert-Equal (Invoke-TestGit show -s --format=%P HEAD) "$local $source"
    Assert-Equal (Get-Content desktop/Core/a) 'incoming'
    Assert-Equal (Get-Content 'desktop/Core/новый файл') 'added'
    Assert-Equal (Get-Content cache/local) 'ours'
    $merged = Invoke-TestGit rev-parse HEAD
    Invoke-Transfer $true
    Assert-Equal (Invoke-TestGit rev-parse HEAD) $merged
}

Test-Transfer 'rename within shared and delete a private file upstream' {
    Invoke-TestGit mv desktop/Core/a desktop/Core/b
    Invoke-TestGit rm -q private/product
} {
    Invoke-Transfer $true
    Assert-Equal (Test-Path desktop/Core/a) $false
    Assert-Equal (Get-Content desktop/Core/b) 'base'
}

Test-Transfer 'shared deletion' { Invoke-TestGit rm -q desktop/Core/a } {
    Invoke-Transfer $true
    Assert-Equal (Test-Path desktop/Core/a) $false
}

Test-Transfer 'reverting a transfer does not erase its ancestry' {
    Set-Content desktop/Core/a 'new'
} {
    Invoke-Transfer $true
    Invoke-TestGit revert --no-edit -m 1 HEAD | Out-Null
    $undo = Invoke-TestGit rev-parse HEAD
    Invoke-Transfer $true
    Assert-Equal (Invoke-TestGit rev-parse HEAD) $undo
    Assert-Equal (Get-Content desktop/Core/a) 'base'
    Invoke-TestGit revert --no-edit $undo | Out-Null
    Assert-Equal (Get-Content desktop/Core/a) 'new'
}

Test-Transfer 'uncommitted work stays untouched' { Set-Content desktop/Core/a 'new' } {
    Set-Content desktop/Core/a 'work in progress'
    Assert-Refused
    Assert-Equal (Get-Content desktop/Core/a) 'work in progress'
    Invoke-TestGit restore -- desktop/Core/a
}

Test-Transfer 'conflict keeps source parent and abort restores the local version' {
    Set-Content desktop/Core/a 'theirs'
} {
    Set-Content desktop/Core/a 'ours'
    $before = Save-Revision conflicting
    Invoke-Transfer $false
    Assert-Equal (Invoke-TestGit rev-parse MERGE_HEAD) $source
    Assert-Equal (Invoke-TestGit diff --name-only --diff-filter=U) 'desktop/Core/a'
    Invoke-TestGit merge --abort
    Assert-Equal (Invoke-TestGit rev-parse HEAD) $before
    Assert-Equal (Get-Content desktop/Core/a) 'ours'
}

Test-Transfer 'clean index with another merge pending' {
    Set-Content desktop/Core/a 'incoming'
} {
    $pending = Invoke-TestGit commit-tree 'HEAD^{tree}' -p $base -m pending
    Invoke-TestGit merge -s ours --no-commit --no-ff $pending | Out-Null
    Assert-Equal (Invoke-TestGit status --porcelain) ''
    Invoke-Transfer $false
    Assert-Equal (Invoke-TestGit rev-parse MERGE_HEAD) $pending
    Assert-Equal (Invoke-TestGit rev-parse HEAD) $local
    Invoke-TestGit merge --abort
}

Test-Transfer 'manifest change requires an explicit decision' {
    Add-Content tools/shared/paths.txt private
    Set-Content private/new 'new'
} { Assert-Refused }

Test-Transfer 'shared to private rename' { Invoke-TestGit mv desktop/Core/a private/a } { Assert-Refused }
Test-Transfer 'private to shared rename' { Invoke-TestGit mv private/product desktop/Core/b } { Assert-Refused }
Test-Transfer 'ignored collision in shared paths' {
    Set-Content desktop/Core/ignored 'incoming'
} {
    Add-Content .git/info/exclude '/desktop/Core/ignored'
    Set-Content desktop/Core/ignored 'ours'
    Assert-Refused
    Assert-Equal (Get-Content desktop/Core/ignored) 'ours'
}

if ($failures) { throw "$failures transfer tests failed." }
