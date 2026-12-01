param([ValidatePattern('^launcher(?:-[a-zA-Z0-9]+)?$')][string]$BuildFolder = 'launcher')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$cache = Join-Path $root 'build\controller-sdk'
$out = Join-Path (Join-Path $root 'build') $BuildFolder
New-Item -ItemType Directory -Force -Path $cache, $out | Out-Null

function Get-VerifiedFile($Url, $Name, $Sha256) {
    $path = Join-Path $cache $Name
    if (-not (Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path).Hash -ne $Sha256) {
        $download = "$path.$([Guid]::NewGuid().ToString('N')).download"
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $download
            if ((Get-FileHash -LiteralPath $download).Hash -ne $Sha256) { throw "Checksum mismatch for $Name" }
            Move-Item -LiteralPath $download -Destination $path -Force
        } finally {
            if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download }
        }
    }
    return $path
}

$archive = Get-VerifiedFile 'https://github.com/libsdl-org/SDL/releases/download/release-3.4.22/SDL3-3.4.22-win32-x64.zip' 'SDL3-3.4.22-win32-x64.zip' '274a51d063f1e66dc4a529af80e52e5f9de382be3f045b84f0560d76b277f417'
$database = Get-VerifiedFile 'https://raw.githubusercontent.com/mdqinc/SDL_GameControllerDB/e0e7f132d331019eea12ca1a9c4172f15de2fc22/gamecontrollerdb.txt' 'gamecontrollerdb.txt' '0ed3f6b0d4eee170fb63e6ad6901bc6587418fbd5ba99a691284a7daeec7effb'
$databaseLicense = Get-VerifiedFile 'https://raw.githubusercontent.com/mdqinc/SDL_GameControllerDB/e0e7f132d331019eea12ca1a9c4172f15de2fc22/LICENSE' 'SDL-GameControllerDB-LICENSE.txt' '97f35b302b361680ec1e891e95d2d52097bb95abff361434916d99dc1305f127'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    foreach ($asset in @{'SDL3.dll'='SDL3.dll'; 'LICENSE.txt'='SDL-LICENSE.txt'}.GetEnumerator()) {
        $entry = @($zip.Entries | Where-Object Name -EQ $asset.Key)
        if ($entry.Count -ne 1) { throw "Expected one SDL archive entry for $($asset.Key)." }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0], (Join-Path $out $asset.Value), $true)
    }
} finally { $zip.Dispose() }
Copy-Item -LiteralPath $database -Destination (Join-Path $out 'gamecontrollerdb.txt') -Force
Copy-Item -LiteralPath $databaseLicense -Destination (Join-Path $out 'SDL-GameControllerDB-LICENSE.txt') -Force
Write-Host 'Installed verified SDL3 and controller mappings beside LegaiaReborn.exe.'
