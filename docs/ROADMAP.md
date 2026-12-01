# Roadmap

1. **Foundation (implemented):** public source, project rules, Windows C# launcher,
   read-only disc/ELF inspector, content checks and synthetic CI.
   The launcher also includes an original playable runtime trial for Windows
   keyboard input, drawing, collision and a complete objective loop.
   The trial also supports SDL gamepad input. An original arithmetic fixture
   exercises C++ generation and native compilation independently.
   The launcher has Play, Build, Saves and Settings navigation with local trial
   progress and preferences.
2. **Input identity:** the developer CLI exports a bounded boot ELF with an
   atomic input manifest. Reviewed supported hashes are still pending.
3. **Provider evaluation:** audit and pin PS2Recomp plus dependencies; compile with
   MSVC/CMake, verify synthetic R5900 instruction behavior and function discovery.
4. **Local translation:** analyze ELF/functions and overlays; generate C++ locally,
   establish reproducible source-to-native build manifests. No hosted game CI.
5. **Runtime bring-up:** EE/IOP, memory, syscalls, filesystem, DMA, VU/GS rendering,
   audio, timing and input. Distinguish stubs from real implementations.
6. **Game acceptance:** cold boot, title screen, new game, movement, battle, menus,
   audio/video, save/load, long sessions and progression; record hardware/results.
7. **Launcher build flow:** verified tool provisioning, cancellation, safe local
   rebuilds, isolated installation, recovery and release allowlist packaging.

Windows comes first. Other platforms, modding and enhancements have no committed
dates. No full-game build or gameplay stage is currently implemented.
