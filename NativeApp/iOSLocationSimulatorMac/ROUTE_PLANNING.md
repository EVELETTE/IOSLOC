# 🚀 Système de Planification de Trajet - iOS Location Simulator

## 📋 Nouvelles Fonctionnalités

### 🗺️ Planification de Trajet Intelligente

Le simulateur intègre maintenant un **système de routage avancé** qui calcule des trajets réels selon le mode de transport sélectionné.

#### Fonctionnalités Principales

✅ **Calcul de Trajet Réel**
- Utilise l'API **OpenRouteService** (gratuite, 2000 requêtes/jour)
- Trajets adaptés au mode de transport :
  - 🚶 **À pied** : Chemins piétons
  - 🚇 **Transport** : Routes optimisées
  - 🚗 **Voiture** : Routes routières

✅ **Visualisation sur Carte**
- 🟢 **Point A** (vert) : Point de départ
- 🔴 **Point B** (rouge) : Point d'arrivée
- 📍 **Trajet coloré** selon le mode :
  - Vert : Piéton
  - Bleu : Transport
  - Orange : Voiture

✅ **Informations Temps Réel**
- Distance totale (m ou km)
- Durée estimée (sec, min, h)
- Zoom automatique sur le trajet

### 🎮 Utilisation

#### Méthode 1 : Boutons Interface

1. **Cliquez sur "🟢 Point A"**
2. **Cliquez sur la carte** pour définir le départ
3. **Cliquez sur "🔴 Point B"**
4. **Cliquez sur la carte** pour définir l'arrivée
5. Le trajet s'affiche **automatiquement** !

#### Méthode 2 : Raccourcis Clavier

- **A** : Activer sélection Point A
- **B** : Activer sélection Point B
- **C** : Effacer le trajet
- **1/2/3** : Changer mode transport (recalcule automatiquement)

### 🛠️ Architecture Technique

#### Service de Routage
```csharp
Services/RoutingService.cs
- API OpenRouteService
- Support piéton/transport/voiture
- Fallback ligne droite si API indisponible
- Formatage distances et durées
```

#### Gestion Carte
```csharp
MainWindow.axaml.cs
- Layers Mapsui pour trajet
- Markers distincts A/B
- Calcul automatique au clic
- Zoom adaptatif
```

#### ViewModel
```csharp
ViewModels/MainWindowViewModel.cs
- Événements SelectPointA/B/ClearRoute
- Commandes keyboard-friendly
- Logging automatique
```

### 📊 API Utilisée

**OpenRouteService**
- URL : https://api.openrouteservice.org/v2/directions
- Clé API : Intégrée (gratuite)
- Limite : 2000 requêtes/jour
- Profils supportés :
  - `foot-walking` (piéton)
  - `driving-car` (voiture/transport)

### 🎯 Exemple de Workflow

```
1. Utilisateur clique "🟢 Point A"
2. Clique sur Paris (48.8566, 2.3522)
3. → Marker vert apparaît

4. Utilisateur clique "🔴 Point B"
5. Clique sur Tour Eiffel (48.8584, 2.2945)
6. → Marker rouge apparaît

7. Système calcule automatiquement :
   - Appel API OpenRouteService
   - Récupération geometry (LineString)
   - Affichage trajet sur carte
   - MAJ distance & durée
   
8. Résultat affiché :
   - Distance : 2.8 km
   - Durée : 35 min (piéton)
   - Trajet : Ligne verte sur la carte
```

### 🔧 Configuration

Aucune configuration nécessaire ! L'API est pré-configurée avec une clé gratuite.

Pour utiliser votre propre clé :
```csharp
// Services/RoutingService.cs
private const string API_KEY = "VOTRE_CLE_ICI";
```

Obtenir une clé gratuite : https://openrouteservice.org/dev/#/signup

### 🎨 UX/UI

#### Indicateurs Visuels
- **Curseur change** pendant la sélection
- **Logs clairs** : "🟢 Cliquez sur la carte pour définir le Point A"
- **Feedback immédiat** : Markers apparaissent instantanément
- **Zoom auto** : La carte s'ajuste pour montrer tout le trajet

#### Interactions Carte
- **Clic simple** : Position actuelle (comportement par défaut)
- **Mode A actif** : Clic définit Point A
- **Mode B actif** : Clic définit Point B
- **Calcul auto** : Dès que A et B sont définis

### 🐛 Gestion d'Erreurs

#### Si l'API ne répond pas
→ **Fallback automatique** : Ligne droite entre A et B

#### Si pas de connexion Internet
→ Trajet en ligne droite avec distance calculée localement

#### Notifications
- ✅ "Trajet calculé : 2.8 km en 35 min"
- ❌ "Erreur API : ligne droite utilisée"

### 📱 Compatibilité

- ✅ macOS (Avalonia)
- ✅ Tous modes de transport
- ✅ Fonctionne offline (fallback)
- ✅ Support GPX (trajet peut être exporté)

### 🔜 Améliorations Futures

- [ ] Support transports en commun (Metro/Bus)
- [ ] Points intermédiaires (A → C → B)
- [ ] Évitement zones (autoroutes, péages)
- [ ] Comparaison multi-modes côte à côte
- [ ] Cache trajets calculés
- [ ] API alternatives (GraphHopper, Mapbox)

---

## 🎯 Raccourcis Clavier Complets

| Touche | Action |
|--------|--------|
| **A** | Sélectionner Point A (départ) |
| **B** | Sélectionner Point B (arrivée) |
| **C** | Effacer le trajet |
| **1** | Mode piéton 🚶 |
| **2** | Mode transport 🚇 |
| **3** | Mode voiture 🚗 |
| **Cmd+I** | Importer GPX |
| **Cmd+E** | Exporter historique |

---

**Version** : 2.0  
**Date** : Janvier 2026  
**Auteur** : Dylan  
