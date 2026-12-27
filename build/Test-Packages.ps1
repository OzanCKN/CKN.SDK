<#
.SYNOPSIS
    Checks the packed CKN.SDK packages before they are published.

.DESCRIPTION
    Fails when a package
    - holds the revoked JWT fallback key (as UTF-8 or UTF-16 text) or a key file,
    - has a version that differs from the others or from -ExpectedVersion, or a 0.0.0 version (MinVer found no tag),
    - or, for CKN.Sdk.SourceGenerators, does not place the generator where the compiler loads it.

    CI runs it after every pack. The release workflow runs it with the tag's version before the first push, because a
    version on NuGet.org can be unlisted but never replaced.

.PARAMETER Path
    The folder with the .nupkg files.

.PARAMETER ExpectedVersion
    The exact version every package must have, for example 1.0.0-preview.5.

.EXAMPLE
    ./build/Test-Packages.ps1 -Path ./artifacts/packages -ExpectedVersion 1.0.0-preview.5
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Path,
    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# The start of the key that packages up to 0.0.0-alpha.0.55 embedded (governance/tasks/task-015, task-023).
$revokedKey = 'SUPER_SECRET_FALLBACK_KEY'
$latin1 = [System.Text.Encoding]::GetEncoding(28591)   # one character per byte, so binary content can be searched as text
$needles = @($revokedKey, $latin1.GetString([System.Text.Encoding]::Unicode.GetBytes($revokedKey)))

$packages = @(Get-ChildItem -Path $Path -Filter *.nupkg | Sort-Object Name)
if ($packages.Count -eq 0) { throw "No .nupkg files in '$Path'." }

$problems = [System.Collections.Generic.List[string]]::new()
$versions = @{}

foreach ($package in $packages) {
    $archive = [System.IO.Compression.ZipFile]::OpenRead($package.FullName)
    try {
        $id = $null
        foreach ($entry in $archive.Entries) {
            $stream = $entry.Open()
            $buffer = [System.IO.MemoryStream]::new()
            try { $stream.CopyTo($buffer) } finally { $stream.Dispose() }
            $text = $latin1.GetString($buffer.ToArray())

            foreach ($needle in $needles) {
                if ($text.IndexOf($needle, [System.StringComparison]::Ordinal) -ge 0) {
                    $problems.Add("$($package.Name): $($entry.FullName) holds the revoked JWT fallback key.")
                }
            }

            if ($entry.FullName -match '\.(snk|pfx|pem|key)$') {
                $problems.Add("$($package.Name): $($entry.FullName) is a key file.")
            }

            if ($entry.FullName -notmatch '/' -and $entry.FullName -match '\.nuspec$') {
                $metadata = ([xml][System.Text.Encoding]::UTF8.GetString($buffer.ToArray()).TrimStart([char]0xFEFF)).package.metadata
                $id = $metadata.id
                $versions[$id] = $metadata.version
            }
        }

        if ($id -eq 'CKN.Sdk.SourceGenerators') {
            $names = @($archive.Entries | ForEach-Object FullName)
            if ($names -notcontains 'analyzers/dotnet/cs/CKN.Sdk.SourceGenerators.dll') {
                $problems.Add("$($package.Name): the generator is not in analyzers/dotnet/cs, so the compiler never loads it.")
            }
            if (@($names | Where-Object { $_ -like 'lib/*' }).Count -gt 0) {
                $problems.Add("$($package.Name): a generator package must not have a lib folder.")
            }
        }
    }
    finally {
        $archive.Dispose()
    }
}

foreach ($id in ($versions.Keys | Sort-Object)) {
    if ($versions[$id] -like '0.0.0*') {
        $problems.Add("${id}: version $($versions[$id]) means that MinVer found no release tag.")
    }
    if ($ExpectedVersion -and $versions[$id] -ne $ExpectedVersion) {
        $problems.Add("${id}: version is $($versions[$id]), expected $ExpectedVersion.")
    }
}
$distinct = @($versions.Values | Sort-Object -Unique)
if ($distinct.Count -ne 1) { $problems.Add("The packages have different versions: $($distinct -join ', ').") }

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "error: $_" -ForegroundColor Red }
    throw "$($problems.Count) problem(s) in $($packages.Count) packages."
}

Write-Host "$($packages.Count) packages checked, version $($distinct[0])." -ForegroundColor Green
