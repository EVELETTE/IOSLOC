# 📱 iOS Location Simulator - Application macOS

Une application macOS native pour simuler la position GPS de votre iPhone ou iPad.

## 🎨 Fonctionnalités

- ✅ **Interface native macOS** avec Avalonia UI
- 📍 **Carte interactive** pour définir la position GPS
- 🚀 **Simulation de déplacement** avec modes pied/transport/voiture
- 🎯 **Planification d'itinéraire** entre deux points
- ⭐ **Favoris** pour sauvegarder vos positions
- 📊 **Historique** des positions définies
- 📦 **Import/Export GPX** pour rejouer des trajets
- 🌓 **Thème sombre/clair**

## 🚀 Installation

### Option 1: Depuis le bundle .app (Recommandé)

1. **Créer le bundle** :
   ```bash
   cd NativeApp/iOSLocationSimulatorMac
   ./create-app-bundle.sh
   ```

2. **Installer l'application** :
   ```bash
   cp -r "iOS Location Simulator.app" /Applications/
   ```

3. **Lancer l'application** :
   - Double-cliquez sur l'icône dans `/Applications/iOS Location Simulator.app`
   - Ou via Spotlight: ⌘+Espace puis tapez "iOS Location"
   - Ou via terminal: `open "/Applications/iOS Location Simulator.app"`

### Option 2: Script de lancement rapide

```bash
cd NativeApp/iOSLocationSimulatorMac
./launch.sh
```

## 📋 Prérequis

### Outils système requis

1. **libimobiledevice** - Pour communiquer avec l'appareil iOS
   ```bash
   brew install libimobiledevice
   ```

2. **pymobiledevice3** - Pour le tunnel et la simulation de localisation
   ```bash
   # Déjà installé dans .venv du projet principal
   /Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3
   ```

3. **.NET 8.0 SDK** - Pour compiler l'application
   ```bash
   brew install dotnet-sdk
   ```

### Appareil iOS

- ✅ iOS 16.0 ou supérieur
- ✅ Mode développeur activé
- ✅ Appareil connecté en USB (pas de WiFi pour la simulation GPS)
- ✅ Appareil déverrouillé et faisant confiance à l'ordinateur

## 🎮 Guide d'utilisation

### 1. Démarrer le tunnel

1. Cliquez sur **"Démarrer le Tunnel"**
2. Entrez votre **mot de passe sudo** dans le Terminal qui s'ouvre
3. **Gardez le Terminal ouvert** pendant toute la durée d'utilisation
4. Le statut passe à 🟢 **"Tunnel actif"**

### 2. Vérifier l'appareil

- L'application détecte automatiquement votre appareil iOS
- Affichage: **"📱 [Nom de l'appareil] (iOS [version])"**

### 3. Définir une position GPS

**Méthode 1: Coordonnées manuelles**
- Entrez latitude et longitude
- Cliquez **"Définir Position"**

**Méthode 2: Recherche d'adresse**
- Tapez une adresse (ex: "Venise, Italie")
- Cliquez **"🔍 Rechercher"**

**Méthode 3: Clic sur la carte**
- Cliquez directement sur la carte
- La position est mise à jour automatiquement

**Méthode 4: Villes rapides**
- Cliquez sur une ville prédéfinie (Paris, New York, Tokyo, etc.)

### 4. Simuler un déplacement

#### Configuration du trajet

1. **Point A (départ)** :
   - Cliquez sur 🟢 **"Point A"**
   - Cliquez sur la carte pour définir le départ
   - Ou utilisez votre position actuelle

2. **Point B (arrivée)** :
   - Cliquez sur 🔴 **"Point B"**
   - Cliquez sur la carte pour définir l'arrivée

#### Lancer la simulation

1. Choisissez le **mode de transport** :
   - 🚶 **À pied** : 5 km/h
   - 🚇 **Transport** : 25 km/h
   - 🚗 **Voiture** : 50 km/h

2. Ajustez la **vitesse de simulation** (1.0x à 10.0x)

3. Cliquez sur **"▶️ Démarrer"**

#### Contrôles pendant la simulation

- ⏸️ **Pause** : Met en pause
- ▶️ **Reprendre** : Reprend la simulation
- ⏹️ **Arrêter** : Annule la simulation
- ↔️ **Inverser** : Inverse départ et arrivée

### 5. Gérer les favoris

- ⭐ **Sauvegarder** : Sauvegarde la position actuelle
- 📍 **Charger** : Cliquez sur un favori pour le charger
- 🗑️ **Supprimer** : Supprime un favori

### 6. Historique et GPX

**Historique**
- 📊 Affiche toutes les positions définies
- 📤 **Exporter CSV** : Exporte l'historique en CSV
- 🗑️ **Effacer** : Vide l'historique

**GPX**
- 📥 **Importer GPX** : Charge un fichier GPX
- 📤 **Exporter GPX** : Sauvegarde l'historique en GPX
- 🎬 **Rejouer GPX** : Rejoue un trajet GPX

## 🔧 Développement

### Structure du projet

