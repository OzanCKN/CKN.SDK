<#
.SYNOPSIS
    Prepares the strong-name key for the CKN_SNK_BASE64 repository secret: creates it when needed, copies its Base64
    text to the clipboard and opens a dated result file in Notepad.

.DESCRIPTION
    Windows helper around New-StrongNameKey.ps1. Right-click the file and choose "Run with PowerShell".

    - An existing key is reused; the script never replaces it.
    - The secret text goes only to the clipboard. The result file holds the date, the key's location, its SHA-256
      fingerprint and the next steps, never the key.
    - The clipboard is cleared after you confirm that the secret is saved.

    See governance/docs/architecture/strong-naming.md for the full rotation procedure.

.PARAMETER KeyPath
    The key file. Default: ckn-sdk-strong-name.snk in your user profile, as in New-StrongNameKey.ps1.

.EXAMPLE
    ./build/Copy-StrongNameKey.ps1
#>
[CmdletBinding()]
param(
    [string] $KeyPath = (Join-Path ([Environment]::GetFolderPath('UserProfile')) 'ckn-sdk-strong-name.snk')
)

# This file is UTF-8 with BOM: Windows PowerShell 5.1 would misread the Turkish text without it.
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$KeyPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($KeyPath)
$now = Get-Date
$resultPath = Join-Path ([Environment]::GetFolderPath('UserProfile')) ('ckn-imza-anahtari_{0}.txt' -f $now.ToString('yyyy-MM-dd_HH-mm-ss'))
$lines = @('CKN.SDK imza anahtarı', ('Tarih: {0}' -f $now.ToString('dd.MM.yyyy HH:mm:ss')), '')
$copied = $false

try {
    if (Test-Path -LiteralPath $KeyPath) {
        $outcome = 'Anahtar zaten vardı, yenisi üretilmedi.'
    }
    else {
        & (Join-Path $PSScriptRoot 'New-StrongNameKey.ps1') -OutputPath $KeyPath 6> $null
        Remove-Item -LiteralPath "$KeyPath.base64.txt"   # the clipboard replaces this file
        $outcome = 'Yeni anahtar üretildi.'
    }

    # PRIVATEKEYBLOB with magic "RSA2"; the size check also refuses the revoked 1024-bit ckn.snk.
    $key = [System.IO.File]::ReadAllBytes($KeyPath)
    if ($key.Length -lt 20 -or $key[0] -ne 0x07 -or [BitConverter]::ToUInt32($key, 8) -ne 0x32415352 -or [BitConverter]::ToUInt32($key, 12) -lt 2048) {
        throw "Dosya en az 2048 bitlik bir imza anahtarı değil: $KeyPath"
    }

    Set-Clipboard -Value ([Convert]::ToBase64String($key))
    $copied = $true

    $lines += @(
        "Sonuç: $outcome",
        "Anahtar dosyası: $KeyPath",
        "Dosyanın parmak izi (SHA256): $((Get-FileHash -LiteralPath $KeyPath -Algorithm SHA256).Hash)",
        '',
        "GitHub'a eklenecek metin panoda. Gizli olduğu için bu dosyaya yazılmadı.",
        '',
        '1. GitHub > CKN.SDK > Settings > Secrets and variables > Actions > New repository secret',
        '2. Name: CKN_SNK_BASE64',
        "3. Secret kutusuna Ctrl+V yapın, Add secret'a basın.",
        "4. PowerShell penceresine dönüp Enter'a basın, pano temizlenir.",
        '5. Anahtar dosyasını güvenli bir yere yedekleyin.'
    )
}
catch {
    $lines += @('Sonuç: HATA', $_.Exception.Message)
}

[System.IO.File]::WriteAllText($resultPath, ($lines -join "`r`n"), (New-Object System.Text.UTF8Encoding($true)))
Write-Host "Kayıt dosyası: $resultPath"
Start-Process -FilePath 'notepad.exe' -ArgumentList "`"$resultPath`""

if ($copied) {
    [void](Read-Host "Metni GitHub'a yapıştırıp kaydettikten sonra Enter'a basın, pano temizlenecek")
    Set-Clipboard -Value ' '
}
else {
    [void](Read-Host "Bir hata oldu, ayrıntı Notepad'deki dosyada. Kapatmak için Enter'a basın")
}
