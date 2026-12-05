$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$launcher = Join-Path $root 'build\launcher\LegaiaReborn.exe'
$icon = Join-Path $root 'local\diagnostics\launcher\LegaiaReborn.ico'
$output = Join-Path $root 'local\packages'
$license = Join-Path $root 'LICENSE'
$notices = Join-Path $root 'THIRD_PARTY_NOTICES.md'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$setup = Join-Path $output 'LegaiaReborn-Installer.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll "/out:$setup" "/win32icon:$icon" "/resource:$launcher,LegaiaReborn.exe" "/resource:$license,LICENSE" "/resource:$notices,THIRD_PARTY_NOTICES.md" (Join-Path $PSScriptRoot 'LauncherSetup.cs')
if ($LASTEXITCODE -ne 0) { throw 'Launcher setup compilation failed.' }
$verify = Start-Process -FilePath $setup -ArgumentList '--verify-package' -Wait -PassThru -WindowStyle Hidden
if ($verify.ExitCode -ne 0) { throw 'Setup payload verification failed.' }
$zip = Join-Path $output 'LegaiaReborn-windows-x64.zip'
Compress-Archive -LiteralPath @($launcher, $license, $notices) -DestinationPath $zip -Force
Write-Host "Packaged setup and portable ZIP in $output"
