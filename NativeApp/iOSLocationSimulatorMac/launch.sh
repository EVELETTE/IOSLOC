#!/bin/bash

# Script de lancement rapide pour IOSLOC
# evecorp.Agency - by Evelette Dylan
# Usage: ./launch.sh

echo "🚀 Lancement de IOSLOC..."

# Vérifie si l'app est dans /Applications
if [ -d "/Applications/IOSLOC.app" ]; then
    open "/Applications/IOSLOC.app"
    echo "✅ Application lancée depuis /Applications"
else
    # Sinon lance depuis le dossier local
    if [ -d "IOSLOC.app" ]; then
        open "IOSLOC.app"
        echo "✅ Application lancée depuis le dossier local"
    else
        echo "❌ Application non trouvée"
        echo "💡 Exécutez d'abord: ./create-app-bundle.sh"
        exit 1
    fi
fi
