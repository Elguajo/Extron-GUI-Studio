#Requires -Version 7.4
[CmdletBinding(DefaultParameterSetName='Sign')]
param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9]+$')][string]$Edition,
    [Parameter(Mandatory,ParameterSetName='Initialize')][switch]$Initialize,
    [Parameter(Mandatory,ParameterSetName='Sign')][ValidatePattern('^v?\d+\.\d+\.\d+(-(?:dev|preview)(?:\.\d+)?)?$')][string]$Tag,
    [Parameter(Mandatory,ParameterSetName='Sign')][string]$Setup,
    [Parameter(Mandatory,ParameterSetName='Backup')][string]$BackupFile
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..\..").Path
$editionDir = Join-Path $root "editions\$Edition"
$product = Get-Content "$editionDir\edition.json" -Raw | ConvertFrom-Json
$public = "$editionDir\update.pub"
$keyDirectory = Join-Path $env:LOCALAPPDATA 'EditorReleaseKeys'
$keyFile = Join-Path $keyDirectory "$Edition.dpapi"
$key = [Security.Cryptography.ECDsa]::Create()
$key.KeySize = 256
try {
    if ($Initialize) {
        if ((Test-Path -LiteralPath $public) -or (Test-Path -LiteralPath $keyFile)) { throw 'Key already exists.' }
        [IO.Directory]::CreateDirectory($keyDirectory) | Out-Null
        $protected = [Security.Cryptography.ProtectedData]::Protect($key.ExportPkcs8PrivateKey(), $null, 'CurrentUser')
        [Convert]::ToBase64String($protected) | Out-File -LiteralPath $keyFile -Encoding ascii -NoClobber
        $key.ExportSubjectPublicKeyInfoPem() | Out-File -LiteralPath $public -Encoding ascii -NoClobber
        return
    }
    $protected = [Convert]::FromBase64String([IO.File]::ReadAllText($keyFile))
    $bytes = [Security.Cryptography.ProtectedData]::Unprotect($protected, $null, 'CurrentUser')
    $read = 0
    $key.ImportPkcs8PrivateKey($bytes, [ref]$read)
    # Git on Windows checks the public key out with CRLF: compare the key, not the line ends
    if ($key.ExportSubjectPublicKeyInfoPem().ReplaceLineEndings() -cne [IO.File]::ReadAllText($public).Trim().ReplaceLineEndings()) { throw 'Wrong signing key.' }
    if ($BackupFile) {
        $destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BackupFile)
        if ($destination.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Keep backups outside the repository.' }
        $password = Read-Host 'Backup password' -AsSecureString
        if (!$password.Length) { throw 'A password is required.' }
        $pbe = [Security.Cryptography.PbeParameters]::new('Aes256Cbc', 'SHA256', 600000)
        $key.ExportEncryptedPkcs8PrivateKeyPem([Net.NetworkCredential]::new('', $password).Password, $pbe) |
            Out-File -LiteralPath $destination -Encoding ascii -NoClobber
        return
    }
    $version = $Tag.TrimStart('v')
    $file = Get-Item -LiteralPath $Setup
    if ($file.Name -cne ($product.name.Replace(' ', '-') + "-Setup-$version.exe") -or
        $file.VersionInfo.ProductVersion -cne $version -or $file.VersionInfo.ProductName -cne $product.name) { throw 'Wrong setup file or version.' }
    $hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    $message = $product.executable, $version, $Tag, $file.Length, $hash -join [char]10
    $signature = $key.SignData([Text.Encoding]::UTF8.GetBytes($message), [Security.Cryptography.HashAlgorithmName]::SHA256)
    $channel = if ($version.Contains('-')) { 'dev' } else { 'stable' }
    $output = Join-Path $file.DirectoryName "updates\$Edition"
    [IO.Directory]::CreateDirectory($output) | Out-Null
    [ordered]@{ Product=$product.executable; Version=$version; Tag=$Tag; Size=$file.Length; Sha256=$hash
        Signature=[Convert]::ToBase64String($signature) } | ConvertTo-Json |
        Set-Content -LiteralPath (Join-Path $output "$channel.json") -Encoding utf8NoBOM
} finally { $key.Dispose(); if ($bytes) { [Array]::Clear($bytes) } }
