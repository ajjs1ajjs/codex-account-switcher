## English

- **Core reliability & performance**:
  - Removed hidden background auto-reset execution and unused forecast code left over from the minimal UI transition.
  - Cached login-shell lookup with timeout and direct PATH/app-bundle fallback so background usage refreshes stop spawning repeated login shells.
  - Coalesced state notifications to avoid redundant snapshots and UI rebuilds; added macOS symlink rejection on local account storage and guarded empty `CODEX_HOME`.
  - Automatically refreshes usage right after adding or re-signing in an account.
- **New features & UI polish (macOS & Windows)**:
  - Added **Ukrainian (`Українська`)** localization alongside English and Simplified Chinese.
  - Added manual **Refresh** button (`Cmd+R` on macOS), **Re-sign in** to refresh an existing profile in place, and optional custom **account labels** (`Work`, `Personal`, `Client`).
  - Added color-coded usage bars (orange at ≤20%, red at ≤5%) and disabled the status-bar usage window selector when percentage display is turned off.
- **Windows improvements**:
  - Automatically cleans up stale extracted Swift runtime directories in `%LOCALAPPDATA%\Codex Account Switcher Runtime` after updates.
  - Fixed `Launch at Login` detection when the portable EXE is moved to a different folder.
  - Hardened in-app self-update with ETag caching, trusted GitHub host verification, reparse-point checks, and clear permission-denied errors.
  - Preserved scroll position and active Settings/Label inputs during background usage refreshes.
