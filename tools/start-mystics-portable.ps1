param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$tools = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'legaiabuild-tools.json') | ConvertFrom-Json
foreach ($key in 'CMake', 'Ninja', 'Python', 'Clang', 'Bash') {
    if (-not (Test-Path -LiteralPath $tools.$key -PathType Leaf)) { throw "Missing $key tool. Rerun portable preparation." }
}
$oldPath = $env:Path
$oldCxx = $env:CXX
try {
    $bins = 'CMake', 'Ninja', 'Python', 'Clang' | ForEach-Object { Split-Path -Parent $tools.$_ }
    $env:Path = ($bins -join ';') + ';' + $oldPath
    $env:CXX = $tools.Clang.Replace('\', '/')
    & $tools.Bash --noprofile --norc -c 'set -e; cmake --version; ninja --version; python --version; x86_64-w64-mingw32-clang++.exe --version'
    if ($LASTEXITCODE -ne 0) { throw 'Git Bash could not run the prepared build tools.' }
    if ($CheckOnly) { return }
    Push-Location $PSScriptRoot
    try {
        & $tools.Bash --noprofile --norc ./build.sh
        $code = $LASTEXITCODE
    } finally { Pop-Location }
    exit $code
} finally {
    $env:Path = $oldPath
    $env:CXX = $oldCxx
}
