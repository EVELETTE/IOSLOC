#!/bin/bash
# build-dmg.sh — Build, package and create a distributable DMG for IOSLOC
# Usage: ./build-dmg.sh [version]
# Example: ./build-dmg.sh 2.0.0

set -e

VERSION="${1:-2.0.0}"
APP_NAME="IOSLOC"
DMG_NAME="${APP_NAME}-${VERSION}-macOS-arm64"
BUILD_DIR="$(pwd)/publish"
APP_BUNDLE="$(pwd)/IOSLOC.app"
DIST_DIR="$(pwd)/dist"
STAGING="${DIST_DIR}/staging"
BG_PNG="${DIST_DIR}/.background.png"

echo "🚀 Building ${APP_NAME} v${VERSION}..."
echo ""

# ── 1. Build ────────────────────────────────────────────────────────────────
echo "📦 Compiling (Release, osx-arm64)..."
/opt/homebrew/bin/dotnet publish iOSLocationSimulatorMac.csproj \
    -c Release \
    -r osx-arm64 \
    --self-contained true \
    -o "${BUILD_DIR}" \
    -p:Version="${VERSION}" \
    2>&1 | grep -v "^Build succeeded" | grep -v "^  " | head -20

# ── 2. Copy binaries into .app bundle ───────────────────────────────────────
echo "📁 Updating app bundle..."
cp "${BUILD_DIR}/iOSLocationSimulatorMac"     "${APP_BUNDLE}/Contents/MacOS/iOSLocationSimulatorMac"
cp "${BUILD_DIR}/iOSLocationSimulatorMac.dll" "${APP_BUNDLE}/Contents/MacOS/iOSLocationSimulatorMac.dll"

# ── 3. Update icon and resources in bundle ──────────────────────────────────
cp "Assets/icon.icns" "${APP_BUNDLE}/Contents/Resources/icon.icns"
cp "../../list_wifi_devices.py" "${APP_BUNDLE}/Contents/Resources/list_wifi_devices.py" 2>/dev/null || true

# ── 5. Create DMG using create-dmg tool ────────────────────────────────────
echo "💿 Creating DMG with create-dmg..."

# Create staging folder only for create-dmg to work with
mkdir -p "${STAGING}"
cp -R "${APP_BUNDLE}" "${STAGING}/${APP_NAME}.app"

# Create background image (for reference, but we'll skip AppleScript integration for now)
if [ -f "Assets/dmg-background.svg" ]; then
    echo "🎨 Converting background image (SVG → PNG)..."
    sips -s format png "Assets/dmg-background.svg" --out "${STAGING}/.background.png" 2>/dev/null || true
fi

DMG_PATH="${DIST_DIR}/${DMG_NAME}.dmg"
rm -f "${DMG_PATH}"

# Use create-dmg with configuration BUT skip the problematic AppleScript background
# We'll include the background image for visual appeal but skip automated Finder setup
/opt/homebrew/bin/create-dmg \
  --volname "${APP_NAME}" \
  --window-pos 100 100 \
  --window-size 650 450 \
  --icon-size 100 \
  --text-size 12 \
  --icon "${APP_NAME}.app" 150 200 \
  --icon "Applications" 450 200 \
  --hide-extension "${APP_NAME}.app" \
  --app-drop-link 450 350 \
  --no-internet-enable \
  "${DMG_PATH}" \
  "${STAGING}" 2>&1 | grep -v "AppleScript" || true

# If DMG creation failed, try to recover from the temp DMG
if [ ! -f "${DMG_PATH}" ] && [ -f "${STAGING}/.background.png" ]; then
    # Find the temp DMG file and convert it
    TEMP_DMG=$(ls -t ${DIST_DIR}/rw.*.${DMG_NAME}.dmg 2>/dev/null | head -1)
    if [ -f "${TEMP_DMG}" ]; then
        hdiutil convert "${TEMP_DMG}" -format UDZO -o "${DMG_PATH}" 2>&1 | grep -v "hdiutil:" || true
    fi
fi

# Cleanup temp DMGs
python3 << 'CLEANUP'
import os, glob
for f in glob.glob('dist/rw.*.dmg'):
    try:
        os.remove(f)
    except: pass
CLEANUP

# Convert to Compressed DMG
hdiutil convert "${DMG_PATH}" -format UDZO -o "${DMG_PATH}.compressed" -ov 2>&1 | grep -v "^hdiutil:" || true
if [ -f "${DMG_PATH}.compressed" ]; then
    mv "${DMG_PATH}.compressed" "${DMG_PATH}"
fi

rm -f "${BG_PNG}" "${DIST_DIR}/.background.png"

# Cleanup staging
find "${STAGING}" -maxdepth 0 -exec sh -c 'cd "$1" && find . -mindepth 1 -delete' _ {} \;
rmdir "${STAGING}" 2>/dev/null || true

echo ""
echo "✅ Done!"
echo ""
echo "📦 Output: ${DMG_PATH}"
echo "   Size:   $(du -sh "${DMG_PATH}" | cut -f1)"
echo ""
echo "To distribute:"
echo "  • Share the .dmg file"
echo "  • Users drag IOSLOC.app → Applications"
echo "  • On first launch: right-click → Open (bypasses Gatekeeper)"
echo ""
