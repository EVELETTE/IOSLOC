#!/bin/bash

# Script de mise à jour rapide de l'application
# evecorp.Agency - by Evelette Dylan
# Usage: ./update-app.sh

set -e

echo "🔄 Mise à jour de IOSLOC..."
echo ""

# 1. Fermer l'application si elle est en cours d'exécution
if pgrep -x "iOSLocationSimulatorMac" > /dev/null; then
    echo "🛑 Fermeture de l'application en cours..."
    killall iOSLocationSimulatorMac 2>/dev/null || true
    sleep 1
fi

# 2. Recompiler
echo "🔨 Compilation..."
dotnet build -c Release -r osx-arm64 --self-contained true

# 3. Recréer le bundle
echo "📦 Création du bundle..."
./create-app-bundle.sh

# 4. Réinstaller
echo "📥 Installation..."
rm -rf "/Applications/IOSLOC.app"
cp -r "IOSLOC.app" /Applications/

# 5. Nettoyer
echo "🧹 Nettoyage..."
rm -rf bin/Release/net8.0/osx-arm64/publish

echo ""
echo "✅ Mise à jour terminée!"
echo "evecorp.Agency - by Evelette Dylan"
echo ""
echo "Pour lancer l'application:"
echo "  ./launch.sh"
echo "  ou"
echo "  open '/Applications/IOSLOC.app'"
echo ""
