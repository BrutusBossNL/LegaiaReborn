# Distribution rules

The public repository contains original source, documentation and supplied
project branding. No game inputs or game-derived outputs belong in it.
Users provide their own game dump locally. Generated C++, translated binaries,
textures, audio, FMV, extracted ELF/IRX, BIOS, keys, saves and caches never go to
releases, hosted CI artifacts, issue attachments or external download links.

Source CI compiles and tests synthetic fixtures only and does not upload
artifacts. A future launcher-only package must use an explicit allowlist:
`LegaiaReborn.exe`, `LICENSE`, `THIRD_PARTY_NOTICES.md` and documented required
runtime notices. Verify embedded resources and dependency licenses before upload.
For a controller-enabled package, also include the verified `SDL3.dll`,
`gamecontrollerdb.txt`, `SDL-LICENSE.txt` and
`SDL-GameControllerDB-LICENSE.txt`. Local mapping overrides stay with the user.
Never recursively package `build/`, `local/`, `generated/` or a provider checkout.

No release has been published. A push to `main` is source delivery, not a stable
game release. Releases need an explicit request, versioned identities, source
revision, test evidence, notes on limitations and a rights/provenance review.
Do not overwrite published release assets. Runtime integration may add GPL
source-distribution obligations; document the exact component terms then.

Project source openness does not grant rights to the original game or authorize
redistribution of its content. The automated content check is a guardrail, not
proof of provenance or a substitute for review.
