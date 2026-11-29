<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/account-switcher-logo-white.png">
    <img src="assets/account-switcher-logo.png" width="96" height="96" alt="Codex Switch logo">
  </picture>
</p>

<h1 align="center">Codex Switch</h1>

<p align="center">
  <strong>Switch Codex accounts on macOS and Windows.</strong><br>
  Modified fork of <a href="https://github.com/liuzhao1225/codex-account-switcher">liuzhao1225/codex-account-switcher</a> (MIT) with a minimal UI, custom icons, in-app Windows updates, and releases pointed to this repository.
</p>

<p align="center">
  <a href="https://github.com/ajjs1ajjs/codex-account-switcher/releases"><img alt="Release" src="https://img.shields.io/github/v/release/ajjs1ajjs/codex-account-switcher?sort=semver&label=release&color=10a37f"></a>
  <img alt="macOS 14 or later" src="https://img.shields.io/badge/macOS-14%2B-171513?logo=apple&logoColor=white">
  <img alt="Apple Silicon" src="https://img.shields.io/badge/Apple%20Silicon-arm64-171513">
  <img alt="Windows 10/11 x64" src="https://img.shields.io/badge/Windows-10%2F11%20x64-171513">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/License-MIT-171513"></a>
</p>

<p align="center">
  <a href="https://github.com/ajjs1ajjs/codex-account-switcher/releases/latest/download/Codex-Account-Switcher-macos-arm64.dmg"><b>Download for Mac</b></a> ·
  <a href="https://github.com/ajjs1ajjs/codex-account-switcher/releases/latest/download/Codex-Account-Switcher-windows-x64.exe"><b>Download for Windows</b></a> ·
  <a href="https://github.com/ajjs1ajjs/codex-account-switcher/releases"><b>Releases</b></a>
</p>

<p align="center">
  English · <a href="README.zh-CN.md">中文</a>
</p>

![Native macOS Codex Switch showing three fictional Codex profiles, usage, and account switching from the menu bar](assets/codex-account-switcher-hero.png)

<p align="center">
  <a href="#download">Installation</a> &nbsp; / &nbsp;
  <a href="#features">Features</a> &nbsp; / &nbsp;
  <a href="#frequently-asked-questions">FAQ</a> &nbsp; / &nbsp;
  <a href="#development">Development</a>
</p>

<p align="center">Upstream created by <a href="https://liuzhao1225.github.io/codex-account-switcher/about/creator/">Zhao Liu (GitHub: liuzhao1225)</a> · Fork maintained by <a href="https://github.com/ajjs1ajjs">ajjs1ajjs</a></p>

Codex Switch is a free, open-source app for managing multiple authorized Codex accounts on macOS and Windows. Add personal, work, or client accounts through the browser once, then choose the account you need in the app. The everyday workflow requires no coding knowledge, Terminal commands, copied tokens, or config-file editing.

After you select and confirm an account, the app closes Codex Desktop, completes the account handoff, verifies the selected identity, and reopens Desktop. Saved account data stays on your computer. The app runs without its own proxy, traffic router, cloud account service, or automatic account rotation.

## Project origin and repository

