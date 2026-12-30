# Embedded in the editor. Run outside its directory so NSIS can replace every file.
$ErrorActionPreference = 'Stop'
$job = $env:EDITOR_UPDATE | ConvertFrom-Json
$env:EDITOR_UPDATE = $null
$folder = Split-Path -Parent $job.Exe
$backup = Join-Path (Split-Path -Parent $job.Setup) 'previous'
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\' + $job.Name
$shortcuts = @('Programs','DesktopDirectory') | ForEach-Object {
    Join-Path ([Environment]::GetFolderPath($_)) ($job.Name + '.lnk')
}
$attempted = $false
$restored = $false
try {
    $parent = Get-Process -Id $job.Id -ErrorAction SilentlyContinue
    if ($parent -and !$parent.WaitForExit(60000)) { throw 'Editor still running' }
    if (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($job.Exe)) -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -eq $job.Exe }) { throw 'Another editor is open' }
    $lock = [IO.File]::Open($job.Setup, 'Open', 'Read', 'Read')
    $sha = [Security.Cryptography.SHA256]::Create()
    if ([BitConverter]::ToString($sha.ComputeHash($lock)).Replace('-','') -ne $job.Hash) { throw 'Invalid installer' }
    $registration = Get-Item -LiteralPath $key
    if ($registration.GetValue('InstallLocation') -ne $folder -or $registration.GetValue('DisplayVersion') -ne $job.Current) {
        throw 'Installation changed'
    }
    $values = @{}
    foreach ($name in $registration.GetValueNames()) {
        $values[$name] = @($registration.GetValue($name), $registration.GetValueKind($name))
    }
    $registration.Close()
    New-Item -ItemType Directory -Path $backup | Out-Null
    for ($i = 0; $i -lt $shortcuts.Count; $i++) {
        if (Test-Path -LiteralPath $shortcuts[$i]) { Copy-Item -LiteralPath $shortcuts[$i] -Destination "$backup\$i.lnk" }
    }
    Copy-Item -LiteralPath $folder -Destination "$backup\app" -Recurse -Force
    $attempted = $true
    $setup = Start-Process -FilePath $job.Setup -ArgumentList '/S' -PassThru -Wait -WindowStyle Hidden
    if ($setup.ExitCode -ne 0 -or !(Test-Path -LiteralPath $job.Exe) -or
        (Get-Item -LiteralPath $key).GetValue('DisplayVersion') -ne $job.Version) { throw 'Installation failed' }
    $restored = $true
} catch {
    try {
        if ($attempted) {
            New-Item -ItemType Directory -Force -Path $folder | Out-Null
            Get-ChildItem -LiteralPath "$backup\app" -Force | Copy-Item -Destination $folder -Recurse -Force
            $registration = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($key.Substring(6))
            foreach ($name in $values.Keys) { $registration.SetValue($name, $values[$name][0], $values[$name][1]) }
            $registration.Close()
            for ($i = 0; $i -lt $shortcuts.Count; $i++) {
                if (Test-Path -LiteralPath "$backup\$i.lnk") { Copy-Item -LiteralPath "$backup\$i.lnk" -Destination $shortcuts[$i] -Force }
            }
        }
        $restored = $true
    } finally {
        Add-Type -AssemblyName PresentationFramework
        $message = $job.Failure
        if (!$restored) { $message += [Environment]::NewLine + $backup }
        [System.Windows.MessageBox]::Show($message, $job.Name) | Out-Null
    }
} finally {
    if ($sha) { $sha.Dispose() }
    if ($lock) { $lock.Dispose() }
    Remove-Item -LiteralPath $job.Setup -ErrorAction SilentlyContinue
}
if ($restored) {
    $env:EDITOR_RESUME = ConvertTo-Json -InputObject @($job.Files) -Compress
    Start-Process -FilePath $job.Exe -WorkingDirectory $folder
    if (Test-Path -LiteralPath $backup) { Remove-Item -LiteralPath $backup -Recurse -Force }
}
