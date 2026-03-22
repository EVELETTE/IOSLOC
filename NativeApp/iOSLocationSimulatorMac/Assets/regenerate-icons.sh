#!/bin/bash

# Script de régénération des icônes
# Usage: cd Assets && ./regenerate-icons.sh

set -e

echo "🎨 Régénération des icônes depuis icon.svg..."

# 1. Génère le PNG 1024x1024
echo "📐 Génération PNG 1024x1024..."
qlmanage -t -s 1024 -o . icon.svg 2>&1 | grep -v "Testing"
mv icon.svg.png icon_1024.png

# 2. Génère les autres tailles
echo "📐 Génération tailles 512, 256, 128..."
sips -s format png -z 512 512 icon_1024.png --out icon_512.png > /dev/null
sips -s format png -z 256 256 icon_1024.png --out icon_256.png > /dev/null
sips -s format png -z 128 128 icon_1024.png --out icon_128.png > /dev/null

# 3. Crée le .iconset
echo "🏗️ Création du iconset..."
mkdir -p icon.iconset
cp icon_1024.png icon.iconset/icon_512x512@2x.png
cp icon_512.png icon.iconset/icon_512x512.png
cp icon_512.png icon.iconset/icon_256x256@2x.png
cp icon_256.png icon.iconset/icon_256x256.png
cp icon_256.png icon.iconset/icon_128x128@2x.png
cp icon_128.png icon.iconset/icon_128x128.png

# 4. Génère le .icns
echo "🎨 Génération du .icns..."
iconutil -c icns icon.iconset -o icon.icns
rm -rf icon.iconset

echo ""
echo "✅ Icônes régénérées avec succès!"
echo ""
echo "Fichiers créés:"
echo "  - icon_1024.png"
echo "  - icon_512.png"
echo "  - icon_256.png"
echo "  - icon_128.png"
echo "  - icon.icns"
echo ""
echo "Pour mettre à jour l'application:"
echo "  cd .. && ./update-app.sh"
echo ""
