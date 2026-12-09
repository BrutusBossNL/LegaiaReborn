param([switch]$Tracked)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    if ($Tracked) { $paths = @(& git -c core.quotepath=false ls-files) }
    else { $paths = @(& git -c core.quotepath=false diff --cached --name-only --diff-filter=ACMR) }
    if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate Git files.' }
    foreach ($path in $paths) {
        # Inspect the reviewed checkout only when it matches the Git snapshot.
        $snapshot = & git rev-parse ":$path"
        if ($LASTEXITCODE -ne 0) { throw "Cannot read staged identity: $path" }
        $working = & git hash-object -- $path
        if ($LASTEXITCODE -ne 0 -or $working -ne $snapshot) { throw "Restage changed source before checking: $path" }
        $entry = & git ls-files --stage -- $path
        if ($entry -notmatch '^100644 ') { throw "Unsupported file mode: $path" }
        if ($path -match '^(local|build|generated|tools/vendor)/') { throw "Forbidden directory: $path" }
        if ($path -match '^assets/branding/(icon|logo)\.png$') {
            $item = Get-Item -LiteralPath $path
            if ($item.Length -gt 8MB) { throw "Oversized branding asset: $path" }
            $signature = [IO.File]::ReadAllBytes((Join-Path $root $path))
            if ($signature.Length -lt 8 -or [BitConverter]::ToString($signature, 0, 8) -ne '89-50-4E-47-0D-0A-1A-0A') {
                throw "Invalid branding PNG: $path"
            }
            continue
        }
        $extraSource = @('src/Launcher/TerrainDetail.wgsl', 'src/Launcher/SceneLighting.wgsl',
            'tools/render-hd-study.py', 'tools/render-character-swap.py', 'tools/render-arena-study.py',
            'tools/render-landscape-study.py', 'tools/foliage_geometry.py', 'tools/scatter-terrain-foliage.py',
            'tools/render-skin-study.py', 'tools/build-portrait-rig.py', 'tools/retarget-portrait-motion.py',
            'tools/retarget-body-model.py',
            'tools/build-resource-pack.py', 'tools/build-language-mod.py', 'tools/build-battle-model-swap.py',
            'tools/build-character-swap.py',
            'tools/import-character-model.py', 'tools/import-sharon-model.py', 'tests/test-language-mod.py',
            'patches/mystics-f1-menu.patch', 'patches/mystics-party-cheats.patch',
            'patches/mystics-resource-overlays.patch', 'patches/mystics-reward-xp.patch',
            'patches/mystics-party-editor.patch', 'patches/mystics-party-persistence.patch',
            'patches/mystics-boot-text.patch', 'patches/mystics-mod-disc.patch', 'patches/mystics-actor-swap-names.patch',
            'patches/mystics-inventory-weight.patch', 'tests/MysticsMenuTests.cpp')
        if ($path -cnotin $extraSource -and
            $path -notmatch '(?i)(\.(md|cs|ps1|yml|yaml|json|txt)$|(^|/)(LICENSE|\.gitignore|\.gitattributes)$)') {
            throw "File is outside source allowlist: $path"
        }
        $bytes = [IO.File]::ReadAllBytes((Join-Path $root $path))
        if ($bytes.Length -gt 1MB -or $bytes -contains 0) { throw "Binary or oversized source: $path" }
        $source = [Text.Encoding]::UTF8.GetString($bytes)
        if ($source -match '(?m)^\s*(?:void|PS2_FUNC)\s+(?:func_|sub_)[0-9A-Fa-f]{6,}\s*\(') {
            throw "Possible translated game code: $path"
        }
    }
    Write-Host "Content allowlist passed ($($paths.Count) files). Manual provenance review is still required."
} finally { Pop-Location }
