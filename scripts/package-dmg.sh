#!/bin/zsh
# Builds the ad-hoc signed macOS release DMG on this Mac (same steps and checks as release.yml).
# Usage: scripts/package-dmg.sh <version>

set -euo pipefail

VERSION=${1:?usage: scripts/package-dmg.sh <version>}
PROJECT_DIR=${0:A:h:h}
cd "$PROJECT_DIR"

# Without Xcode the 27 SDK cannot expand SwiftUI's @State macro; the 26 SDK still can.
if [[ -z "${SDKROOT:-}" && "$(xcode-select -p)" == */CommandLineTools ]]; then
    export SDKROOT=/Library/Developer/CommandLineTools/SDKs/MacOSX26.sdk
fi

export RELEASE_VERSION=$VERSION SWIFT_BUILD_ARCH=arm64 CODESIGN_IDENTITY=-
artifact=.build/artifacts/Codex-Account-Switcher-macos-arm64.dmg
work=$(mktemp -d)
mount_point="$work/mount"
trap 'hdiutil detach "$mount_point" >/dev/null 2>&1 || true; rm -rf "$work"' EXIT

app_path=$(./scripts/package-local-app.sh | tail -n 1)
mkdir -p "$work/root" "$mount_point" .build/artifacts
ditto "$app_path" "$work/root/Codex Switch.app"
cp LICENSE "$work/root/LICENSE.txt"
ln -s /Applications "$work/root/Applications"
rm -f "$artifact"
hdiutil create -volname "Codex Switch" -srcfolder "$work/root" -format UDZO "$artifact"

hdiutil attach -readonly -nobrowse -mountpoint "$mount_point" "$artifact"
app="$mount_point/Codex Switch.app"
test "$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$app/Contents/Info.plist")" = "$VERSION"
test "$(/usr/libexec/PlistBuddy -c 'Print :CFBundleVersion' "$app/Contents/Info.plist")" = "$VERSION"
test -s "$app/Contents/Resources/AppIcon.icns"
test -s "$app/Contents/Resources/LICENSE.txt"
test -s "$mount_point/LICENSE.txt"
codesign --verify --deep --strict "$app"
hdiutil detach "$mount_point"

(cd "${artifact:h}" && shasum -a 256 "${artifact:t}" > "${artifact:t}.sha256")
cat "$artifact.sha256"
