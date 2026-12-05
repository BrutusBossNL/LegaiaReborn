param(
    [Parameter(Mandatory = $true)][string]$MysticsFolder,
    [Parameter(Mandatory = $true)][string]$LlvmMingw,
    [Parameter(Mandatory = $true)][string]$Python,
    [string]$GitBash = (Join-Path $env:ProgramFiles 'Git\bin\bash.exe')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$folder = (Resolve-Path -LiteralPath $MysticsFolder).Path
$batch = Join-Path $folder 'build-windows.bat'
$original = Join-Path $folder 'build-windows.upstream.bat'
$config = Join-Path $folder 'legaiabuild-tools.json'
$runner = Join-Path $folder 'legaiabuild-portable.ps1'
$originalHash = '2fa511985a3790e15e3ae65249d387dd04b214d1bdcc831fc868937f0cd34d0f'
$source = if (Test-Path -LiteralPath $original) { $original } else { $batch }
if ((Get-FileHash -LiteralPath $source).Hash -ne $originalHash) {
    throw 'This repair applies to the upstream Mystics v0.1.2 Windows batch script.'
}
if ((Test-Path -LiteralPath $original) -and
    -not ((Get-Content -Raw -LiteralPath $batch).Contains('rem LegaiaReborn portable bootstrap v1'))) {
    throw 'The local batch script changed after the repair. Restore its upstream copy before retrying.'
}

$clang = (Resolve-Path -LiteralPath (Join-Path $LlvmMingw 'bin\x86_64-w64-mingw32-clang++.exe')).Path
$pythonPath = (Resolve-Path -LiteralPath $Python).Path
$bashPath = (Resolve-Path -LiteralPath $GitBash).Path

$cache = Join-Path $root 'local\cache\mystics-tools'
New-Item -ItemType Directory -Force -Path $cache | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Install-Portable($name, $url, $hash, $program) {
    $zip = Join-Path $cache "$name.zip"
    if (-not (Test-Path -LiteralPath $zip) -or (Get-FileHash -LiteralPath $zip).Hash -ne $hash) {
        $download = "$zip.$([Guid]::NewGuid().ToString('N')).download"
        try {
            Write-Host "Downloading $name"
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $download
            if ((Get-FileHash -LiteralPath $download).Hash -ne $hash) { throw "Checksum mismatch for $name" }
            Move-Item -LiteralPath $download -Destination $zip -Force
        } finally {
            if (Test-Path -LiteralPath $download) { Remove-Item -LiteralPath $download }
        }
    }
    $destination = Join-Path $cache $name
    if (-not (Test-Path -LiteralPath $destination)) {
        $staging = "$destination.$([Guid]::NewGuid().ToString('N')).tmp"
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $staging)
        if (-not (Test-Path -LiteralPath (Join-Path $staging $program) -PathType Leaf)) {
            throw "Verified archive is missing $program."
        }
        [IO.Directory]::Move($staging, $destination)
    }
    return (Resolve-Path -LiteralPath (Join-Path $destination $program)).Path
}

$cmake = Install-Portable 'cmake-4.4.4' 'https://github.com/Kitware/CMake/releases/download/v4.4.4/cmake-4.4.4-windows-x86_64.zip' 'bace36e94b31c68ab6fa295f26dfa11219e0701cf7c94b0284a7d1cb13dac536' 'cmake-4.4.4-windows-x86_64\bin\cmake.exe'
$ninja = Install-Portable 'ninja-1.13.2' 'https://github.com/ninja-build/ninja/releases/download/v1.13.2/ninja-win.zip' '07fc8261b42b20e71d1720b39068c2e14ffcee6396b76fb7a795fb460b78dc65' 'ninja.exe'

$settings = @{ CMake = $cmake; Ninja = $ninja; Python = $pythonPath; Clang = $clang; Bash = $bashPath }
$settings | ConvertTo-Json | Set-Content -LiteralPath $config -Encoding UTF8
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'start-mystics-portable.ps1') -Destination $runner -Force
& $runner -CheckOnly
if (-not (Test-Path -LiteralPath $original)) { Copy-Item -LiteralPath $batch -Destination $original }
@'
@echo off
rem LegaiaReborn portable bootstrap v1
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0legaiabuild-portable.ps1" %*
exit /b %errorlevel%
'@ | Set-Content -LiteralPath $batch -Encoding Ascii
Write-Host "Prepared portable tools for $batch"
