# Contributing

Documentation, synthetic parser tests, reproducible diagnostics and runtime
research are welcome. Work against `main`; describe the concrete change and
validation in your PR. Code, comments, commits and documentation use English.
Original contributions are offered under the root MIT license.

Never upload or link game images, BIOS/SDK files, keys, game assets, ELF/IRX files,
saves, compiled games, generated game code or shader caches. This applies to
issues, PRs, attachments, CI and releases. Use synthetic fixtures only. Remove
personal paths and account information from reports. Maintainers may remove
prohibited content; automated source checks cannot detect every disguised file.

Before a commit:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test
git add <explicit-reviewed-source-paths>
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-content.ps1
git diff --cached --check
```

Review staged files manually too. Keep documentation and CHANGELOG.md aligned
with behavior. Identify imported code by source URL, exact revision, license,
scope and actual validation. Preserve attribution. Do not copy upstream game
fixtures. Differential R5900 tests are required for translation changes;
in-game results are required for runtime/rendering compatibility claims.
Document scene, hardware, driver and revision when reporting measurements.

No review-time or merge guarantee is made. Credit contributors, reporters and
testers in the changelog and related issue/PR references where applicable.
Publish releases only when requested, using docs/DISTRIBUTION.md.
