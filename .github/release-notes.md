## English

- **Windows in-app self-update**: Clicking Update now downloads `Codex-Account-Switcher-windows-x64.exe` directly in-app, verifies its SHA-256 digest (rejecting HTTP downgrades and checksum mismatches), atomically swaps the executable, and relaunches cleanly with automatic rollback and manual release-page fallback on failure.
- **Updated macOS app icon**: Regenerated `AppIcon.icns` from the new Codex Switch artwork so macOS DMG/app icons match the Windows and menu-bar branding.
- **Windows UI & reliability fixes**: Fixed date/reset-time localization to follow the selected app language, added home-page update error feedback with a release-page fallback button, guarded active updates against concurrent account mutations/exit, and hardened startup mutex handoff after relaunch.
- **Release & documentation cleanup**: Verified ad-hoc macOS DMG bundles in CI, aligned macOS feed validation to `ajjs1ajjs/codex-account-switcher`, removed unused legacy UI helpers, and updated README documentation for Codex Switch.
