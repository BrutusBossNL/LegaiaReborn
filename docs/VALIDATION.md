# Validation evidence

The initial acceptance checks are:

- Build the Windows x64 GUI and CLI with the .NET Framework compiler.
- Run synthetic valid ISO/ELF and malformed-input tests, including bounds,
  endian metadata, BOOT2 traversal and invalid ELF load/header tables.
- Inspect the owner's local ISO read-only; keep detailed identity output ignored
  under `local/`. This establishes metadata, not game compatibility.
- Review staged source, run content allowlist and Git whitespace checks.

Local results (2026-12-01, this initial source revision):

- Windows x64 GUI, CLI and synthetic test executables compiled successfully with
  `Framework64/v4.0.30319/csc.exe` using the .NET Framework libraries.
- All 13 synthetic ISO/ELF checks passed.
- Staged and tracked source allowlist checks and staged whitespace checks passed.
  The built executable contains the logo resource and a readable native icon.
  Git ignore checks cover the local report, launcher binary and generated source.
- The owner's 2,373,025,792-byte disc was inspected read-only. Its BOOT2 file is
  `SLUS_204.14;1`; the ELF has two program headers, entry `0x00100008`, and no
  section symbol table. This is a local observation, not an accepted game hash
  or evidence of game compatibility. Full hashes remain in the ignored
  `local/disc-inspection.txt` report.
- DekuForge policy reference: local checkout HEAD
  `4ab2794eacb6aa04faa97f718b48df4f3b1af677` (working-tree documentation consulted).

CI results must be checked separately after the push.

The retired Windows trial was previously built locally, and an automated route verified walls,
collectibles, the locked gate, completion and reset. The test drives the model
directly. PS2 translation, boot and gameplay acceptance are pending.

- The Windows x64 controller build loaded SDL 3.4.22, registered 575 community
  mappings, and polled SDL. Direction and dead zone tests passed. No physical
  controllers were exercised.
- LLVM-MinGW from the local DekuForge development toolchain compiled the
  original arithmetic fixture. The native EXE checked wraparound, sign
  extension, zero-register semantics and immediate OR. This test covers only
  its fixed instructions and expected registers.
- The CLI exported the local `SLUS_204.14;1` boot ELF. The 3,835,080-byte
  file matched the SHA-256 in its manifest when checked separately with
  PowerShell. Synthetic tests checked the output bytes, manifest, no-overwrite
  behavior and rejection of an invalid ELF without output.
- An offscreen Windows GUI smoke test exercised navigation, background ISO
  export with a synthetic disc, settings persistence, trial start and loading
  a saved position back into Play. The Play screen was inspected at its default
  size. Interactive keyboard focus, physical controllers and other DPI settings
  remain unverified.
- Windows x64 LLVM-MinGW Clang 23.1.5 built the upstream `eerecomp` sources
  from Mystics v0.1.2. The translator emitted native C++ for all three
  instructions of an original ELF. The linked test confirmed register
  `v0 = 43`, the expected return address, and three instructions charged.
  The provider compiled with three upstream initializer warnings. The
  test verifies one return with a delay slot, without the full PS2 runtime.
- The Windows build monitor passed a synthetic script test for live output,
  stderr, log persistence, exit codes, and retry. A separate offscreen UI
  smoke test exercised Start Mystics build, the progress indicator, and
  a successful result using a mock build. No game build was run.
- Portable CMake 4.4.4 and Ninja 1.13.2 were verified by archive digest
  and resolved through Git Bash with Python 3.13 and LLVM-MinGW Clang
  23.1.5. CMake generated a Ninja build for a synthetic C++ program, which
  compiled and ran successfully. This confirms the workaround for the MSI
  step. The game build has not been run as part of this test.
- The launcher UI loaded existing settings, persisted the new update channel
  and texture selection, and enabled Play only when the configured test folder
  contained the expected executable. The portable ZIP contained exactly the
  launcher and two notices. The setup payload passed its local verification.
- Managed Play started a synthetic executable in the supplied RecompLauncher
  data folder and returned the child's exit code. Easy Setup, the external
  RecompLauncher application and Mystics gameplay remain untested.
- An offscreen Windows GUI test built and installed two synthetic builds into
  different folders, switched the active build, reopened the launcher, and
  verified Play started only the selected executable. Removing a library
  entry preserved the installed files. A separate local test installed the
  existing Mystics output and verified the runtime file hashes and original
  ISO reference. No new game compilation or gameplay run was needed for
  these checks.
- The packaged installer exposed an editable destination. Its file install
  was tested in a separate folder and the installed launcher matched the
  packaged executable by SHA-256.
