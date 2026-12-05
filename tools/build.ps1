param([switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Install Windows .NET Framework 4.8 with its C# compiler.' }
$out = Join-Path $root 'build\launcher'
$diagnostics = Join-Path $root 'local\diagnostics\launcher'
$launcher = Join-Path $out 'LegaiaReborn.exe'
if (Test-Path -LiteralPath $launcher) {
    try { [IO.File]::Open($launcher, 'Open', 'ReadWrite', 'None').Dispose() }
    catch [IO.IOException] { throw 'Close LegaiaReborn before updating the launcher, then run this build again.' }
}
New-Item -ItemType Directory -Force -Path $out, $diagnostics | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class IconHandle { [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h); }'
$original = [System.Drawing.Image]::FromFile((Join-Path $root 'assets\branding\icon.png'))
$bitmap = New-Object System.Drawing.Bitmap($original, 256, 256)
$handle = $bitmap.GetHicon()
try {
    $icon = [System.Drawing.Icon]::FromHandle($handle)
    $file = [System.IO.File]::Create((Join-Path $diagnostics 'LegaiaReborn.ico'))
    try { $icon.Save($file) } finally { $file.Dispose(); $icon.Dispose() }
} finally { [IconHandle]::DestroyIcon($handle) | Out-Null; $bitmap.Dispose(); $original.Dispose() }
$core = Join-Path $root 'src\Core\DiscInspector.cs'
$trial = Join-Path $root 'src\Core\RuntimeTrial.cs'
$gamepad = Join-Path $root 'src\Launcher\GamepadInput.cs'
$candidate = Join-Path $diagnostics 'LegaiaReborn.next.exe'
try {
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ "/out:$candidate" "/win32icon:$diagnostics\LegaiaReborn.ico" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/resource:$root\assets\branding\logo.png,LegaiaReborn.logo.png" $core $trial $gamepad (Join-Path $root 'src\Launcher\Program.cs') (Join-Path $root 'src\Launcher\TrialPanel.cs') (Join-Path $root 'src\Launcher\LauncherStore.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed.' }
    & $compiler /nologo /target:exe /platform:x64 /optimize+ "/out:$diagnostics\LegaiaInspect.exe" $core (Join-Path $root 'tools\Inspect.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Inspector compilation failed.' }
    & (Join-Path $PSScriptRoot 'install-controllers.ps1')
    if ($Test) {
        & $compiler /nologo /target:exe /platform:x64 "/out:$diagnostics\LegaiaTests.exe" $core $trial $gamepad (Join-Path $root 'tests\DiscInspectorTests.cs') (Join-Path $root 'tests\RuntimeTrialTests.cs') (Join-Path $root 'tests\GamepadTests.cs')
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & (Join-Path $diagnostics 'LegaiaTests.exe') $out
        if ($LASTEXITCODE -ne 0) { throw 'Synthetic tests failed.' }
    }
    if (Test-Path -LiteralPath $launcher) { [IO.File]::Replace($candidate, $launcher, [NullString]::Value) }
    else { [IO.File]::Move($candidate, $launcher) }
} finally {
    if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate }
}
Write-Host "Built: $launcher"
