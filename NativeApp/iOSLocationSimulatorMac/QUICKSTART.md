# 🚀 iOS Location Simulator - Commandes Rapides

## Lancement de l'application

### Méthode 1 : Via macOS (Recommandé)
- **Finder** : Ouvrez `/Applications` et double-cliquez sur `iOS Location Simulator.app`
- **Spotlight** : ⌘+Espace puis tapez "iOS Location"
- **Launchpad** : Cherchez l'icône avec le pin GPS

### Méthode 2 : Via Terminal
```bash
# Alias (si installé avec install-aliases.sh)
ioslocator

# Ou directement
open "/Applications/iOS Location Simulator.app"

# Ou depuis le projet
cd NativeApp/iOSLocationSimulatorMac
./launch.sh
```

## Développement

### Première installation
```bash
cd NativeApp/iOSLocationSimulatorMac

# 1. Créer le bundle .app
./create-app-bundle.sh

# 2. Installer dans /Applications
cp -r "iOS Location Simulator.app" /Applications/

# 3. (Optionnel) Installer les alias
./install-aliases.sh
source ~/.zshrc
```

### Mise à jour après modifications
```bash
cd NativeApp/iOSLocationSimulatorMac

# Méthode 1 : Script automatique (Recommandé)
./update-app.sh

# Méthode 2 : Manuelle
dotnet build -c Release
./create-app-bundle.sh
cp -r "iOS Location Simulator.app" /Applications/
```

### Compilation rapide (sans installation)
```bash
cd NativeApp/iOSLocationSimulatorMac

# Debug
dotnet build

# Release
dotnet build -c Release

# Lancer depuis bin/ (sans créer .app)
./bin/Debug/net8.0/iOSLocationSimulatorMac
```

## Gestion de l'icône

### Modifier l'icône
```bash
cd NativeApp/iOSLocationSimulatorMac/Assets

# 1. Éditer le SVG (avec n'importe quel éditeur)
open icon.svg

# 2. Régénérer les icônes
./regenerate-icons.sh  # (créé automatiquement)

# Ou manuellement :
qlmanage -t -s 1024 -o . icon.svg
mv icon.svg.png icon_1024.png
sips -s format png -z 512 512 icon_1024.png --out icon_512.png
sips -s format png -z 256 256 icon_1024.png --out icon_256.png
sips -s format png -z 128 128 icon_1024.png --out icon_128.png

# 3. Créer le .icns
mkdir icon.iconset
cp icon_1024.png icon.iconset/icon_512x512@2x.png
cp icon_512.png icon.iconset/icon_512x512.png
cp icon_512.png icon.iconset/icon_256x256@2x.png
cp icon_256.png icon.iconset/icon_256x256.png
cp icon_256.png icon.iconset/icon_128x128@2x.png
cp icon_128.png icon.iconset/icon_128x128.png
iconutil -c icns icon.iconset -o icon.icns
rm -rf icon.iconset

# 4. Reconstruire l'app
cd ..
./update-app.sh
```

## Alias disponibles

Après avoir exécuté `./install-aliases.sh` :

```bash
# Lancer l'application
ioslocator

# Mettre à jour l'application
ioslocator-update

# Recompiler et réinstaller complètement
ioslocator-rebuild
```

## Dépannage

### L'application ne se lance pas
```bash
# Supprimer les attributs étendus (quarantine)
xattr -cr "/Applications/iOS Location Simulator.app"

# Relancer
open "/Applications/iOS Location Simulator.app"
```

### L'icône n'apparaît pas
```bash
# Forcer le rafraîchissement du cache d'icônes
sudo rm -rf /Library/Caches/com.apple.iconservices.store
killall Finder
killall Dock
```

### Nettoyer complètement
```bash
cd NativeApp/iOSLocationSimulatorMac

# Supprimer tous les fichiers de build
rm -rf bin obj

# Supprimer l'app installée
rm -rf "/Applications/iOS Location Simulator.app"

# Reconstruire from scratch
dotnet clean
dotnet restore
./create-app-bundle.sh
cp -r "iOS Location Simulator.app" /Applications/
```

## Structure des fichiers

```
NativeApp/iOSLocationSimulatorMac/
├── Assets/
│   ├── icon.svg              # Source SVG
│   ├── icon.icns             # Icône macOS
│   └── icon_*.png            # PNG pour différentes tailles
├── iOS Location Simulator.app/  # Bundle créé
│   └── Contents/
│       ├── MacOS/            # Exécutable
│       ├── Resources/        # Icône et ressources
│       └── Info.plist        # Métadonnées de l'app
├── create-app-bundle.sh      # ⭐ Créer le bundle
├── launch.sh                 # ⭐ Lancer l'app
├── update-app.sh             # ⭐ Mettre à jour l'app
├── install-aliases.sh        # ⭐ Installer les alias
└── README.md                 # Documentation complète
```

## Fichiers importants

- **create-app-bundle.sh** : Crée le bundle .app complet
- **launch.sh** : Lance l'application
- **update-app.sh** : Met à jour après modifications
- **install-aliases.sh** : Installe les alias dans .zshrc
- **README.md** : Documentation détaillée

## Checklist avant distribution

- [ ] Tester l'application en mode Release
- [ ] Vérifier que l'icône s'affiche correctement
- [ ] Tester sur un appareil iOS réel
- [ ] Vérifier que tous les modules fonctionnent
- [ ] Créer le bundle avec `./create-app-bundle.sh`
- [ ] Compresser : `zip -r iOS-Location-Simulator.zip "iOS Location Simulator.app"`
- [ ] (Optionnel) Signer : `codesign --force --deep --sign - "iOS Location Simulator.app"`

## Support

En cas de problème :
1. Consultez le [README.md](README.md) complet
2. Vérifiez les logs dans l'interface de l'app
3. Vérifiez que pymobiledevice3 fonctionne
4. Vérifiez que libimobiledevice est installé

---

**Dernière mise à jour** : Janvier 2026  
**Version** : 1.0.0
