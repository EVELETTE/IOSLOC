#!/bin/bash

# Script d'installation des alias pour IOSLOC
# evecorp.Agency - by Evelette Dylan
# Usage: ./install-aliases.sh

echo "📝 Installation des alias..."

# Ajoute les alias au .zshrc si pas déjà présents
ZSHRC="$HOME/.zshrc"

if ! grep -q "IOSLOC - evecorp.Agency" "$ZSHRC" 2>/dev/null; then
    cat >> "$ZSHRC" << 'EOF'

# IOSLOC - evecorp.Agency by Evelette Dylan
alias ioslocator='open "/Applications/IOSLOC.app"'
alias ioslocator-update='cd ~/Desktop/IOSLocationSimulator/NativeApp/iOSLocationSimulatorMac && ./update-app.sh'
alias ioslocator-rebuild='cd ~/Desktop/IOSLocationSimulator/NativeApp/iOSLocationSimulatorMac && ./create-app-bundle.sh && cp -r "IOSLOC.app" /Applications/'
EOF
    echo "✅ Alias ajoutés à $ZSHRC"
else
    echo "ℹ️  Alias déjà présents dans $ZSHRC"
fi

echo ""
echo "🎉 Installation terminée!"
echo ""
echo "Redémarrez votre terminal ou exécutez:"
echo "  source ~/.zshrc"
echo ""
echo "Alias disponibles:"
echo "  ioslocator          - Lance l'application"
echo "  ioslocator-update   - Met à jour l'application"
echo "  ioslocator-rebuild  - Recompile et réinstalle"
echo ""
