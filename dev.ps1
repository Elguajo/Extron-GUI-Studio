# One entry for a contributor: check the machine, prepare a clone, build, run and test Studio.
#   .\dev.ps1 doctor | setup | build | run | test [all | core | canvas | control | window | export | gdl]
# It runs the same dotnet commands as docs/development/TESTING.md. It installs nothing and changes neither the system PATH
# nor the PowerShell policy. Windows PowerShell 5.1 and PowerShell 7 both run it.
param(
    [Parameter(Position = 0)][string]$Command = 'help',
    [Parameter(Position = 1)][string]$Scope = 'all',
    # dotnet.exe of an SDK that is not on the PATH, for example "D:\my tools\dotnet\dotnet.exe"
    [string]$Dotnet
)

$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$logs = Join-Path $repo 'build\dev'
$studio = Join-Path $repo 'build\Studio\Extron.Studio.exe'
$sdkPage = 'https://dotnet.microsoft.com/download/dotnet/10.0'
# The common editor is checked on the neutral edition editions/Jilo, what Studio adds to it on Studio itself
$common = @('run', '--project', 'desktop/Tests', '-c', 'Release', '-p:Edition=Jilo')
$own = @('run', '--project', 'desktop/Tests', '-c', 'Release', '--', '--smoke', '--export', '--extron')
$scopes = [ordered]@{
    all     = $common, $own
    core    = , @('run', '--project', 'desktop/CoreTests', '-c', 'Release')
    canvas  = , ($common + @('--', '--canvas', '--arrange'))
    control = , ($common + @('--', '--control', '--toolbar'))
    window  = , ($common + @('--', '--editor', '--tabs'))
    export  = , $own
    gdl     = , @('test', 'lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests', '-c', 'Release')
}

# A failure the user can act on: what is wrong and the one thing to do
function Stop-Dev([string]$problem, [string]$action) {
    Write-Host ''
    Write-Host "Stopped: $problem" -ForegroundColor Red
    Write-Host "Do this: $action"
    exit 1
}

function Show-Line([string]$name, [string]$value) { Write-Host ('  {0,-14}{1}' -f $name, $value) }

# The SDK versions of one dotnet.exe; a runtime alone gives none
function Get-Sdks([string]$path) {
    try { return @(& $path --list-sdks 2>$null | ForEach-Object { if ("$_" -match '^(\d+\.\d+\.\d+\S*) ') { $Matches[1] } }) }
    catch { return @() }
}