```
NativeApp/iOSLocationSimulatorMac/
├── Assets/
│   ├── icon.svg              # Icône source
│   ├── icon.icns             # Icône macOS
│   └── icon_*.png            # Icônes PNG multiples tailles
├── Services/
│   ├── DeviceService.cs      # Communication avec l'appareil iOS
│   └── RoutingService.cs     # Calcul d'itinéraires
├── ViewModels/
│   └── MainWindowViewModel.cs # Logique métier
├── MainWindow.axaml          # Interface utilisateur
├── create-app-bundle.sh      # Script de création du bundle
├── launch.sh                 # Script de lancement rapide
└── iOSLocationSimulatorMac.csproj
```

### Compiler depuis les sources

```bash
cd NativeApp/iOSLocationSimulatorMac

# Debug
dotnet build

# Release
dotnet build -c Release

# Créer le bundle .app
./create-app-bundle.sh
```

### Modifier l'icône

1. Éditez `Assets/icon.svg`
2. Recréez les icônes :
   ```bash
   cd Assets
   qlmanage -t -s 1024 -o . icon.svg
   mv icon.svg.png icon_1024.png
   sips -s format png -z 512 512 icon_1024.png --out icon_512.png
   sips -s format png -z 256 256 icon_1024.png --out icon_256.png
   sips -s format png -z 128 128 icon_1024.png --out icon_128.png
   
   mkdir icon.iconset
   cp icon_1024.png icon.iconset/icon_512x512@2x.png
   cp icon_512.png icon.iconset/icon_512x512.png
   cp icon_512.png icon.iconset/icon_256x256@2x.png
   cp icon_256.png icon.iconset/icon_256x256.png
   cp icon_256.png icon.iconset/icon_128x128@2x.png
   cp icon_128.png icon.iconset/icon_128x128.png
   iconutil -c icns icon.iconset -o icon.icns
   rm -rf icon.iconset
   ```
3. Recréez le bundle: `./create-app-bundle.sh`

## ⚠️ Limitations et Notes

### Sécurité macOS

Au premier lancement, macOS peut bloquer l'application :
1. Clic droit sur l'application
2. Sélectionnez **"Ouvrir"**
3. Confirmez **"Ouvrir"**

Ou via terminal :
```bash
xattr -cr "/Applications/iOS Location Simulator.app"
open "/Applications/iOS Location Simulator.app"
```

### Tunnel pymobiledevice3

- **Nécessite sudo** : Le tunnel doit être lancé avec les droits administrateur
- **Garde le Terminal ouvert** : Ne fermez pas le Terminal pendant l'utilisation
- **Port 49151** : Le tunnel écoute sur `http://127.0.0.1:49151`

### Appareil iOS

- **Câble USB uniquement** : La simulation GPS ne fonctionne pas en WiFi
- **Appareil déverrouillé** : L'appareil doit être déverrouillé
- **Mode développeur** : Requis (Réglages > Confidentialité > Mode développeur)

### Simulation de déplacement

- **Variabilité** : Légère variation aléatoire pour un mouvement réaliste
- **Intervalle** : 500ms à 2s entre chaque point
- **Timeout** : Chaque commande a un timeout de 5s (évite les blocages)
- **Précision** : ~10 mètres par étape minimum

## 🐛 Dépannage

### L'application ne se lance pas

```bash
# Vérifier les permissions
xattr -cr "/Applications/iOS Location Simulator.app"

# Vérifier .NET
dotnet --version

# Relancer depuis le terminal
open "/Applications/iOS Location Simulator.app"
```

### Le tunnel ne démarre pas

```bash
# Vérifier pymobiledevice3
/Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3 --version

# Lancer manuellement
sudo /Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3 remote tunneld
```

### Aucun appareil détecté

```bash
# Vérifier libimobiledevice
idevice_id -l

# Réinstaller si nécessaire
brew reinstall libimobiledevice

# Débrancher/rebrancher l'appareil
# Déverrouiller l'appareil
# Faire confiance à l'ordinateur
```

### La simulation reste bloquée

- Vérifiez que le tunnel est actif (🟢)
- Redémarrez l'application
- Relancez le tunnel
- Vérifiez les logs dans l'interface

### Recherche d'adresse ne fonctionne pas

- Vérifiez votre connexion Internet
- L'API OpenStreetMap Nominatim doit être accessible
- Attendez quelques secondes entre chaque recherche

## 📦 Distribution

Pour distribuer l'application à d'autres utilisateurs :

1. **Créez le bundle** :
   ```bash
   ./create-app-bundle.sh
   ```

2. **Compressez** :
   ```bash
   zip -r "iOS-Location-Simulator-v1.0.0.zip" "iOS Location Simulator.app"
   ```

3. **Partagez le ZIP** avec les instructions d'installation

4. **(Optionnel) Signez l'application** :
   ```bash
   codesign --force --deep --sign - "iOS Location Simulator.app"
   ```

## 📄 Licence

Ce projet est un outil de développement personnel.

## 👨‍💻 Auteur

Dylan - iOS Location Simulator

---

**Version** : 1.0.0  
**Date** : Janvier 2026  
**macOS** : 11.0+ (Big Sur et supérieur)  
**.NET** : 8.0  
**Architecture** : ARM64 (Apple Silicon)
