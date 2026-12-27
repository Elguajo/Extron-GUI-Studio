# What dev.ps1 says when a machine is not ready (05-087). A fake dotnet stands in for each case, in a folder with a space;
# the script runs in a process of its own, so nothing of this machine changes.
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$shell = (Get-Process -Id $PID).Path
$work = Join-Path ([IO.Path]::GetTempPath()) "dev tests $([Guid]::NewGuid().ToString('N').Substring(0, 8))"
New-Item -ItemType Directory -Path "$work\copy of studio", "$work\empty" | Out-Null
Copy-Item -LiteralPath "$repo\dev.ps1" -Destination "$work\copy of studio"
$script:failed = 0

function New-Dotnet([string]$name, [string[]]$lines) {
    $folder = New-Item -ItemType Directory -Path "$work\$name"
    Set-Content -LiteralPath "$folder\dotnet.cmd" -Value (@('@echo off') + $lines) -Encoding ascii
    return "$folder\dotnet.cmd"
}

function Test-Case([string]$name, [string[]]$arguments, [int]$code, [string[]]$says, [switch]$Bare) {
    $saved = @{ Path = $env:Path; Root = $env:DOTNET_ROOT; Programs = $env:ProgramFiles; Native = $env:ProgramW6432; Local = $env:LOCALAPPDATA }
    try {
        if ($Bare) { $env:Path = "$env:SystemRoot\System32"; $env:DOTNET_ROOT = $null; $env:ProgramFiles = $env:ProgramW6432 = $env:LOCALAPPDATA = "$work\empty" }  # Windows copies ProgramW6432 over ProgramFiles
        $ErrorActionPreference = 'Continue'
        $output = & $shell -NoProfile -ExecutionPolicy Bypass -File "$work\copy of studio\dev.ps1" @arguments 2>&1 | Out-String -Width 400
        $exit = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = 'Stop'
        $env:Path = $saved.Path; $env:DOTNET_ROOT = $saved.Root; $env:ProgramFiles = $saved.Programs; $env:ProgramW6432 = $saved.Native; $env:LOCALAPPDATA = $saved.Local
    }
    $missing = @($says | Where-Object { -not $output.Contains($_) })
    if ($exit -eq $code -and $missing.Count -eq 0) { Write-Host "PASS $name"; return }
    $script:failed++
    Write-Host "FAIL $name`: exit $exit, expected $code. Not said: $($missing -join ' | ')`n$output"
}

try {
    $list = 'if "%1"=="--list-sdks" (echo 10.0.405 [C:\sdk]& exit /b 0)'
    $good = New-Dotnet 'good sdk' @($list, 'echo ran %*', 'exit /b 0')
    $broken = New-Dotnet 'no network' @($list, 'echo error NU1301: no connection', 'exit /b 1')
    $runtime = New-Dotnet 'runtime only' @('exit /b 0')
    $old = New-Dotnet 'old sdk' @('echo 8.0.100 [C:\sdk]')
    $checks = New-Dotnet 'checks' @($list, 'echo PASS one', 'echo SKIP the kit is missing', 'exit /b 0')

    Test-Case 'doctor: an SDK outside the PATH, folders with spaces' @('doctor', '-Dotnet', $good) 0 @('10.0.405', $good, 'not restored yet', 'Ready')
    if (Test-Path "$work\copy of studio\build") { $script:failed++; Write-Host 'FAIL doctor changed the folder' } else { Write-Host 'PASS doctor changes nothing' }
    Test-Case 'doctor: no .NET at all' @('doctor') 1 @('no .NET SDK was found', 'Do this: Install the .NET SDK 10 x64') -Bare
    Test-Case 'doctor: a runtime is not an SDK' @('doctor', '-Dotnet', $runtime) 1 @('has only the runtime, no SDK', 'Do this:')
    Test-Case 'doctor: an older SDK' @('doctor', '-Dotnet', $old) 1 @('has SDK 8.0.100', 'Do this:')
    Test-Case 'doctor: a wrong path' @('doctor', '-Dotnet', "$work\none\dotnet.exe") 1 @('there is no file', 'Do this:')
    Test-Case 'setup: restores, then builds' @('setup', '-Dotnet', $good) 0 @('ran restore desktop/Tests', 'ran publish desktop/Windows', 'Ready')
    Test-Case 'setup: a second time' @('setup', '-Dotnet', $good) 0 @('Ready')
    Test-Case 'setup: the packages do not come' @('setup', '-Dotnet', $broken) 1 @('NU1301', 'the packages were not restored', 'Do this: Check that this machine can open')
    Test-Case 'build: a failure names the log' @('build', '-Dotnet', $broken) 1 @('the editor was not built', 'build.log')
    # Any small program stands in for the editor
    Copy-Item -LiteralPath "$env:SystemRoot\System32\hostname.exe" -Destination (Join-Path (New-Item -ItemType Directory -Force -Path "$work\copy of studio\build\Studio") 'Extron.Studio.exe')
    Test-Case 'run: starts the built editor' @('run', '-Dotnet', $good) 0 @('Started:', 'Extron.Studio.exe')
    Test-Case 'test: counts and the log' @('test', 'core', '-Dotnet', $checks) 0 @('1 PASS, 1 SKIP', 'SKIP the kit is missing', 'test-core.log')
    Test-Case 'test: everything takes the common editor and Studio itself' @('test', '-Dotnet', $good) 0 @('ran run --project desktop/Tests -c Release -p:Edition=Jilo', '--smoke --export --extron', 'test-all-2.log')
    Test-Case 'test: a failure gives a code of its own' @('test', 'export', '-Dotnet', $broken) 1 @("the checks 'export' failed with exit code 1", 'Do this:')
    Test-Case 'test: an unknown scope' @('test', 'everything') 1 @('there are no checks named everything', 'core, canvas')
    Test-Case 'an unknown command' @('deploy') 1 @('there is no command deploy', 'Do this:')
    Test-Case 'no command: the list' @() 0 @('doctor', 'setup', 'GETTING_STARTED.md')
}
finally { Remove-Item -LiteralPath $work -Recurse -Force }
if ($script:failed) { Write-Host "$($script:failed) failed"; exit 1 }
exit 0
