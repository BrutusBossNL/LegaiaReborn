param([switch]$EmitOnly, [string]$LlvmMingw)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$generated = Join-Path $root 'generated\recomp-smoke'
$out = Join-Path $root 'build\recomp-smoke'
New-Item -ItemType Directory -Force -Path $generated, $out | Out-Null

# Project-owned R5900 fixture. No external binaries are read.
# LUI t0,0x7fff; ORI t0,t0,0xffff; ADDIU v0,t0,1;
# ADDIU t1,zero,-1; ADDIU zero,zero,1; ORI t2,zero,0xabcd.
$words = @(0x3c087fff, 0x3508ffff, 0x25020001, 0x2409ffff, 0x24000001, 0x340aabcd)
$source = @(
    '#include <cstdint>',
    '#include <cstdio>',
    'int main() {',
    '    std::uint64_t r[32]{};',
    '    auto sign_extend = [](std::uint32_t value) -> std::uint64_t {',
    '        return value & 0x80000000u ? (0xffffffff00000000ull | value) : value;',
    '    };'
)
foreach ($word in $words) {
    $opcode = $word -shr 26
    $rs = ($word -shr 21) -band 31
    $rt = ($word -shr 16) -band 31
    $imm = $word -band 0xffff
    switch ($opcode) {
        9 {
            $signed = if ($imm -ge 32768) { $imm - 65536 } else { $imm }
            $expression = "sign_extend(static_cast<std::uint32_t>(r[$rs]) + static_cast<std::uint32_t>($signed))"
        }
        13 { $expression = "r[$rs] | ${imm}ull" }
        15 {
            if ($rs -ne 0) { throw 'Invalid LUI encoding.' }
            $expression = "sign_extend(${imm}u << 16)"
        }
        default { throw ('Unsupported instruction {0:x8}.' -f $word) }
    }
    if ($rt -ne 0) { $source += "    r[$rt] = $expression;" }
}
# Independent expected values for the original fixture, including wraparound
# and sign extension of the low word for ADDIU.
$source += @(
    '    if (r[2] != 0xffffffff80000000ull || r[9] != 0xffffffffffffffffull ||',
    '        r[0] != 0 || r[10] != 0xabcd) return 1;',
    '    std::puts("PASS native R5900 arithmetic fixture");',
    '}'
)
$cpp = Join-Path $generated 'trial.cpp'
[IO.File]::WriteAllLines($cpp, [string[]]$source, [Text.Encoding]::ASCII)
if ($EmitOnly) { Write-Host "Generated $cpp"; return }

$exe = Join-Path $out 'LegaiaRecompSmoke.exe'
if ($LlvmMingw) {
    $clang = Join-Path (Resolve-Path -LiteralPath $LlvmMingw).Path 'bin\x86_64-w64-mingw32-clang++.exe'
    & $clang -std=c++17 -Wall -Wextra -Werror -O2 -static $cpp -o $exe
} else {
    if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue) -or $env:VSCMD_ARG_TGT_ARCH -ne 'x64') {
        throw 'Run from an x64 Visual Studio Developer PowerShell or supply an LLVM-MinGW installation.'
    }
    & cl.exe /nologo /W4 /WX /O2 "/Fo$out\trial.obj" "/Fe$exe" $cpp
}
if ($LASTEXITCODE -ne 0) { throw 'Native fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Native fixture produced unexpected register values.' }
