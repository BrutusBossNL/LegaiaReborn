param(
    [Parameter(Mandatory = $true)][string]$ProviderSource,
    [Parameter(Mandatory = $true)][string]$LlvmMingw
)
$ErrorActionPreference = 'Stop'
$provider = (Resolve-Path -LiteralPath $ProviderSource).Path
$clang = Join-Path (Resolve-Path -LiteralPath $LlvmMingw).Path 'bin\x86_64-w64-mingw32-clang++.exe'
if (-not (Test-Path -LiteralPath $clang -PathType Leaf)) { throw 'An x64 LLVM-MinGW compiler is required.' }

$repo = Split-Path $PSScriptRoot -Parent
$run = Join-Path $repo 'local\diagnostics\ee-provider'
$generated = Join-Path $run 'cpp'
New-Item -ItemType Directory -Force -Path $generated | Out-Null
$exe = Join-Path $run 'eerecomp.exe'
$headers = Join-Path $provider 'runtime\include'
$files = 'main.cpp', 'r5900.cpp', 'elf.cpp', 'analysis.cpp', 'codegen.cpp', 'eerecomp_gen.cpp', 'snr2.cpp' |
    ForEach-Object { Join-Path $provider "recomp/$_" }
& $clang -std=c++20 -O2 -Wall -Wextra -static "-I$headers" @files -o $exe
if ($LASTEXITCODE -ne 0) { throw 'Building eerecomp failed.' }

# An original ELF32/MIPS executable with one executable segment.
# ADDIU v0,zero,42; JR ra; ADDIU v0,v0,1 (branch delay slot).
$elf = Join-Path $run 'homebrew.elf'
$stream = [IO.File]::Open($elf, [IO.FileMode]::Create)
$writer = [IO.BinaryWriter]::new($stream)
try {
    $writer.Write([byte[]]@(0x7f, 0x45, 0x4c, 0x46, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0))
    $writer.Write([uint16]2)
    $writer.Write([uint16]8)
    foreach ($word in @(1, 0x00100000, 52, 0, 0)) { $writer.Write([uint32]$word) }
    foreach ($half in @(52, 32, 1, 40, 0, 0)) { $writer.Write([uint16]$half) }
    foreach ($word in @(1, 0x100, 0x00100000, 0x00100000, 12, 12, 5, 0x100)) { $writer.Write([uint32]$word) }
    $stream.Position = 0x100
    foreach ($word in @(0x2402002a, 0x03e00008, 0x24420001)) { $writer.Write([uint32]$word) }
} finally { $writer.Dispose() }

$generatedSources = 'table.cpp', 'unit_0000.cpp' | ForEach-Object { Join-Path $generated $_ }
foreach ($source in $generatedSources) {
    if (Test-Path -LiteralPath $source) { Remove-Item -LiteralPath $source }
}
$translation = & $exe $elf --out $generated --stats
if ($LASTEXITCODE -ne 0) { throw 'Translating the original ELF failed.' }
$translation | Write-Host
if (($translation -join "`n") -notmatch 'code 3 instructions') { throw 'Expected three instructions, including the delay slot.' }
foreach ($source in $generatedSources) {
    if (-not (Test-Path -LiteralPath $source)) { throw "Missing generated source: $source" }
}
$harness = Join-Path $run 'check.cpp'
@'
#include "ps2/generated.hpp"
#include <cstdlib>

namespace {
const ps2::UnitInfo *registered_units = nullptr;
}

namespace ps2 {
void register_units(const UnitInfo *units, std::uint32_t count) {
    if (count != 1) std::abort();
    registered_units = units;
}
void bad_entry(Cpu &, std::uint32_t) { std::abort(); }
}

void register_generated_code();

int main() {
    register_generated_code();
    if (!registered_units || registered_units[0].base != 0x00100000u) return 1;
    ps2::Cpu cpu{};
    cpu.r[31].w[0] = 0x00200000u;
    cpu.budget = 10;
    const auto &unit = registered_units[0];
    unit.function(cpu, unit.entries[0], 0);
    // Independent result for ADDIU 42, then JR with ADDIU 1 in its delay slot.
    return cpu.r[2].w[0] == 43 && cpu.pc == 0x00200000u && cpu.budget == 7 ? 0 : 2;
}
'@ | Set-Content -LiteralPath $harness -Encoding Ascii
$native = Join-Path $run 'check.exe'
& $clang -std=c++20 -O2 -static "-I$headers" "-I$generated" $harness @generatedSources -o $native
if ($LASTEXITCODE -ne 0) { throw 'Generated C++ did not compile and link.' }
& $native
if ($LASTEXITCODE -ne 0) { throw 'Translated program produced the wrong register, return address, or instruction budget.' }
Write-Host 'PASS: translated ELF ran natively with v0=43, the expected return address, and three instructions charged.'
Write-Host "Output: $run"
