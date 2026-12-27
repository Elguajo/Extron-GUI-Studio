# Exercises compare.ps1 against real commits without touching either product repository.
$ErrorActionPreference = 'Stop'
if ($env:GIT_DIR -or $env:GIT_WORK_TREE -or $env:GIT_INDEX_FILE -or $env:GIT_COMMON_DIR) {
    throw 'Run these tests outside Git hooks with the default repository environment.'
}
$compare = Join-Path $PSScriptRoot 'compare.ps1'
$temporary = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).ProviderPath.TrimEnd(
    [IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar
)
$root = Join-Path $temporary "shared-compare-$([Guid]::NewGuid().ToString('N'))"
$here = Join-Path $root 'Here repository'
$other = Join-Path $root 'Other repository'

function Invoke-TestGit([string]$Repository, [string[]]$Arguments) {
    $said = & git -C $Repository @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git -C $Repository $($Arguments -join ' '): $said" }
    $said
}

function New-Fixture([string]$Repository, [string]$OwnText) {
    New-Item -ItemType Directory -Path $Repository | Out-Null
    Invoke-TestGit $Repository @('init', '--quiet')
    Invoke-TestGit $Repository @('config', 'user.name', 'Shared comparison test')
    Invoke-TestGit $Repository @('config', 'user.email', 'test@example.invalid')
    Invoke-TestGit $Repository @('config', 'commit.gpgsign', 'false')
    Invoke-TestGit $Repository @('config', 'core.hooksPath', '.git/no-hooks')
    Invoke-TestGit $Repository @('config', 'core.autocrlf', 'false')
    foreach ($directory in @('shared/own', 'shared/owned', 'tools/shared')) {
        New-Item -ItemType Directory -Path (Join-Path $Repository $directory) | Out-Null
    }
    Set-Content -LiteralPath (Join-Path $Repository 'tools/shared/paths.txt') -Encoding ASCII -Value @(
        'shared', 'stand[alone].txt', 'tools/shared', '!shared/guide.md', '!shared/own'
    )
    foreach ($file in @('shared/code.txt', 'shared/Case.txt', 'shared/name with space.txt',
            'shared/guide.md-backup', 'shared/owned/code.txt', 'stand[alone].txt')) {
        Set-Content -LiteralPath (Join-Path $Repository $file) -Encoding ASCII -Value 'same'
    }
    foreach ($file in @('shared/guide.md', 'shared/own/guide.md', 'private.txt')) {
        Set-Content -LiteralPath (Join-Path $Repository $file) -Encoding ASCII -Value $OwnText
    }
    Invoke-TestGit $Repository @('add', '-A')
    Invoke-TestGit $Repository @('commit', '--quiet', '-m', 'Fixture')
}

function Assert-Comparison([string]$Name, [int]$Expected, [string[]]$Text,
                           [string]$HereRef = 'HEAD', [string]$OtherRef = 'HEAD') {
    $output = (& $compare $other -Here $here -HereRef $HereRef -OtherRef $OtherRef) -join "`n"
    $code = $LASTEXITCODE
    if ($code -ne $Expected) { throw "$Name expected exit $Expected, got ${code}.`n$output" }
    foreach ($fragment in $Text) {
        if (-not $output.Contains($fragment)) { throw "$Name expected '$fragment'.`n$output" }
    }
    "PASS $Name"
}

New-Item -ItemType Directory -Path $root | Out-Null
try {
    New-Fixture $here 'Here owns this'
    New-Fixture $other 'Other owns this'
    $hereBase = Invoke-TestGit $here @('rev-parse', 'HEAD')
    $otherBase = Invoke-TestGit $other @('rev-parse', 'HEAD')

    Assert-Comparison 'Equal shared paths with different excluded paths' 0 @('matches: 7 paths')

    Set-Content -LiteralPath (Join-Path $here 'shared/code.txt') -Value 'uncommitted'
    Add-Content -LiteralPath (Join-Path $other 'tools/shared/paths.txt') -Value 'new uncommitted path'
    Assert-Comparison 'Dirty worktrees do not affect committed refs' 0 @('matches: 7 paths')
    Invoke-TestGit $here @('restore', '--', 'shared/code.txt')
    Invoke-TestGit $other @('restore', '--', 'tools/shared/paths.txt')

    foreach ($file in @('shared/code.txt', 'shared/guide.md-backup', 'shared/owned/code.txt')) {
        Set-Content -LiteralPath (Join-Path $other $file) -Encoding ASCII -Value 'changed'
    }
    Invoke-TestGit $other @('add', '-A')
    Invoke-TestGit $other @('commit', '--quiet', '-m', 'Content changes')
    Assert-Comparison 'Content changes, including paths next to exclusions' 1 @(
        'M shared/code.txt', 'M shared/guide.md-backup', 'M shared/owned/code.txt', '3 shared paths differ'
    )

    Invoke-TestGit $other @('mv', 'shared/name with space.txt', 'shared/renamed.txt')
    Invoke-TestGit $other @('mv', 'shared/Case.txt', 'shared/intermediate.txt')
    Invoke-TestGit $other @('mv', 'shared/intermediate.txt', 'shared/case.txt')
    Invoke-TestGit $other @('commit', '--quiet', '-m', 'Name changes')
    Assert-Comparison 'Name and case changes' 1 @(
        '- shared/name with space.txt', '+ shared/renamed.txt', '- shared/Case.txt', '+ shared/case.txt', '7 shared paths differ'
    )

    Invoke-TestGit $other @('update-index', '--chmod=+x', '--', 'stand[alone].txt')
    Invoke-TestGit $other @('commit', '--quiet', '-m', 'Mode change')
    Assert-Comparison 'Mode change on a literal manifest path' 1 @(
        'M stand[alone].txt', 'Here:  100644', 'Other: 100755', '8 shared paths differ'
    )

    Set-Content -LiteralPath (Join-Path $here 'shared/code.txt') -Encoding ASCII -Value 'new here HEAD'
    Invoke-TestGit $here @('add', '-A')
    Invoke-TestGit $here @('commit', '--quiet', '-m', 'Here advances')
    Assert-Comparison 'Both historical refs can be selected' 0 @('matches: 7 paths') $hereBase $otherBase

    Add-Content -LiteralPath (Join-Path $other 'tools/shared/paths.txt') -Encoding ASCII -Value '!shared/code.txt'
    Invoke-TestGit $other @('add', '-A')
    Invoke-TestGit $other @('commit', '--quiet', '-m', 'Manifest changed')
    Assert-Comparison 'Manifest differences are reported' 1 @('Manifest differs: tools/shared/paths.txt', '!shared/code.txt')

    Assert-Comparison 'Unknown ref fails distinctly' 2 @('Comparison failed') 'does-not-exist'
    Invoke-TestGit $other @('rm', '--quiet', '--', 'tools/shared/paths.txt')
    Invoke-TestGit $other @('commit', '--quiet', '-m', 'Manifest removed')
    Assert-Comparison 'Missing manifest fails distinctly' 2 @('Missing or invalid manifest tools/shared/paths.txt')
}
finally {
    $resolvedRoot = (Resolve-Path -LiteralPath $root).ProviderPath
    if ((Split-Path -Parent $resolvedRoot) -ne $temporary -or (Split-Path -Leaf $resolvedRoot) -notlike 'shared-compare-*') {
        throw "Unexpected test directory '$resolvedRoot'."
    }
    Remove-Item -LiteralPath $resolvedRoot -Recurse -Force
}
