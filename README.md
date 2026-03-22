<div align="center">
  <img src="NativeApp/iOSLocationSimulatorMac/Assets/icon_512.png" width="140" alt="IOSLOC icon"/>
  <h1>IOSLOC — iOS Location Simulator</h1>
  <p>Simule la position GPS de votre iPhone depuis votre Mac — via USB ou WiFi.<br/>
  Simulate the GPS location of your iPhone from your Mac — via USB or WiFi.</p>

  ![macOS](https://img.shields.io/badge/macOS-12%2B-black?logo=apple)
  ![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)
  ![License](https://img.shields.io/github/license/EVELETTE/IOSLocationSimulator)
  ![Release](https://img.shields.io/github/v/release/EVELETTE/IOSLocationSimulator?include_prereleases)
</div>

---

## ✨ Features

- 📍 **GPS spoofing** — Set any coordinates on your iPhone in one click
- 🗺️ **Interactive map** — Click anywhere on the map to teleport your device
- 🔀 **Route simulation** — Draw a path (A→B) and simulate walking/driving along it
- 🔌 **USB + WiFi** — Connects to devices both over cable and wirelessly
- 🌙 **Dark / Light theme** — Fully themed UI matching macOS look & feel
- 🔒 **Position lock** — Keeps the spoofed position stable against background reset
- ↺ **Restore position** — Reset button returns you to your real location

---

## 📦 Installation

### Option A — Download pre-built DMG (recommended)

1. Go to **[Releases](https://github.com/EVELETTE/IOSLocationSimulator/releases/latest)**
2. Download `IOSLOC-x.x.x-macOS-arm64.dmg`
3. Open the DMG → drag **IOSLOC.app** to Applications
4. **First launch:** right-click the app → **Open** (to bypass Gatekeeper)

### Option B — Build from source

```bash
# Prerequisites: .NET 8 SDK, Homebrew
brew install dotnet

git clone https://github.com/EVELETTE/IOSLocationSimulator.git
cd IOSLocationSimulator/NativeApp/iOSLocationSimulatorMac
dotnet publish iOSLocationSimulatorMac.csproj -c Release -r osx-arm64 --self-contained true -o publish/

# Assemble app bundle
cp publish/iOSLocationSimulatorMac     IOSLOC.app/Contents/MacOS/iOSLocationSimulatorMac
cp publish/iOSLocationSimulatorMac.dll IOSLOC.app/Contents/MacOS/iOSLocationSimulatorMac.dll
open IOSLOC.app
```

---

## 🔧 Prerequisites

| Requirement | How to install |
|---|---|
| macOS 12+ (Apple Silicon) | — |
| Python 3.9+ | `brew install python` |
| pymobiledevice3 | `pip3 install pymobiledevice3` |
| iOS Developer Disk Image | Included in `DeveloperDiskImages/` |

> **Note:** iOS 17+ uses a tunnel-based approach (pymobiledevice3 handles this automatically).

---

## 🚀 Quick Start

1. Plug in your iPhone via USB (or pair it over WiFi in the app)
2. Launch **IOSLOC**
3. Click **Rechercher** to detect your device
4. Click anywhere on the map, then **Définir position**
5. Check Maps / any location-aware app on your iPhone 🎉

---

## 🏗️ Build your own DMG

```bash
cd NativeApp/iOSLocationSimulatorMac
bash build-dmg.sh 2.0.0
# → dist/IOSLOC-2.0.0-macOS-arm64.dmg
```

---

## 🤝 Contributing

Pull requests are welcome! To contribute:

1. Fork the repository
2. Create a feature branch (`git checkout -b feat/my-feature`)
3. Commit your changes (`git commit -m 'feat: add my feature'`)
4. Push and open a Pull Request

---

## 📄 License

MIT © [Evelette](https://github.com/EVELETTE) — see [LICENSE](LICENSE) for details.

---

## ⚠️ Disclaimer

IOSLOC is provided "as is" for development and testing purposes. Use responsibly and only on devices you own or have permission to test.

