#Requires -Version 7.4
# Exercise the handoff with an isolated per-user NSIS fixture, without touching an installed editor.
param([string]$MakeNSIS = 'makensis.exe')
$ErrorActionPreference = 'Stop'
$script = Get-Content "$PSScriptRoot\..\..\desktop\Windows\InstallUpdate.ps1" -Raw
# Replace only the modal notification in the failure case.
$script = $script.Replace('[System.Windows.MessageBox]::Show($message, $job.Name) | Out-Null', 'Write-Output $_.Exception.Message; Write-Output $_.ScriptStackTrace')
foreach ($fail in 0,1) {
    $name = 'UpdateTest-' + [guid]::NewGuid().ToString('N')
    $work = [IO.Directory]::CreateTempSubdirectory($name).FullName
    $folder = Join-Path $work 'Test App'
    $key = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$name"
    $setup = "$work\setup.exe"
    try {
        New-Item -ItemType Directory $folder | Out-Null
        New-Item $key | Out-Null
        Set-ItemProperty $key InstallLocation $folder
        Set-ItemProperty $key DisplayVersion '1.0.0'
        $exe = "$folder\fixture.exe"
        @"
Unicode true
RequestExecutionLevel user
SilentInstall silent
OutFile "$exe"
Section
  FileOpen `$0 "$work\started" w
  FileClose `$0
SectionEnd
"@ | Set-Content "$work\app.nsi"
        @"
Unicode true
RequestExecutionLevel user
SilentInstall silent
OutFile "$setup"
Section
  SetRegView 64
  Delete "$exe"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$name"
  SetErrorLevel $fail
  StrCmp "$fail" "1" end
  SetOutPath "$folder"
  File "$exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$name" "DisplayVersion" "2.0.0"
  end:
SectionEnd
"@ | Set-Content "$work\setup.nsi"
        foreach ($file in 'app','setup') {
            & $MakeNSIS /V1 "$work\$file.nsi"
            if ($LASTEXITCODE) { throw "NSIS $file failed" }
        }
        $start = [Diagnostics.ProcessStartInfo]::new("$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe")
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.WorkingDirectory = $work
        foreach ($arg in '-NoProfile','-NonInteractive','-Command',$script) { $start.ArgumentList.Add($arg) }
        $start.Environment['EDITOR_UPDATE'] = @{
            Exe=$exe; Setup=$setup; Id=2147483647; Hash=(Get-FileHash $setup).Hash; Name=$name; Current='1.0.0'
            Version='2.0.0'; Failure='Test installer failure'; Files=@()
        } | ConvertTo-Json -Compress
        $process = [Diagnostics.Process]::Start($start)
        if (!$process.WaitForExit(30000) -or $process.ExitCode) { throw "Update failed: $($process.ExitCode)" }
        for ($i=0; $i -lt 50 -and !(Test-Path "$work\started"); $i++) { Start-Sleep -Milliseconds 100 }
        $expected = if ($fail) { '1.0.0' } else { '2.0.0' }
        if ((Get-ItemProperty $key).DisplayVersion -ne $expected -or !(Test-Path "$work\started")) { throw "Expected restart at $expected" }
        "PASS NSIS exit $fail, restarted $expected"
    } finally {
        if (Test-Path $key) { Remove-Item -LiteralPath $key }
        if ((Split-Path $work -Parent) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
            (Split-Path $work -Leaf).StartsWith($name)) { Remove-Item -LiteralPath $work -Recurse -Force }
    }
}

