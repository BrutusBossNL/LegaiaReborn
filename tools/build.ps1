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
Add-Type -Path (Join-Path $PSScriptRoot 'LauncherIcon.cs') -ReferencedAssemblies System.Drawing
$icon = Join-Path $diagnostics 'LegaiaReborn.ico'
[LauncherIcon]::Write((Join-Path $root 'assets\branding\icon.png'), $icon)
$core = Join-Path $root 'src\Core\DiscInspector.cs'
$monitor = Join-Path $root 'src\Launcher\BuildMonitor.cs'
$install = Join-Path $root 'src\Launcher\BuildInstallation.cs'
$graphics = Join-Path $root 'src\Launcher\GraphicsProfile.cs'
$shaderSources = @('ShaderOverride.cs', 'TerrainDetail.cs', 'SceneLighting.cs') | ForEach-Object { Join-Path "$root\src\Launcher" $_ }
$shaderResources = @('TerrainDetail.wgsl', 'SceneLighting.wgsl') | ForEach-Object { "/resource:$root\src\Launcher\$_,LegaiaReborn.$_" }
$store = Join-Path $root 'src\Launcher\LauncherStore.cs'
$play = Join-Path $root 'src\Launcher\MysticsLaunch.cs'
$candidate = Join-Path $diagnostics 'LegaiaReborn.next.exe'
try {
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ "/out:$candidate" "/win32icon:$icon" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll "/resource:$icon,LegaiaReborn.icon.ico" "/resource:$root\assets\branding\logo.png,LegaiaReborn.logo.png" $shaderResources $core $monitor $install $graphics $shaderSources $store $play (Join-Path $root 'src\Launcher\Program.cs') (Join-Path $root 'src\Launcher\UpdateCatalog.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed.' }
    & $compiler /nologo /target:exe /platform:x64 /optimize+ "/out:$diagnostics\LegaiaInspect.exe" $core (Join-Path $root 'tools\Inspect.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Inspector compilation failed.' }
    if ($Test) {
        & $compiler /nologo /target:exe /platform:x64 "/out:$diagnostics\LegaiaTests.exe" $shaderResources $core $monitor $install $graphics $shaderSources $store $play (Join-Path $root 'tests\DiscInspectorTests.cs') (Join-Path $root 'tests\BuildMonitorTests.cs') (Join-Path $root 'tests\GraphicsProfileTests.cs') (Join-Path $root 'tests\BuildInstallationTests.cs')
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & (Join-Path $diagnostics 'LegaiaTests.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Synthetic tests failed.' }
    }
    if (Test-Path -LiteralPath $launcher) { [IO.File]::Replace($candidate, $launcher, [NullString]::Value) }
    else { [IO.File]::Move($candidate, $launcher) }
} finally {
    if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate }
}
Write-Host "Built: $launcher"
