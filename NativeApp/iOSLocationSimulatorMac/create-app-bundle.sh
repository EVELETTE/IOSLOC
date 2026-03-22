#!/bin/bash

# Script pour créer un bundle .app macOS complet
# Usage: ./create-app-bundle.sh

set -e

APP_NAME="IOSLOC"
BUNDLE_ID="agency.evecorp.iosloc"
VERSION="1.0.0"
ARCH="arm64"  # ou "x64" pour Intel
AUTHOR="evecorp.Agency - by Evelette Dylan"

echo "🚀 Création du bundle macOS pour $APP_NAME..."

# Nettoyage
rm -rf "bin/Release/osx-$ARCH/publish"
rm -rf "$APP_NAME.app"

# Publication
echo "📦 Publication de l'application..."
dotnet publish -c Release -r osx-$ARCH --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false

# Création de la structure .app
echo "🏗️ Création de la structure du bundle..."
APP_DIR="$APP_NAME.app"
mkdir -p "$APP_DIR/Contents/MacOS"
mkdir -p "$APP_DIR/Contents/Resources"

# Copie des fichiers
echo "📋 Copie des fichiers..."
cp -r "bin/Release/net8.0/osx-$ARCH/publish/"* "$APP_DIR/Contents/MacOS/"

# Copie de l'icône
if [ -f "Assets/icon.icns" ]; then
    cp "Assets/icon.icns" "$APP_DIR/Contents/Resources/"
    echo "✓ Icône copiée"
fi

# Création du Info.plist
echo "📝 Création du Info.plist..."
cat > "$APP_DIR/Contents/Info.plist" << EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>
    <string>$APP_NAME</string>
    <key>CFBundleDisplayName</key>
    <string>$APP_NAME</string>
    <key>CFBundleIdentifier</key>
    <string>$BUNDLE_ID</string>
    <key>CFBundleVersion</key>
    <string>$VERSION</string>
    <key>CFBundleShortVersionString</key>
    <string>$VERSION</string>
    <key>CFBundleCopyright</key>
    <string>© 2026 $AUTHOR</string>
    <key>NSHumanReadableCopyright</key>
    <string>© 2026 $AUTHOR</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleSignature</key>
    <string>????</string>
    <key>CFBundleExecutable</key>
    <string>iOSLocationSimulatorMac</string>
    <key>CFBundleIconFile</key>
    <string>icon.icns</string>
    <key>NSPrincipalClass</key>
    <string>NSApplication</string>
    <key>NSHighResolutionCapable</key>
    <true/>
    <key>LSMinimumSystemVersion</key>
    <string>11.0</string>
    <key>LSApplicationCategoryType</key>
    <string>public.app-category.developer-tools</string>
</dict>
</plist>
EOF

# Rendre l'exécutable... exécutable
chmod +x "$APP_DIR/Contents/MacOS/iOSLocationSimulatorMac"

echo ""
echo "✅ Bundle créé avec succès!"
echo "📍 Emplacement: $(pwd)/$APP_DIR"
echo ""
echo "Pour installer l'application:"
echo "  cp -r '$APP_DIR' /Applications/"
echo ""
echo "Pour lancer l'application:"
echo "  open '$APP_DIR'"
echo ""
