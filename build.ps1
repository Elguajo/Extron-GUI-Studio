param(
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]*$')]
    [string]$Edition = 'Jilo',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $catalog = Get-Content -Raw -Encoding UTF8 editions/catalog.json | ConvertFrom-Json
    if ($catalog.PSObject.Properties.Name -cnotcontains $Edition) { throw "Unknown edition $Edition" }
    $out = Join-Path $PSScriptRoot "artifacts/$Edition"
    dotnet publish desktop/Windows -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=false "-p:Edition=$Edition" -o $out
    if ($LASTEXITCODE) { throw 'Publish failed' }
    Copy-Item LICENSE $out
    Copy-Item desktop/Licenses -Destination $out -Recurse -Force
    if ($Test) {
        dotnet build desktop/Tests -c Release "-p:Edition=$Edition"
        if ($LASTEXITCODE) { throw 'Test build failed' }
        $options = @()
        if ($Edition -ne 'Jilo') { $options += '--smoke' }
        & "./desktop/Tests/bin/$Edition/Release/net10.0-windows/Editor.Tests.exe" @options
        if ($LASTEXITCODE) { throw 'Window tests failed' }
        if ($Edition -eq 'Jilo') {
            dotnet run --project desktop/CoreTests -c Release
            if ($LASTEXITCODE) { throw 'Model tests failed' }
        }
    }
    Write-Host "Ready: $out/$Edition.exe"
}
finally { Pop-Location }
