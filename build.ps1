param(
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*$')]
    [string]$Edition = 'Jilo',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'

# Every part of the window tests in its own process, half as many at once as there are processors
function Test-Parts([string]$exe, [string[]]$parts) {
    $logs = Join-Path ([IO.Path]::GetTempPath()) "EditorTests-$([Guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $logs | Out-Null
    try {
        $limit = [Math]::Max(1, [int]([Environment]::ProcessorCount / 2))
        $runs = @()
        foreach ($part in $parts) {
            while (@($runs | Where-Object { -not $_.Process.HasExited }).Count -ge $limit) { Start-Sleep -Milliseconds 200 }
            $log = Join-Path $logs "$($part.TrimStart('-')).log"
            $process = Start-Process $exe $part -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
            $null = $process.Handle  # without it Windows PowerShell forgets the exit code
            $runs += [pscustomobject]@{ Part = $part; Process = $process; Log = $log }
        }
        $failed = @()
        $total = 0
        foreach ($run in $runs) {
            # A broken check may wait in an open dialog for ever
            if (-not $run.Process.WaitForExit(300000)) { $run.Process.Kill(); $run.Process.WaitForExit() }
            $passed = @(Select-String -LiteralPath $run.Log -Pattern '^PASS ').Count
            $total += $passed
            Write-Host "$($run.Part): $passed checks, exit code $($run.Process.ExitCode)"
            if ($run.Process.ExitCode) {
                $failed += $run.Part
                Get-Content -LiteralPath $run.Log -Tail 3
                Get-Content -LiteralPath "$($run.Log).err"
            }
        }
        Write-Host "Checks passed: $total"
        if ($failed) { throw "Tests failed: $($failed -join ', ')" }
    }
    finally { Remove-Item -Recurse -Force $logs }
}

Push-Location $PSScriptRoot
try {
    $editions = @(Get-ChildItem editions -Directory | Where-Object { Test-Path "$($_.FullName)/edition.json" } | ForEach-Object Name)
    if ($editions -cnotcontains $Edition) { throw "Unknown edition $Edition. There are: $($editions -join ', ')" }
    $product = Get-Content -Raw -Encoding UTF8 "editions/$Edition/edition.json" | ConvertFrom-Json
    $out = Join-Path $PSScriptRoot "artifacts/$Edition"
    dotnet publish desktop/Windows -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=false "-p:Edition=$Edition" -o $out
    if ($LASTEXITCODE) { throw 'Publish failed' }
    Copy-Item LICENSE $out
    Copy-Item desktop/Licenses -Destination $out -Recurse -Force
    if ($Test) {
        dotnet build desktop/Tests -c Release "-p:Edition=$Edition"
        if ($LASTEXITCODE) { throw 'Test build failed' }
        $exe = (Resolve-Path "desktop/Tests/bin/$Edition/Release/net10.0-windows/Editor.Tests.exe").Path
        $parts = @('--smoke')
        if ($Edition -eq 'Jilo') {
            $parts = @(& $exe --list)
            if ($LASTEXITCODE -ne 0) { throw "Listing window tests failed with exit code $LASTEXITCODE" }
            if ($parts.Count -eq 0 -or @($parts | Where-Object { $_ -notmatch '^--[a-z][a-z0-9-]*$' }).Count -gt 0 -or
                @($parts | Select-Object -Unique).Count -ne $parts.Count) {
                throw 'The window test list is empty or invalid'
            }
        }
        Test-Parts $exe @($parts)
        if ($Edition -eq 'Jilo') {
            dotnet run --project desktop/CoreTests -c Release
            if ($LASTEXITCODE) { throw 'Model tests failed' }
            # Nothing else builds them, so a change in the core could break them unseen
            foreach ($project in 'Mcp', 'Bench') {
                dotnet build "desktop/$project" -c Release
                if ($LASTEXITCODE) { throw "$project does not build" }
            }
            # A short run: the files it reads must be beside it
            dotnet run --project desktop/Bench -c Release --no-build -- 100
            if ($LASTEXITCODE) { throw 'Bench does not run' }
        }
    }
    Write-Host "Ready: $out/$($product.executable).exe"
}
finally { Pop-Location }
