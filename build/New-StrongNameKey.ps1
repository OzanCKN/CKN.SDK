<#
.SYNOPSIS
    Creates a new strong-name key pair for CKN.SDK release builds, outside the repository.

.DESCRIPTION
    Writes an RSA key pair in the .snk format (CryptoAPI PRIVATEKEYBLOB) and prints the Base64 text to store as the
    CKN_SNK_BASE64 repository secret. Works with Windows PowerShell 5.1 and PowerShell 7 on any platform; it does not
    need sn.exe.

    The key must never be committed. The script refuses to write inside a git working tree.
    See governance/docs/architecture/strong-naming.md for the full rotation procedure.

.PARAMETER OutputPath
    Where to write the key file. Default: ckn-sdk-strong-name.snk in your user profile.

.PARAMETER KeySize
    RSA key size in bits. Default: 2048.

.EXAMPLE
    ./build/New-StrongNameKey.ps1
    gh secret set CKN_SNK_BASE64 --repo OzanCKN/CKN.SDK --body (Get-Content -Raw "$HOME/ckn-sdk-strong-name.snk.base64.txt")
#>
[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path ([Environment]::GetFolderPath('UserProfile')) 'ckn-sdk-strong-name.snk'),
    [ValidateSet(1024, 2048, 3072, 4096)]
    [int] $KeySize = 2048
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Test-InsideGitWorkTree([string] $path) {
    $directory = Split-Path -Parent ([System.IO.Path]::GetFullPath($path))
    while ($directory) {
        if (Test-Path (Join-Path $directory '.git')) { return $true }
        $parent = Split-Path -Parent $directory
        if ($parent -eq $directory) { break }
        $directory = $parent
    }
    return $false
}

function ConvertTo-LittleEndian([byte[]] $bigEndian, [int] $length) {
    # RSAParameters are big-endian and may omit leading zero bytes; CryptoAPI blobs are little-endian, fixed length.
    $result = New-Object byte[] $length
    for ($i = 0; $i -lt $bigEndian.Length -and $i -lt $length; $i++) {
        $result[$i] = $bigEndian[$bigEndian.Length - 1 - $i]
    }
    return , $result
}

if (Test-InsideGitWorkTree $OutputPath) {
    throw "Refusing to write '$OutputPath': it is inside a git working tree. Store the key outside every repository."
}
if (Test-Path $OutputPath) {
    throw "'$OutputPath' already exists. Move or delete it first; this script never overwrites a key."
}

# RSA.Create(int) exists on .NET Framework 4.7.2+ (Windows PowerShell 5.1) and on every .NET (PowerShell 7).
$rsa = [System.Security.Cryptography.RSA]::Create($KeySize)
try {
    $p = $rsa.ExportParameters($true)

    $modulusLength = $KeySize / 8
    $halfLength = $KeySize / 16
    $exponent = [uint64]0
    foreach ($b in $p.Exponent) { $exponent = ($exponent -shl 8) -bor $b }

    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter($stream)
    # BLOBHEADER: PRIVATEKEYBLOB, version 2, reserved, CALG_RSA_SIGN
    $writer.Write([byte]0x07); $writer.Write([byte]0x02); $writer.Write([uint16]0); $writer.Write([uint32]0x00002400)
    # RSAPUBKEY: "RSA2", bit length, public exponent
    $writer.Write([uint32]0x32415352); $writer.Write([uint32]$KeySize); $writer.Write([uint32]$exponent)
    $writer.Write((ConvertTo-LittleEndian $p.Modulus $modulusLength))
    $writer.Write((ConvertTo-LittleEndian $p.P $halfLength))
    $writer.Write((ConvertTo-LittleEndian $p.Q $halfLength))
    $writer.Write((ConvertTo-LittleEndian $p.DP $halfLength))
    $writer.Write((ConvertTo-LittleEndian $p.DQ $halfLength))
    $writer.Write((ConvertTo-LittleEndian $p.InverseQ $halfLength))
    $writer.Write((ConvertTo-LittleEndian $p.D $modulusLength))
    $writer.Flush()
    $blob = $stream.ToArray()
}
finally {
    $rsa.Dispose()
}

[System.IO.File]::WriteAllBytes($OutputPath, $blob)
$base64Path = "$OutputPath.base64.txt"
[System.IO.File]::WriteAllText($base64Path, [Convert]::ToBase64String($blob))

Write-Host "Strong-name key written to: $OutputPath"
Write-Host "Base64 for the CKN_SNK_BASE64 secret: $base64Path"
Write-Host 'Next: store the Base64 text as the CKN_SNK_BASE64 repository secret, keep an offline backup of the key, then delete the .base64.txt file.'