This repository (`ajjs1ajjs/codex-account-switcher`) is a maintained fork of **Codex Account Switcher** ([liuzhao1225/codex-account-switcher](https://github.com/liuzhao1225/codex-account-switcher), MIT) by **Zhao Liu (liuzhao1225)**, rebranded to **Codex Switch** with a minimal UI, updated app/tray icons, and in-app Windows self-updates pointed to [ajjs1ajjs/codex-account-switcher/releases](https://github.com/ajjs1ajjs/codex-account-switcher/releases).

OpenAI's official account switcher currently applies to ChatGPT on the web and [is not supported in Codex desktop](https://help.openai.com/en/articles/20001068-use-multiple-accounts-with-account-switching). Codex Switch is an independent local macOS and Windows utility for that desktop workflow. OpenAI's upstream Codex source documents the active `CODEX_HOME` and file-based `auth.json` behavior in its [authentication storage implementation](https://github.com/openai/codex/blob/main/codex-rs/login/src/auth/storage.rs).

## Who it is for

- **People with personal and work accounts:** keep both identities ready on one computer and see which account is active before opening Codex Desktop.
- **Freelancers and consultants:** keep authorized client accounts together and choose the correct identity before starting work.
- **Desktop users who prefer visible controls:** use a normal app workflow with visible account selection and confirmation instead of scripts or hidden automatic rotation.

## Download

[Latest version v0.1.29](https://github.com/ajjs1ajjs/codex-account-switcher/releases/latest) includes both macOS and Windows packages with SHA-256 checksums.

| Platform | Requirements | Download and install |
| --- | --- | --- |
| macOS | macOS 14+, Apple Silicon (arm64) | [Download DMG](https://github.com/ajjs1ajjs/codex-account-switcher/releases/latest/download/Codex-Account-Switcher-macos-arm64.dmg), open it, and drag **Codex Switch.app** to Applications |
| Windows | Windows 10/11, x64 | [Download EXE](https://github.com/ajjs1ajjs/codex-account-switcher/releases/latest/download/Codex-Account-Switcher-windows-x64.exe) and run it; no separate .NET or Swift SDK required |

macOS uses the menu bar (DMG builds are Developer ID signed and notarized when signing secrets are configured, otherwise ad-hoc signed). Windows uses a native window and a system-tray entry point; its EXE is currently unsigned. Closing the Windows window hides it; use the tray to reopen it.

Launch the app, add accounts through browser sign-in, then select and confirm a switch. Both platforms need an available Codex runtime and must use the same active Codex home as Codex Desktop.

> **Note:** Fork builds for Codex Switch are distributed via [GitHub Releases](https://github.com/ajjs1ajjs/codex-account-switcher/releases) (not upstream npm).

## Features

| Feature | What it gives you |
| --- | --- |
| **No-code setup** | Add accounts through the normal browser sign-in flow, with no Terminal commands or config files. |
| **Native account controls** | Use the macOS menu bar or a Windows window with a system-tray entry point. |
| **Completed Desktop handoff** | Select and confirm an account, then let the app close, switch, verify, and reopen Codex Desktop. |
| **Local account storage** | Keep saved account data on your computer without an app-owned proxy or cloud account service. |
| **Usage at a glance** | Check weekly allowance in account rows by default, or enable the exact 300-minute (5-hour) service window and reset time in Settings. The optional row is off by default. Choose whether the menu bar or Windows tray shows the 5-hour or weekly remaining percentage; it defaults to 5-hour usage. |
| **In-app Windows updates** | Check hourly or manually for new releases, verify the Windows EXE SHA-256 digest in-app, swap the executable, and relaunch cleanly. |
| **Native apps on both platforms** | SwiftUI on macOS and WPF on Windows, with English and Simplified Chinese interfaces. |

## How it works

1. **Download for your platform:** install the macOS DMG or run the portable Windows EXE.
2. **Add each account once:** complete the familiar browser sign-in; the app derives the account name from the login identity.
3. **Choose and continue:** select an account in the app, confirm, and let the app reopen Codex Desktop.

Existing terminal processes keep their current runtime state. Start a new Codex CLI process to use the newly selected account.

## Privacy and scope

- Saved account data stays in user-only local directories on your computer.
- Each saved profile contains a complete, reusable `auth.json` credential snapshot. macOS uses mode `0700` for profile directories and `0600` for credentials; Windows uses current-user ACLs. Both platforms replace credential files atomically.
- Local file permissions define the current security boundary. User backups, filesystem snapshots, cloud backup tools, endpoint software, and other processes with access to the user's files may copy the saved credential snapshots.
- Removing an account performs ordinary filesystem deletion. The app makes no secure-erasure guarantee for SSD storage, APFS snapshots, or backups.
- Both platforms use file-backed credential storage; macOS does not store profile credentials in Keychain.
- The product runs without its own account proxy, traffic router, or cloud account service.
- Every account is selected and confirmed by the user; the app does not rotate accounts automatically.
- The project is independent open-source software and is not affiliated with or endorsed by OpenAI.
- The current account appears through a row highlight inside the popover/window.
- Persisted 5-hour and weekly usage remains visible while fresh data loads; the 5-hour row appears only when enabled and the service provides an exact 300-minute window.
- Every switch stops immediately on the first reported error.
- If target verification or the registry commit fails after credential activation, the app restores the just-saved original profile credential while preserving the original error. A restoration error is reported alongside it.
- General rollback state machines, retries, credential backup files, recovery journals, startup recovery, and policy-based routing stay outside the product scope.

## Release status

macOS and Windows share one version and **`v<version>`** tag. Every release rebuilds, tests, and packages both platforms from the same commit, then publishes once both pass. The current MVP reuses neither older packages nor build caches across runs.

| Platform | Package | Updates |
| --- | --- | --- |
| macOS | DMG (Developer ID signed & notarized when configured, else ad-hoc) and SHA-256 checksum | Sparkle checks, downloads, and installs updates when signed feed is configured |
| Windows | Portable EXE and SHA-256 checksum; EXE currently unsigned | Checks hourly, downloads EXE in-app, verifies SHA-256, swaps binary, and relaunches (with release-page fallback) |

Every Release includes both platform downloads, uses the version as its title, and lists only changes in its notes. See [release management](docs/platform-releases.md) and [Windows development](windows/README.md).

## Development

<a href="https://github.com/ajjs1ajjs/codex-account-switcher/actions/workflows/release.yml"><img alt="Release workflow" src="https://github.com/ajjs1ajjs/codex-account-switcher/actions/workflows/release.yml/badge.svg"></a>

Both apps share a Swift 6.2 account core, with native SwiftUI on macOS and WPF on Windows. The commands below build macOS; see [Windows development](windows/README.md) for Windows.

```bash
git clone https://github.com/ajjs1ajjs/codex-account-switcher.git
cd codex-account-switcher
swift build
swift test
./scripts/run-core-checks.sh
```

Create a local macOS app bundle:

```bash
./scripts/package-local-app.sh
```

The bundle is written to `.build/release/Codex Switch.app`.

### Automated releases

Push a matching `v*` tag from a tested main commit to publish. The version in `CITATION.cff`, the Mac packaging default, the Codex client, and `windows/Directory.Build.props` must agree. Ordinary main pushes run CI only.

GitHub Actions tests and packages both platforms from the same tag. The publish job waits for both, verifies checksums (and the signed Mac feed when `SPARKLE_PRIVATE_KEY` is configured), uploads the DMG and EXE to a draft, then publishes one Latest release. Release notes list only changes. See [release management](docs/platform-releases.md).

### Project map

```text
Sources/CodexAccountSwitcher/   Native macOS SwiftUI app and system adapters
Sources/SwitcherCore/           Shared account state, switching, usage, RPC and localization
Sources/SwitcherHost/           Private stdio host for the Windows native client
Sources/SwitcherPlatform/       Windows filesystem permissions and atomic replacement
windows/                       Native Windows tray UI, adapters, checks and packaging
Tests/                              Swift tests for storage, client, switching, and login items
Checks/                             Standalone core behavior checks
scripts/                            Local packaging and verification commands
docs/                               Product, system, implementation, and testing documentation
prototype/                          Early browser-based visual prototype
```

## Contributing

Use [GitHub Issues](https://github.com/ajjs1ajjs/codex-account-switcher/issues) for bug reports and focused feature proposals. Do not post secrets or private account data in public support channels. Run the following checks before opening a pull request:

```bash
swift test
./scripts/run-core-checks.sh
```

Keep real `auth.json` files, account names, email addresses, API credentials, and private screenshots out of issues, commits, test fixtures, and documentation.

## Documentation

- [Documentation index](docs/README.md)
- [Official project identity and primary sources](docs/project-identity.md)
- [Product positioning and messaging](docs/positioning-and-messaging.md)
- [Product decisions](docs/product-decisions.md)
- [Product requirements](docs/product-requirements.md)
- [System design](docs/system-design.md)
- [Implementation plan](docs/implementation-plan.md)
- [Testing](docs/testing.md)

## Frequently asked questions

### Do I need Terminal or coding knowledge?

No. Install the app, add each account through a normal browser sign-in, then choose in the app. There are no Terminal commands or config files to edit.

### How do I switch accounts?

Add each authorized account once. Finish or stop active Desktop tasks, then select the account in the app and confirm. Windows forcibly stops Desktop and its child processes, which interrupts running tasks and may lose unsaved state. macOS requests normal exit; complete any quit dialog. The app waits up to 30 seconds for exit, completes the handoff, verifies the selected account, and reopens Desktop. If closing fails, switching stops before the account changes. Independently started CLI sessions remain open.

### Does it switch accounts automatically?

You choose and confirm every account. The app then completes the Codex Desktop handoff automatically. It does not rotate accounts in the background or switch based on usage thresholds.

### Does my account data leave my computer?

Saved account data stays in user-only local folders: `~/Library/Application Support/Codex Account Switcher/` on macOS and `%LOCALAPPDATA%\Codex Account Switcher\` on Windows. The app has no account proxy, traffic router, or cloud profile service.

### Which systems are supported?

The app supports Apple Silicon Macs running macOS 14+ and Windows 10/11 x64. Both downloads are available in the same latest Release.

### Is Codex Switch an official OpenAI product?

No. It is an independent MIT-licensed open-source project for macOS and Windows.

## License

Codex Switch is released under the [MIT License](LICENSE).

## Updates

macOS checks hourly through Sparkle. A blue menu-bar dot and an update row above the popover footer indicate a new version; clicking Update starts the framework’s download, installation, and Switcher relaunch flow. Settings provides a manual check and automatic-check toggle. Account operations defer the final relaunch.

Publishing a Sparkle feed requires the `SPARKLE_PRIVATE_KEY` repository secret and a signed `appcast.xml` release asset.

Windows checks the unified Release hourly when enabled (and manually from Settings). When a newer version with a Windows EXE is available, clicking Update downloads the EXE in-app, verifies its SHA-256 digest, swaps the executable cleanly, and relaunches; manual release-page fallback remains available if installation fails.
