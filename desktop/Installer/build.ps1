#Requires -Version 7.0
param(
    [string]$Dotnet,
    [string]$MakeNSIS,
    [ValidatePattern('^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$')]
    [string]$Version = '0.4.0-preview',
    [switch]$CheckTools,
    # For a local build without the network or with an older SDK. Never for a setup that is published.
    [switch]$SkipRuntimeCheck
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'RuntimeCheck.ps1')
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$toolsRoot = Join-Path (Split-Path -Parent $repo) 'TOOLS'

function Resolve-BuildTool([string]$parameter, [string]$override, [string[]]$defaults) {
    $candidates = if ($override) { @($override) } else { $defaults }
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
        $command = Get-Command -Name $candidate -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($command) { return $command.Source }
    }
    throw "Build tool not found. Supply its executable path via -$parameter. Tried: $($candidates -join ', ')"
}

$Dotnet = Resolve-BuildTool 'Dotnet' $Dotnet @(
    (Join-Path $toolsRoot 'dotnet\dotnet.exe')
    'dotnet.exe'
    (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'dotnet\dotnet.exe')
)
$MakeNSIS = Resolve-BuildTool 'MakeNSIS' $MakeNSIS @(
    (Join-Path $toolsRoot 'nsis-3.13\makensis.exe')
    'makensis.exe'
    (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe')
    (Join-Path $repo 'build\tools\nsis-3.13\nsis-3.13\makensis.exe')
)

$sdkVersion = & $Dotnet --version
if ($LASTEXITCODE -ne 0) { throw "No usable .NET SDK at $Dotnet. Supply an SDK via -Dotnet." }
$nsisVersion = & $MakeNSIS /VERSION
if ($LASTEXITCODE -ne 0) { throw "NSIS could not start at $MakeNSIS." }
Write-Host "PowerShell $($PSVersionTable.PSVersion): $(Join-Path $PSHOME 'pwsh.exe')"
Write-Host ".NET SDK ${sdkVersion}: $Dotnet"
Write-Host "NSIS ${nsisVersion}: $MakeNSIS"
if ($CheckTools) { return }

$output = Join-Path $repo 'build\Installer'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$work = [IO.Directory]::CreateTempSubdirectory('StudioSetup-').FullName
$payload = Join-Path $work 'payload'

function Escape-NsisLiteral([string]$value) {
    return $value.Replace('$', '$$')
}

try {
    & $Dotnet publish (Join-Path $repo 'desktop\Windows') -c Release -r win-x64 --self-contained true "-p:Version=$Version" -o $payload
    if ($LASTEXITCODE -ne 0) { throw 'Studio publish failed.' }
    if ($SkipRuntimeCheck) { Write-Warning 'The .NET version in the package is not checked. Do not publish this setup.' }
    else { Assert-CurrentRuntime (Join-Path $payload 'Extron.Studio.runtimeconfig.json') }

    foreach ($file in 'Extron.Studio.exe', 'Samples\Home.json', 'Samples\Audio.studio.json', 'Samples\Restaurant.studio.json', 'Samples\Boardroom.studio.json', 'coreclr.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $payload $file))) { throw "Missing $file" }
    }
    $forbidden = Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
        $_.Name -in 'Extron.Adapter.dll', 'Extron.Format.dll', 'Extron.Screen.dll', 'Extron.Cli.dll', 'ExtronAdapterHost.ps1' -or $_.Extension -eq '.gdl'
    }
    if ($forbidden) { throw 'ExporterKit or GDL files are not distributable in this installer.' }

    Copy-Item -LiteralPath (Join-Path $repo 'LICENSE'), (Join-Path $repo 'docs\UPSTREAM_ATTRIBUTION.md') -Destination $payload
    $licenses = Join-Path $payload 'Licenses'
    New-Item -ItemType Directory -Path $licenses -Force | Out-Null
    Copy-Item -Path (Join-Path $PSScriptRoot 'Licenses\*') -Destination $licenses

    # Retain license and notice files for the exact package and runtime versions in this build.
    $assets = Get-Content -Raw -LiteralPath (Join-Path $repo 'desktop\Windows\obj\project.assets.json') | ConvertFrom-Json -AsHashtable
    $runtime = Get-Content -Raw -LiteralPath (Join-Path $payload 'Extron.Studio.runtimeconfig.json') | ConvertFrom-Json -AsHashtable
    $packages = @($assets.libraries.Keys | Where-Object { $assets.libraries[$_].type -eq 'package' })
    $packages += @($runtime.runtimeOptions.includedFrameworks | ForEach-Object { "$($_.name).Runtime.win-x64/$($_.version)" })
    foreach ($package in $packages) {
        $packagePath = $package.ToLowerInvariant().Replace('/', '\')
        $packageFolder = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ $packagePath } |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (!$packageFolder) { throw "Package folder not found: $package" }
        foreach ($notice in Get-ChildItem -LiteralPath $packageFolder -File | Where-Object Name -Match '^(LICENSE|COPYING|THIRD-PARTY-NOTICES)(\..*)?$') {
            Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenses ($package.Replace('/', '-') + '-' + $notice.Name))
        }
    }

    # The uninstaller knows exactly which files and directories the setup created.
    $files = @(Get-ChildItem -LiteralPath $payload -Recurse -File | Sort-Object FullName)
    $directories = @(Get-ChildItem -LiteralPath $payload -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending)
    $lines = [Collections.Generic.List[string]]::new()
    $lines.Add('!macro InstallPayload')
    foreach ($group in $files | Group-Object DirectoryName) {
        $relative = [IO.Path]::GetRelativePath($payload, $group.Name)
        $target = if ($relative -eq '.') { '$INSTDIR' } else { '$INSTDIR\' + (Escape-NsisLiteral $relative) }
        $lines.Add('  SetOutPath "' + $target + '"')
        foreach ($file in $group.Group) { $lines.Add('  File "' + (Escape-NsisLiteral $file.FullName) + '"') }
    }
    $lines.Add('!macroend')
    $lines.Add('!macro RemovePayloadFiles')
    foreach ($file in $files) {
        $lines.Add('  Delete "$INSTDIR\' + (Escape-NsisLiteral ([IO.Path]::GetRelativePath($payload, $file.FullName))) + '"')
    }
    $lines.Add('!macroend')
    $lines.Add('!macro RemovePayloadDirectories')
    foreach ($directory in $directories) {
        $lines.Add('  RMDir "$INSTDIR\' + (Escape-NsisLiteral ([IO.Path]::GetRelativePath($payload, $directory.FullName))) + '"')
    }
    $lines.Add('!macroend')
    $manifest = Join-Path $work 'payload.nsh'
    $lines | Set-Content -LiteralPath $manifest -Encoding utf8

    $setup = Join-Path $output "Extron-GUI-Studio-Setup-$Version.exe"
    $compiled = Join-Path $work (Split-Path -Leaf $setup)
    $productVersion = $Version.Split('-')[0] + '.0'
    $size = [long][Math]::Ceiling(($files | Measure-Object Length -Sum).Sum / 1KB)
    $icon = Join-Path $repo 'desktop\Windows\Assets\Icons\Outline.ico'
    & $MakeNSIS /INPUTCHARSET UTF8 /V3 "/DAPP_VERSION=$Version" "/DPRODUCT_VERSION=$productVersion" "/DESTIMATED_KB=$size" "/DPAYLOAD_MANIFEST=$manifest" "/DSETUP_OUTPUT=$compiled" "/DICON_PATH=$icon" (Join-Path $PSScriptRoot 'Studio.nsi')
    if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $compiled)) { throw 'NSIS compilation failed.' }
    $staged = Join-Path $output ([Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        Copy-Item -LiteralPath $compiled -Destination $staged
        [IO.File]::Move($staged, $setup, $true)
    } finally {
        if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged }
    }
    Get-Item -LiteralPath $setup
} finally {
    $temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    $resolved = (Resolve-Path -LiteralPath $work).Path
    if ($resolved.StartsWith($temp, [StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolved).StartsWith('StudioSetup-')) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