function Find-Sdk {
    if ($Dotnet) {
        if (-not (Test-Path -LiteralPath $Dotnet -PathType Leaf)) {
            Stop-Dev "there is no file $Dotnet." 'Give -Dotnet the full path of dotnet.exe in the SDK folder, in quotes.'
        }
        $candidates = @((Resolve-Path -LiteralPath $Dotnet).ProviderPath)
    }
    else {
        $candidates = @(Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | ForEach-Object { $_.Source })
        foreach ($folder in @($env:DOTNET_ROOT, "$env:ProgramFiles\dotnet", "$env:LOCALAPPDATA\Microsoft\dotnet")) {
            if ($folder) { $candidates += Join-Path $folder 'dotnet.exe' }
        }
        $candidates = @($candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -Unique)
    }
    $seen = @()
    foreach ($candidate in $candidates) {
        $versions = @(Get-Sdks $candidate)
        $fit = @($versions | Where-Object { $_ -like '10.*' })
        if ($fit.Count -gt 0) { return [pscustomobject]@{ Path = $candidate; Version = $fit[-1] } }
        $seen += if ($versions.Count -gt 0) { "$candidate has SDK $($versions -join ', ')" } else { "$candidate has only the runtime, no SDK" }
    }
    $problem = if ($seen.Count -gt 0) { "no .NET SDK 10 was found: $($seen -join '; ')." } else { 'no .NET SDK was found.' }
    Stop-Dev $problem "Install the .NET SDK 10 x64 from $sdkPage, open a new PowerShell window and repeat the command. If it is installed elsewhere, add -Dotnet `"<folder>\dotnet.exe`"."
}

# Runs dotnet in the repository, shows the output and keeps it. Returns the exit code.
function Invoke-Dotnet($sdk, [string]$log, [string[]]$arguments) {
    New-Item -ItemType Directory -Path $logs -Force | Out-Null
    $file = Join-Path $logs "$log.log"
    $before = @{ Root = $env:DOTNET_ROOT; Encoding = [Console]::OutputEncoding; Preference = $ErrorActionPreference }
    Write-Host "> dotnet $($arguments -join ' ')"
    Push-Location -LiteralPath $repo
    try {
        # The tests start by their own .exe, which finds an SDK outside the usual folders only by this. For this run alone.
        $env:DOTNET_ROOT = Split-Path -Parent $sdk.Path
        [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
        $ErrorActionPreference = 'Continue'  # 5.1 takes a line on stderr for a failure
        & $sdk.Path @arguments 2>&1 | ForEach-Object { "$_" } | Tee-Object -FilePath $file | Out-Host
        return $LASTEXITCODE
    }
    finally {
        Pop-Location
        $env:DOTNET_ROOT = $before.Root
        [Console]::OutputEncoding = $before.Encoding
        $ErrorActionPreference = $before.Preference
    }
}

function Invoke-Doctor {
    Write-Host 'Machine'
    $windows = [Environment]::OSVersion.Platform -eq 'Win32NT'
    $architecture = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
    Show-Line 'System' "$([Environment]::OSVersion.VersionString), $architecture"
    Show-Line 'PowerShell' $PSVersionTable.PSVersion
    $git = Get-Command git -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    Show-Line 'Git' $(if ($git) { $git.Source } else { 'not found. Building works without it, sending a change does not' })
    if (-not $windows -or $architecture -ne 'AMD64') {
        Stop-Dev 'the editor needs Windows x64.' 'On another system run only the core checks: dotnet run --project desktop/CoreTests -c Release'
    }
    $sdk = Find-Sdk
    Show-Line '.NET SDK' "$($sdk.Version), $($sdk.Path)"
    $restored = Test-Path -LiteralPath (Join-Path $repo 'desktop/Tests/obj/project.assets.json')
    Show-Line 'Packages' $(if ($restored) { 'restored' } else { 'not restored yet, setup downloads them from nuget.org' })
    Show-Line 'Editor' $(if (Test-Path -LiteralPath $studio) { $studio } else { 'not built yet' })
    Show-Line 'Not needed' 'GUI Designer, ExporterKit and NSIS. Without the kit its checks say SKIP'
    return $sdk
}

function Invoke-Build($sdk) {
    if ((Invoke-Dotnet $sdk 'build' @('publish', 'desktop/Windows', '-c', 'Release', '-o', 'build/Studio')) -ne 0) {
        Stop-Dev 'the editor was not built.' "Close Studio if it runs from build\Studio, then read the first line with 'error' in $(Join-Path $logs 'build.log')"
    }
    Write-Host "Built: $studio"
}

switch ($Command) {
    'doctor' {
        $null = Invoke-Doctor
        Write-Host 'Ready. Next: .\dev.ps1 setup'
    }
    'setup' {
        $sdk = Invoke-Doctor
        if ((Invoke-Dotnet $sdk 'restore' @('restore', 'desktop/Tests')) -ne 0) {
            Stop-Dev 'the packages were not restored.' "Check that this machine can open https://api.nuget.org/v3/index.json and repeat setup. Details: $(Join-Path $logs 'restore.log')"
        }
        Invoke-Build $sdk
        Write-Host 'Ready. Next: .\dev.ps1 test core, then .\dev.ps1 run'
    }
    'build' { Invoke-Build (Find-Sdk) }
    'run' {
        if (-not (Test-Path -LiteralPath $studio)) { Invoke-Build (Find-Sdk) }
        # The published editor needs the desktop runtime, which the SDK brings
        $root = $env:DOTNET_ROOT
        try {
            $env:DOTNET_ROOT = Split-Path -Parent (Find-Sdk).Path
            Start-Process -FilePath $studio -WorkingDirectory (Split-Path -Parent $studio)
        }
        finally { $env:DOTNET_ROOT = $root }
        Write-Host "Started: $studio. After a change run .\dev.ps1 build first"
    }
    'test' {
        if (-not $scopes.Contains($Scope)) { Stop-Dev "there are no checks named $Scope." "Choose one of: $($scopes.Keys -join ', ')" }
        $sdk = Find-Sdk
        $code = 0
        $lines = @()
        $runs = $scopes[$Scope]
        for ($i = 0; $i -lt $runs.Count -and $code -eq 0; $i++) {
            $name = if ($runs.Count -eq 1) { "test-$Scope" } else { "test-$Scope-$($i + 1)" }
            $code = Invoke-Dotnet $sdk $name $runs[$i]
            $log = Join-Path $logs "$name.log"
            $lines += @(Get-Content -LiteralPath $log -Encoding $(if ($PSVersionTable.PSVersion.Major -lt 6) { 'Unicode' } else { 'UTF8' }))
        }
        $skipped = @($lines | Where-Object { $_ -like 'SKIP*' })
        Write-Host ''
        if ($Scope -ne 'gdl') { Write-Host "$(@($lines | Where-Object { $_ -like 'PASS*' }).Count) PASS, $($skipped.Count) SKIP" }
        $skipped | ForEach-Object { Write-Host "  $_" }
        if ($code -ne 0) { Stop-Dev "the checks '$Scope' failed with exit code $code." "Read the end of $log" }
        Write-Host "The checks '$Scope' passed. Log: $log"
    }
    'help' {
        Write-Host 'Studio for contributors'
        Show-Line 'doctor' 'show what this machine has, change nothing'
        Show-Line 'setup' 'restore the packages and build the editor'
        Show-Line 'build' 'build the editor into build\Studio'
        Show-Line 'run' 'start the built editor'
        Show-Line 'test' "run the checks: $($scopes.Keys -join ', ')"
        Write-Host '  Guide: docs/development/GETTING_STARTED.md'
    }
    default { Stop-Dev "there is no command $Command." 'Choose doctor, setup, build, run or test' }
}
exit 0
