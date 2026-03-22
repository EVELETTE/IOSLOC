using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Xml.Linq;
using iOSLocationSimulatorMac.Services;

namespace iOSLocationSimulatorMac.ViewModels;

public class HistoryEntry
{
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
}

public class FavoriteLocation
{
    public string Name { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Emoji { get; set; } = "📍";
    public DateTime AddedAt { get; set; } = DateTime.Now;
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly DeviceService _deviceService;
    private readonly RoutingService _routingService = new();
    private System.Threading.CancellationTokenSource? _simulationCts;
    private readonly string _favoritesPath;
    private readonly string _deviceStatePath;
    
    // Tab navigation (0=Position, 1=Simulation, 2=Advanced)
    private int _selectedTabIndex = 0;
    private bool _showOnboarding = false;
    private string _newFavoriteName = "";
    private string _distanceTravelled = "0 m";
    private bool _showDevicePicker = false;
    private bool _isSearchingDevices = false;
    
    // Verrouillage de position
    private System.Threading.Timer? _positionLockTimer;
    private bool _isPositionLocked = true;
    private double _lockedLatitude;
    private double _lockedLongitude;
    private int _lockEnforcementCount;
    private int _lockFailureCount;
    private DateTime _lastLockNotification = DateTime.MinValue;
    
    private string _statusText = "Prêt";
    private string _tunnelStatus = "⚪ Tunnel inactif";
    private string _deviceStatus = "Aucun appareil";
    private double _latitude = 48.8566;
    private double _longitude = 2.3522;
    private double _previousLatitude;
    private double _previousLongitude;
    private bool _hasPreviousPosition = false;
    private double _destinationLatitude = 48.8738;
    private double _destinationLongitude = 2.2950;
    private string _searchAddress = "";
    private bool _isTunnelRunning;
    private bool _isDeviceConnected;
    private bool _isSimulating;
    private bool _isPaused;
    private string _selectedDeviceUdid = "";
    private int _selectedTransportMode = 0; // 0=pied, 1=transport, 2=voiture
    private double _simulationProgress;
    private string _simulationStatus = "";
    private string _estimatedTime = "";
    private string _currentSpeed = "0 km/h";
    private string _distanceRemaining = "0 m";
    private string _totalDistance = "0 m";
    private double _speedMultiplier = 1.0;
    private bool _isDarkTheme = true;
    private ObservableCollection<string> _logMessages = new();
    private ObservableCollection<DeviceInfo> _devices = new();
    private ObservableCollection<FavoriteLocation> _favorites = new();
    private ObservableCollection<HistoryEntry> _history = new();
    
    // Mode de connexion (USB/WiFi)
    private bool _isUsbMode = true; // Par défaut USB
    
    // Vitesses en m/s
    private readonly double[] _transportSpeeds = { 1.4, 7.0, 14.0 }; // pied, transport, voiture
    private readonly string[] _transportNames = { "🚶 À pied", "🚇 Transport", "🚗 Voiture" };
    
    public event PropertyChangedEventHandler? PropertyChanged;
    
    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; OnPropertyChanged(); }
    }
    
    public string TunnelStatus
    {
        get => _tunnelStatus;
        set { _tunnelStatus = value; OnPropertyChanged(); }
    }
    
    public string DeviceStatus
    {
        get => _deviceStatus;
        set { _deviceStatus = value; OnPropertyChanged(); }
    }
    
    public double Latitude
    {
        get => _latitude;
        set { _latitude = value; OnPropertyChanged(); }
    }
    
    public double Longitude
    {
        get => _longitude;
        set { _longitude = value; OnPropertyChanged(); }
    }
    
    public string SearchAddress
    {
        get => _searchAddress;
        set { _searchAddress = value; OnPropertyChanged(); }
    }
    
    public bool IsTunnelRunning
    {
        get => _isTunnelRunning;
        set { _isTunnelRunning = value; OnPropertyChanged(); }
    }
    
    public bool IsDeviceConnected
    {
        get => _isDeviceConnected;
        set { _isDeviceConnected = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsDeviceNotConnected)); }
    }
    
    public bool IsDeviceNotConnected => !_isDeviceConnected;
    
    public bool IsPositionLocked
    {
        get => _isPositionLocked;
        set
        {
            if (_isPositionLocked != value)
            {
                _isPositionLocked = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LockStatusText));
                
                if (value)
                {
                    LockCurrentPosition();
                }
                else
                {
                    UnlockPosition();
                }
            }
        }
    }
    
    public string LockStatusText => _isPositionLocked 
        ? $"🔒 Position verrouillée ({_lockEnforcementCount} réapplications)" 
        : "🔓 Position non verrouillée";
    
    // Propriétés mode de connexion
    public bool IsUsbMode
    {
        get => _isUsbMode;
        set 
        { 
            _isUsbMode = value; 
            OnPropertyChanged(); 
            OnPropertyChanged(nameof(IsWifiMode));
            OnPropertyChanged(nameof(ConnectionModeDescription));
        }
    }
    
    public bool IsWifiMode => !_isUsbMode;
    
    public string ConnectionModeDescription => _isUsbMode 
        ? "Appareil connecté par câble USB. Aucun tunnel requis."
        : "Appareil connecté en WiFi. Démarrez le tunnel pour activer.";
    
    // Propriétés Simulation
    public double DestinationLatitude
    {
        get => _destinationLatitude;
        set { _destinationLatitude = value; OnPropertyChanged(); UpdateEstimatedTime(); }
    }
    
    public double DestinationLongitude
    {
        get => _destinationLongitude;
        set { _destinationLongitude = value; OnPropertyChanged(); UpdateEstimatedTime(); }
    }
    
    public int SelectedTransportMode
    {
        get => _selectedTransportMode;
        set { _selectedTransportMode = value; OnPropertyChanged(); OnPropertyChanged(nameof(TransportModeName)); UpdateEstimatedTime(); }
    }
    
    public string TransportModeName => _transportNames[_selectedTransportMode];
    
    public bool IsSimulating
    {
        get => _isSimulating;
        set { _isSimulating = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotSimulating)); }
    }
    
    public bool IsNotSimulating => !_isSimulating;
    
    public double SimulationProgress
    {
        get => _simulationProgress;
        set { _simulationProgress = value; OnPropertyChanged(); }
    }
    
    public string SimulationStatus
    {
        get => _simulationStatus;
        set { _simulationStatus = value; OnPropertyChanged(); }
    }
    
    public string EstimatedTime
    {
        get => _estimatedTime;
        set { _estimatedTime = value; OnPropertyChanged(); }
    }
    
    public string CurrentSpeed
    {
        get => _currentSpeed;
        set { _currentSpeed = value; OnPropertyChanged(); }
    }
    
    public string DistanceRemaining
    {
        get => _distanceRemaining;
        set { _distanceRemaining = value; OnPropertyChanged(); }
    }
    
    public string TotalDistance
    {
        get => _totalDistance;
        set { _totalDistance = value; OnPropertyChanged(); }
    }
    
    public ObservableCollection<FavoriteLocation> Favorites
    {
        get => _favorites;
        set { _favorites = value; OnPropertyChanged(); }
    }
    
    public ObservableCollection<string> LogMessages
    {
        get => _logMessages;
        set { _logMessages = value; OnPropertyChanged(); }
    }
    
    public ObservableCollection<DeviceInfo> Devices
    {
        get => _devices;
        set { _devices = value; OnPropertyChanged(); }
    }
    
    public ObservableCollection<HistoryEntry> History
    {
        get => _history;
        set { _history = value; OnPropertyChanged(); }
    }
    
    public bool IsPaused
    {
        get => _isPaused;
        set { _isPaused = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotPaused)); }
    }
    
    public bool IsNotPaused => !_isPaused;
    
    public double SpeedMultiplier
    {
        get => _speedMultiplier;
        set { _speedMultiplier = value; OnPropertyChanged(); OnPropertyChanged(nameof(SpeedMultiplierText)); UpdateEstimatedTime(); }
    }
    
    public string SpeedMultiplierText => $"{_speedMultiplier:F1}x";
    
    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set { _isDarkTheme = value; OnPropertyChanged(); }
    }
    
    // Tab & Onboarding
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set 
        { 
            _selectedTabIndex = value; 
            OnPropertyChanged(); 
            OnPropertyChanged(nameof(IsTabPosition));
            OnPropertyChanged(nameof(IsTabSimulation));
            OnPropertyChanged(nameof(IsTabAdvanced));
        }
    }
    
    public bool IsTabPosition => _selectedTabIndex == 0;
    public bool IsTabSimulation => _selectedTabIndex == 1;
    public bool IsTabAdvanced => _selectedTabIndex == 2;
    
    public bool ShowOnboarding
    {
        get => _showOnboarding;
        set { _showOnboarding = value; OnPropertyChanged(); }
    }
    
    public string NewFavoriteName
    {
        get => _newFavoriteName;
        set { _newFavoriteName = value; OnPropertyChanged(); }
    }
    
    public string DistanceTravelled
    {
        get => _distanceTravelled;
        set { _distanceTravelled = value; OnPropertyChanged(); }
    }
    
    public bool ShowDevicePicker
    {
        get => _showDevicePicker;
        set { _showDevicePicker = value; OnPropertyChanged(); }
    }
    
    public bool IsSearchingDevices
    {
        get => _isSearchingDevices;
        set { _isSearchingDevices = value; OnPropertyChanged(); }
    }
    
    // Commands
    public ICommand StartTunnelCommand { get; }
    public ICommand StopTunnelCommand { get; }
    public ICommand RefreshDevicesCommand { get; }
    public ICommand SetLocationCommand { get; }
    public ICommand ClearLocationCommand { get; }
    public ICommand SearchAddressCommand { get; }
    public ICommand QuickLocationCommand { get; }
    public ICommand CopyLogsCommand { get; }
    public ICommand StartSimulationCommand { get; }
    public ICommand StopSimulationCommand { get; }
    public ICommand SetTransportModeCommand { get; }
    public ICommand SwapLocationsCommand { get; }
    public ICommand UseCurrentAsStartCommand { get; }
    public ICommand SaveFavoriteCommand { get; }
    public ICommand LoadFavoriteCommand { get; }
    public ICommand RemoveFavoriteCommand { get; }
    public ICommand PauseSimulationCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public ICommand ExportHistoryCommand { get; }
    public ICommand ClearHistoryCommand { get; }
    public ICommand ImportGPXCommand { get; }
    public ICommand SetConnectionModeCommand { get; }
    public ICommand ExportGPXCommand { get; }
    public ICommand ReplayGPXCommand { get; }
    public ICommand SelectPointACommand { get; }
    public ICommand SelectPointBCommand { get; }
    public ICommand ClearRouteCommand { get; }
    public ICommand SelectTabCommand { get; }
    public ICommand DismissOnboardingCommand { get; }
    public ICommand SelectDeviceCommand { get; }
    
    // Events pour communiquer avec la MainWindow
    public event EventHandler? SelectPointARequested;
    public event EventHandler? SelectPointBRequested;
    public event EventHandler? ClearRouteRequested;
    
    public MainWindowViewModel()
    {
        _deviceService = new DeviceService();
        _favoritesPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "iOSLocationSimulator", "favorites.json");
        _deviceStatePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "iOSLocationSimulator", "devices");
        
        _deviceService.LogMessage += (s, msg) => AddLog(msg);
        _deviceService.TunnelStatusChanged += (s, running) => 
        {
            IsTunnelRunning = running;
            TunnelStatus = running ? "🟢 Tunnel actif" : "🔴 Tunnel inactif";
        };
        
        StartTunnelCommand = new RelayCommand(async _ => await StartTunnelAsync());
        StopTunnelCommand = new RelayCommand(async _ => await StopTunnelAsync());
        RefreshDevicesCommand = new RelayCommand(async _ => await RefreshDevicesAsync());
        SetLocationCommand = new RelayCommand(async _ => await SetLocationAsync());
        ClearLocationCommand = new RelayCommand(async _ => await ClearLocationAsync());
        SearchAddressCommand = new RelayCommand(async _ => await SearchAddressAsync());
        QuickLocationCommand = new RelayCommand(async p => await QuickLocationAsync(p?.ToString() ?? ""));
        CopyLogsCommand = new RelayCommand(async _ => await CopyLogsAsync());
        StartSimulationCommand = new RelayCommand(async _ => await StartSimulationAsync());
        StopSimulationCommand = new RelayCommand(_ => StopSimulation());
        SetTransportModeCommand = new RelayCommand(p => SetTransportMode(p?.ToString() ?? "0"));
        SwapLocationsCommand = new RelayCommand(_ => SwapLocations());
        UseCurrentAsStartCommand = new RelayCommand(_ => UseCurrentAsStart());
        SaveFavoriteCommand = new RelayCommand(_ => SaveCurrentAsFavorite());
        LoadFavoriteCommand = new RelayCommand(p => LoadFavorite(p as FavoriteLocation));
        RemoveFavoriteCommand = new RelayCommand(p => RemoveFavorite(p as FavoriteLocation));
        PauseSimulationCommand = new RelayCommand(_ => TogglePause());
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
        ExportHistoryCommand = new RelayCommand(async _ => await ExportHistoryAsync());
        ClearHistoryCommand = new RelayCommand(_ => ClearHistory());
        ImportGPXCommand = new RelayCommand(async _ => await ImportGPXAsync());
        ExportGPXCommand = new RelayCommand(async _ => await ExportGPXAsync());
        ReplayGPXCommand = new RelayCommand(async _ => await ReplayGPXAsync());
        SelectPointACommand = new RelayCommand(_ => SelectPointA());
        SelectPointBCommand = new RelayCommand(_ => SelectPointB());
        ClearRouteCommand = new RelayCommand(_ => ClearRoute());
        SetConnectionModeCommand = new RelayCommand(p => SetConnectionMode(p?.ToString() ?? "usb"));
        SelectTabCommand = new RelayCommand(p => { if (int.TryParse(p?.ToString(), out var idx)) SelectedTabIndex = idx; });
        DismissOnboardingCommand = new RelayCommand(_ => ShowOnboarding = false);
        SelectDeviceCommand = new RelayCommand(async p => await SelectDeviceAsync(p as DeviceInfo));
        
        UpdateEstimatedTime();
        LoadFavorites();
        CheckFirstLaunch();
        
        // Vérification initiale
        Task.Run(async () =>
        {
            await Task.Delay(500);
            await CheckInitialStatusAsync();
        });
    }
    
    private void CheckFirstLaunch()
    {
        var markerPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "iOSLocationSimulator", ".onboarding_done");
        if (!File.Exists(markerPath))
        {
            ShowOnboarding = true;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(markerPath)!);
                File.WriteAllText(markerPath, DateTime.Now.ToString("O"));
            }
            catch { }
        }
    }
    
    private async Task CheckInitialStatusAsync()
    {
        AddLog("Vérification du statut initial...");
        
        // Vérifie le tunnel
        var tunnelRunning = await _deviceService.CheckTunnelStatusAsync();
        IsTunnelRunning = tunnelRunning;
        TunnelStatus = tunnelRunning ? "🟢 Tunnel actif" : "⚪ Tunnel inactif";
        
        // Vérifie les appareils
        await RefreshDevicesAsync();
    }
    
    private async Task StartTunnelAsync()
    {
        StatusText = "Démarrage du tunnel...";
        AddLog("⚠️ Note: Le tunnel nécessite les droits sudo.");
        AddLog("Si demandé, entrez votre mot de passe dans le terminal.");
        
        var success = await _deviceService.StartTunnelAsync();
        
        if (success)
        {
            StatusText = "Tunnel démarré";
            TunnelStatus = "🟢 Tunnel actif";
            IsTunnelRunning = true;
        }
        else
        {
            StatusText = "Échec du démarrage du tunnel";
            AddLog("💡 Essayez de lancer manuellement dans un terminal:");
            AddLog("sudo /Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3 remote tunneld");
        }
    }
    
    private async Task StopTunnelAsync()
    {
        StatusText = "Arrêt du tunnel...";
        await _deviceService.StopTunnelAsync();
        StatusText = "Tunnel arrêté";
        TunnelStatus = "🔴 Tunnel inactif";
        IsTunnelRunning = false;
    }
    
    private async Task RefreshDevicesAsync()
    {
        StatusText = "Recherche d'appareils...";
        IsSearchingDevices = true;
        Devices.Clear();
        ShowDevicePicker = false;
        
        // Recherche USB + WiFi simultanément
        var devices = await _deviceService.GetAllDevicesAsync();
        
        foreach (var device in devices)
        {
            Devices.Add(device);
        }
        
        IsSearchingDevices = false;
        
        if (devices.Count == 1)
        {
            // Un seul appareil → sélection automatique
            await SelectDeviceAsync(devices[0]);
        }
        else if (devices.Count > 1)
        {
            // Plusieurs appareils → afficher le sélecteur
            ShowDevicePicker = true;
            StatusText = $"{devices.Count} appareils trouvés — sélectionnez";
        }
        else
        {
            DeviceStatus = "❌ Aucun appareil";
            IsDeviceConnected = false;
            StatusText = "Aucun appareil trouvé (USB ni WiFi)";
        }
    }
    
    private async Task SelectDeviceAsync(DeviceInfo? device)
    {
        if (device == null) return;
        
        ShowDevicePicker = false;
        _selectedDeviceUdid = device.Udid;
        DeviceStatus = $"📱 {device.DeviceName} (iOS {device.ProductVersion}) [{device.ConnectionType}]";
        IsDeviceConnected = true;
        
        // Si WiFi sélectionné, basculer en mode WiFi
        IsUsbMode = device.ConnectionType == "USB";
        
        StatusText = "Appareil connecté";
        AddLog($"✅ Appareil sélectionné: {device.DeviceName} ({device.ConnectionType})");
        await LoadDeviceLocationAsync(device.Udid);
    }
    
    private async Task SetLocationAsync()
    {
        if (!IsTunnelRunning)
        {
            AddLog("⚠️ Le tunnel doit être actif pour changer la position");
            StatusText = "Tunnel requis";
            return;
        }
        
        StatusText = "Définition de la position...";
        
        // Sauvegarde la position actuelle avant de changer
        _previousLatitude = Latitude;
        _previousLongitude = Longitude;
        _hasPreviousPosition = true;
        
        var success = await _deviceService.SetLocationAsync(Latitude, Longitude, silent: false, udid: _selectedDeviceUdid);
        StatusText = success ? "Position définie ✓" : "Erreur de positionnement";
        if (success)
        {
            if (!string.IsNullOrEmpty(_selectedDeviceUdid))
                SaveDeviceLocationState(_selectedDeviceUdid);
            // Auto-lock après chaque changement de position
            if (!_isPositionLocked)
                IsPositionLocked = true;
            else
                LockCurrentPosition(); // Re-lock sur les nouvelles coordonnées
        }
    }
    
    private async Task ClearLocationAsync()
    {
        StatusText = "Réinitialisation...";
        
        // Arrête la simulation de position
        await _deviceService.ClearLocationAsync(udid: _selectedDeviceUdid);
        
        if (_hasPreviousPosition)
        {
            // Restaure la dernière position enregistrée
            Latitude = _previousLatitude;
            Longitude = _previousLongitude;
            _hasPreviousPosition = false;
            AddLog($"↩️ Position restaurée: {Latitude:F4}°, {Longitude:F4}°");
            StatusText = "Position restaurée ✓";
        }
        else
        {
            // Pas de position précédente → géolocalisation IP
            StatusText = "Détection de la position...";
            await LoadRealPositionAsync();
            StatusText = "Position réelle restaurée ✓";
        }
    }
    
    private async Task LoadRealPositionAsync()
    {
        try
        {
            using var client = new System.Net.Http.HttpClient();
            client.Timeout = TimeSpan.FromSeconds(4);
            client.DefaultRequestHeaders.Add("User-Agent", "iOSLocationSimulator/1.0");
            
            try
            {
                var response = await client.GetStringAsync("https://ipapi.co/json/");
                var doc = JsonDocument.Parse(response);
                Latitude = doc.RootElement.GetProperty("latitude").GetDouble();
                Longitude = doc.RootElement.GetProperty("longitude").GetDouble();
                var city = doc.RootElement.TryGetProperty("city", out var cityEl) ? cityEl.GetString() : "";
                AddLog($"📍 Position réelle détectée: {city} ({Latitude:F2}°, {Longitude:F2}°)");
                return;
            }
            catch
            {
                var response2 = await client.GetStringAsync("http://ip-api.com/json/?fields=lat,lon,city,status");
                var doc2 = JsonDocument.Parse(response2);
                if (doc2.RootElement.TryGetProperty("status", out var st) && st.GetString() == "success")
                {
                    Latitude = doc2.RootElement.GetProperty("lat").GetDouble();
                    Longitude = doc2.RootElement.GetProperty("lon").GetDouble();
                    var city2 = doc2.RootElement.TryGetProperty("city", out var c2) ? c2.GetString() : "";
                    AddLog($"📍 Position réelle détectée: {city2} ({Latitude:F2}°, {Longitude:F2}°)");
                    return;
                }
            }
        }
        catch { }
        
        AddLog("📍 Position par défaut (Paris)");
        Latitude = 48.8566;
        Longitude = 2.3522;
    }
    
    private async Task SearchAddressAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchAddress))
            return;
            
        StatusText = "Recherche de l'adresse...";
        AddLog($"Recherche: {SearchAddress}");
        
        try
        {
            using var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.Add("User-Agent", "iOSLocationSimulator/1.0");
            
            var encodedAddress = Uri.EscapeDataString(SearchAddress);
            var url = $"https://nominatim.openstreetmap.org/search?format=json&q={encodedAddress}&limit=1";
            
            var response = await client.GetStringAsync(url);
            var results = Newtonsoft.Json.JsonConvert.DeserializeObject<dynamic>(response);
            
            if (results != null && results.Count > 0)
            {
                // Utilise InvariantCulture pour parser les coordonnées (point comme séparateur décimal)
                Latitude = double.Parse(results[0].lat.ToString(), System.Globalization.CultureInfo.InvariantCulture);
                Longitude = double.Parse(results[0].lon.ToString(), System.Globalization.CultureInfo.InvariantCulture);
                var displayName = results[0].display_name.ToString();
                AddLog($"Trouvé: {displayName}");
                StatusText = "Adresse trouvée";
            }
            else
            {
                AddLog("Adresse non trouvée");
                StatusText = "Adresse non trouvée";
            }
        }
        catch (Exception ex)
        {
            AddLog($"Erreur recherche: {ex.Message}");
            StatusText = "Erreur de recherche";
        }
    }
    
    private async Task QuickLocationAsync(string location)
    {
        switch (location)
        {
            case "paris":
                Latitude = 48.8566; Longitude = 2.3522;
                AddLog("📍 Paris, France");
                break;
            case "newyork":
                Latitude = 40.7128; Longitude = -74.0060;
                AddLog("📍 New York, USA");
                break;
            case "london":
                Latitude = 51.5074; Longitude = -0.1278;
                AddLog("📍 Londres, UK");
                break;
            case "tokyo":
                Latitude = 35.6762; Longitude = 139.6503;
                AddLog("📍 Tokyo, Japon");
                break;
            case "dubai":
                Latitude = 25.2048; Longitude = 55.2708;
                AddLog("📍 Dubai, EAU");
                break;
            case "sydney":
                Latitude = -33.8688; Longitude = 151.2093;
                AddLog("📍 Sydney, Australie");
                break;
            case "rome":
                Latitude = 41.9028; Longitude = 12.4964;
                AddLog("📍 Rome, Italie");
                break;
            case "losangeles":
                Latitude = 34.0522; Longitude = -118.2437;
                AddLog("📍 Los Angeles, USA");
                break;
            case "hongkong":
                Latitude = 22.3193; Longitude = 114.1694;
                AddLog("📍 Hong Kong");
                break;
            case "singapore":
                Latitude = 1.3521; Longitude = 103.8198;
                AddLog("📍 Singapour");
                break;
            case "miami":
                Latitude = 25.7617; Longitude = -80.1918;
                AddLog("📍 Miami, USA");
                break;
            case "berlin":
                Latitude = 52.5200; Longitude = 13.4050;
                AddLog("📍 Berlin, Allemagne");
                break;
        }
        
        await SetLocationAsync();
    }
    
    private async Task LoadDeviceLocationAsync(string udid)
    {
        // Priorité 1: Géolocalisation IP (position fraîche approximative)
        var gotFreshLocation = false;
        try
        {
            using var client = new System.Net.Http.HttpClient();
            client.Timeout = TimeSpan.FromSeconds(4);
            client.DefaultRequestHeaders.Add("User-Agent", "iOSLocationSimulator/1.0");
            
            // Essai ipapi.co
            try
            {
                var response = await client.GetStringAsync("https://ipapi.co/json/");
                var doc = JsonDocument.Parse(response);
                Latitude = doc.RootElement.GetProperty("latitude").GetDouble();
                Longitude = doc.RootElement.GetProperty("longitude").GetDouble();
                var city = doc.RootElement.TryGetProperty("city", out var cityEl) ? cityEl.GetString() : "";
                AddLog($"📍 Position détectée: {city} ({Latitude:F2}°, {Longitude:F2}°)");
                gotFreshLocation = true;
            }
            catch
            {
                // Essai fallback ip-api.com
                try
                {
                    var response2 = await client.GetStringAsync("http://ip-api.com/json/?fields=lat,lon,city,status");
                    var doc2 = JsonDocument.Parse(response2);
                    if (doc2.RootElement.TryGetProperty("status", out var st) && st.GetString() == "success")
                    {
                        Latitude = doc2.RootElement.GetProperty("lat").GetDouble();
                        Longitude = doc2.RootElement.GetProperty("lon").GetDouble();
                        var city2 = doc2.RootElement.TryGetProperty("city", out var c2) ? c2.GetString() : "";
                        AddLog($"📍 Position détectée: {city2} ({Latitude:F2}°, {Longitude:F2}°)");
                        gotFreshLocation = true;
                    }
                }
                catch { /* Les deux services ont échoué */ }
            }
        }
        catch { /* Pas de réseau */ }

        // Priorité 2: État sauvegardé (si géoloc a échoué)
        if (!gotFreshLocation)
        {
            var filePath = Path.Combine(_deviceStatePath, $"{udid}.json");
            if (File.Exists(filePath))
            {
                try
                {
                    var json = await File.ReadAllTextAsync(filePath);
                    var doc = JsonDocument.Parse(json);
                    Latitude = doc.RootElement.GetProperty("lat").GetDouble();
                    Longitude = doc.RootElement.GetProperty("lon").GetDouble();
                    AddLog($"📍 Dernière position restaurée: {Latitude:F4}°, {Longitude:F4}°");
                    gotFreshLocation = true;
                }
                catch { }
            }
        }

        if (!gotFreshLocation)
        {
            AddLog("📍 Position par défaut (Paris)");
        }
    }

    private void SaveDeviceLocationState(string udid)
    {
        try
        {
            Directory.CreateDirectory(_deviceStatePath);
            var filePath = Path.Combine(_deviceStatePath, $"{udid}.json");
            var state = JsonSerializer.Serialize(new { lat = Latitude, lon = Longitude });
            File.WriteAllText(filePath, state);
        }
        catch { /* Non bloquant */ }
    }

    private void AddLog(string message)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            LogMessages.Add(message);
            
            // Limite à 100 messages
            while (LogMessages.Count > 100)
            {
                LogMessages.RemoveAt(0);
            }
        });
    }
    
    private async Task CopyLogsAsync()
    {
        try
        {
            var allLogs = string.Join("\n", LogMessages);
            var clipboard = Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow?.Clipboard
                : null;
            
            if (clipboard != null)
            {
                await clipboard.SetTextAsync(allLogs);
                AddLog("✓ Logs copiés dans le presse-papiers");
                StatusText = "Logs copiés!";
            }
            else
            {
                AddLog("Erreur: Impossible d'accéder au presse-papiers");
            }
        }
        catch (Exception ex)
        {
            AddLog($"Erreur copie: {ex.Message}");
        }
    }
    
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
    
    // === SIMULATION DE DÉPLACEMENT ===
    
    private void SetTransportMode(string mode)
    {
        if (int.TryParse(mode, out int modeIndex) && modeIndex >= 0 && modeIndex < 3)
        {
            SelectedTransportMode = modeIndex;
            AddLog($"Mode de transport: {_transportNames[modeIndex]}");
        }
    }
    
    private void SwapLocations()
    {
        var tempLat = Latitude;
        var tempLon = Longitude;
        Latitude = DestinationLatitude;
        Longitude = DestinationLongitude;
        DestinationLatitude = tempLat;
        DestinationLongitude = tempLon;
        AddLog("↔️ Positions inversées");
    }
    
    private void UseCurrentAsStart()
    {
        // Utilise la position actuelle comme point de départ
        AddLog("📍 Position actuelle définie comme départ");
    }
    
    private void UpdateEstimatedTime()
    {
        var distance = CalculateDistance(Latitude, Longitude, DestinationLatitude, DestinationLongitude);
        var speed = _transportSpeeds[_selectedTransportMode] * _speedMultiplier;
        var timeSeconds = distance / speed;
        
        if (timeSeconds < 60)
            EstimatedTime = $"~{(int)timeSeconds}s";
        else if (timeSeconds < 3600)
            EstimatedTime = $"~{(int)(timeSeconds / 60)}min";
        else
            EstimatedTime = $"~{(int)(timeSeconds / 3600)}h{(int)((timeSeconds % 3600) / 60)}min";
    }
    
    private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
    {
        // Formule de Haversine pour calculer la distance en mètres
        const double R = 6371000; // Rayon de la Terre en mètres
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return R * c;
    }
    
    private double ToRadians(double degrees) => degrees * Math.PI / 180;
    
    private async Task StartSimulationAsync()
    {
        if (!IsTunnelRunning)
        {
            AddLog("⚠️ Le tunnel doit être actif pour simuler un déplacement");
            StatusText = "Tunnel requis";
            return;
        }
        
        if (IsSimulating)
        {
            AddLog("⚠️ Simulation déjà en cours");
            return;
        }
        
        var distance = CalculateDistance(Latitude, Longitude, DestinationLatitude, DestinationLongitude);
        var speed = _transportSpeeds[_selectedTransportMode] * _speedMultiplier;
        var totalTimeSeconds = distance / speed;
        
        // Initialise les statistiques
        TotalDistance = FormatDistance(distance);
        CurrentSpeed = $"{speed * 3.6:F1} km/h";
        DistanceRemaining = TotalDistance;
        
        AddLog($"🚀 Démarrage simulation {_transportNames[_selectedTransportMode]} ({_speedMultiplier:F1}x)");
        AddLog($"   Distance: {(distance / 1000):F2} km");
        AddLog($"   Vitesse: {(speed * 3.6):F1} km/h");
        AddLog($"   Durée estimée: {EstimatedTime}");
        
        IsSimulating = true;
        SimulationProgress = 0;
        _simulationCts = new System.Threading.CancellationTokenSource();
        
        var startLat = Latitude;
        var startLon = Longitude;
        var endLat = DestinationLatitude;
        var endLon = DestinationLongitude;
        
        // Calcule l'itinéraire réel via RoutingService
        AddLog("📍 Calcul de l'itinéraire en cours...");
        var route = await _routingService.CalculateRouteAsync(startLat, startLon, endLat, endLon, _selectedTransportMode);
        
        if (route == null || route.Points.Count < 2)
        {
            AddLog("❌ Impossible de calculer l'itinéraire - utilisation du vol d'oiseau");
            // Fallback en ligne droite
            route = new RouteResult
            {
                Points = new List<RoutePoint>
                {
                    new() { Latitude = startLat, Longitude = startLon },
                    new() { Latitude = endLat, Longitude = endLon }
                },
                DistanceMeters = distance,
                DurationSeconds = totalTimeSeconds
            };
        }
        
        // Utilise les waypoints de l'itinéraire
        var totalSteps = route.Points.Count;
        var delayMs = Math.Max(300, Math.Min(2000, (int)(totalTimeSeconds * 1000 / totalSteps)));
        
        AddLog($"   🗺️ {totalSteps} waypoints sur l'itinéraire");
        AddLog($"   📊 Route: {route.Summary}");
        AddLog($"   ⏱️ Intervalle: {delayMs}ms entre chaque point");
        
        try
        {
            var startTime = DateTime.Now;
            var random = new Random();
            
            for (int step = 0; step < totalSteps && !_simulationCts.Token.IsCancellationRequested; step++)
            {
                // Gère la pause
                while (_isPaused && !_simulationCts.Token.IsCancellationRequested)
                {
                    await Task.Delay(200, _simulationCts.Token);
                }
                
                if (_simulationCts.Token.IsCancellationRequested) break;
                
                var progress = (double)step / (totalSteps - 1);
                SimulationProgress = progress * 100;
                
                // Utilise le waypoint du routage (PAS d'interpolation linéaire!)
                var currentLat = route.Points[step].Latitude;
                var currentLon = route.Points[step].Longitude;
                
                // Ajoute une légère variation pour simuler un mouvement réaliste
                var variation = 0.000002 * (random.NextDouble() - 0.5);
                currentLat += variation;
                currentLon += variation;
                
                // Met à jour la position UI
                Latitude = currentLat;
                Longitude = currentLon;
                
                // Ajoute à l'historique (toutes les 10 étapes pour ne pas surcharger)
                if (step % 10 == 0 || step == totalSteps)
                {
                    AddToHistory(currentLat, currentLon, "Simulation", $"{_transportNames[_selectedTransportMode]} - {progress * 100:F0}%");
                }
                
                var elapsed = DateTime.Now - startTime;
                var remaining = TimeSpan.FromSeconds((totalTimeSeconds * (1 - progress)));
                var distanceRemainingMeters = distance * (1 - progress);
                
                DistanceRemaining = FormatDistance(distanceRemainingMeters);
                SimulationStatus = $"{progress * 100:F0}% - Reste: {FormatTimeSpan(remaining)}";
                
                // Envoie la position au téléphone (avec timeout de 5 secondes)
                try
                {
                    using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(5));
                    using var linked = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(_simulationCts!.Token, cts.Token);
                    var setTask = _deviceService.SetLocationAsync(currentLat, currentLon, silent: false, udid: _selectedDeviceUdid);
                    var completedTask = await Task.WhenAny(setTask, Task.Delay(5000, linked.Token));
                    
                    if (completedTask != setTask)
                    {
                        AddLog($"⚠️ Timeout envoi position (étape {step})");
                    }
                }
                catch (OperationCanceledException) when (!_simulationCts.Token.IsCancellationRequested)
                {
                    // Timeout ignoré, on continue
                }
                
                // Délai entre les étapes
                await Task.Delay(delayMs, _simulationCts.Token);
            }
            
            if (!_simulationCts.Token.IsCancellationRequested)
            {
                // Arrivée
                Latitude = endLat;
                Longitude = endLon;
                await _deviceService.SetLocationAsync(endLat, endLon, silent: false, udid: _selectedDeviceUdid);
                
                SimulationProgress = 100;
                SimulationStatus = "✓ Arrivée!";
                AddLog("🏁 Simulation terminée - Arrivée à destination!");
                StatusText = "Arrivé à destination";
            }
        }
        catch (OperationCanceledException)
        {
            AddLog("⏹️ Simulation annulée");
            SimulationStatus = "Annulée";
        }
        catch (Exception ex)
        {
            AddLog($"❌ Erreur simulation: {ex.Message}");
            SimulationStatus = "Erreur";
        }
        finally
        {
            IsSimulating = false;
            _simulationCts?.Dispose();
            _simulationCts = null;
        }
    }
    
    private void StopSimulation()
    {
        if (_simulationCts != null && !_simulationCts.IsCancellationRequested)
        {
            _simulationCts.Cancel();
            AddLog("⏹️ Arrêt de la simulation...");
            StatusText = "Simulation arrêtée";
        }
    }
    
    private string FormatTimeSpan(TimeSpan ts)
    {
        if (ts.TotalSeconds < 60) return $"{(int)ts.TotalSeconds}s";
        if (ts.TotalMinutes < 60) return $"{(int)ts.TotalMinutes}m{ts.Seconds}s";
        return $"{(int)ts.TotalHours}h{ts.Minutes}m";
    }
    
    // ======= Gestion des favoris =======
    
    private void LoadFavorites()
    {
        try
        {
            if (File.Exists(_favoritesPath))
            {
                var json = File.ReadAllText(_favoritesPath);
                var loaded = JsonSerializer.Deserialize<List<FavoriteLocation>>(json);
                if (loaded != null)
                {
                    _favorites.Clear();
                    foreach (var fav in loaded.OrderByDescending(f => f.AddedAt))
                    {
                        _favorites.Add(fav);
                    }
                    AddLog($"📍 {_favorites.Count} favori(s) chargé(s)");
                }
            }
        }
        catch (Exception ex)
        {
            AddLog($"⚠️ Erreur chargement favoris: {ex.Message}");
        }
    }
    
    private void SaveFavorites()
    {
        try
        {
            var dir = Path.GetDirectoryName(_favoritesPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            
            var json = JsonSerializer.Serialize(_favorites.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_favoritesPath, json);
        }
        catch (Exception ex)
        {
            AddLog($"⚠️ Erreur sauvegarde favoris: {ex.Message}");
        }
    }
    
    private void SaveCurrentAsFavorite()
    {
        var name = string.IsNullOrWhiteSpace(_newFavoriteName) 
            ? $"Position {DateTime.Now:dd/MM HH:mm}" 
            : _newFavoriteName;
        var emoji = "📍";
        
        // Déterminer un emoji basé sur le type de lieu (simple heuristique)
        if (Math.Abs(Latitude - 48.8566) < 0.1 && Math.Abs(Longitude - 2.3522) < 0.5)
            emoji = "🇫🇷";
        else if (Latitude > 50)
            emoji = "❄️";
        else if (Latitude < 30)
            emoji = "☀️";
        
        var favorite = new FavoriteLocation
        {
            Name = name,
            Latitude = Latitude,
            Longitude = Longitude,
            Emoji = emoji,
            AddedAt = DateTime.Now
        };
        
        _favorites.Insert(0, favorite);
        SaveFavorites();
        NewFavoriteName = "";
        AddLog($"⭐ Position sauvegardée: {name}");
        StatusText = "Favori ajouté!";
    }
    
    private void LoadFavorite(FavoriteLocation? favorite)
    {
        if (favorite == null) return;
        
        Latitude = favorite.Latitude;
        Longitude = favorite.Longitude;
        AddLog($"📍 Position chargée: {favorite.Name}");
        StatusText = $"Chargé: {favorite.Name}";
    }
    
    private void RemoveFavorite(FavoriteLocation? favorite)
    {
        if (favorite == null) return;
        
        _favorites.Remove(favorite);
        SaveFavorites();
        AddLog($"🗑️ Favori supprimé: {favorite.Name}");
    }
    
    // ======= Formatage distance =======
    
    private string FormatDistance(double meters)
    {
        if (meters < 1000) return $"{(int)meters} m";
        return $"{meters / 1000:F1} km";
    }
    
    // ======= PAUSE/REPRISE =======
    
    private void TogglePause()
    {
        if (!IsSimulating) return;
        
        IsPaused = !IsPaused;
        
        if (IsPaused)
        {
            AddLog("⏸️ Simulation en pause");
            StatusText = "En pause";
            SimulationStatus = "⏸️ Pause";
        }
        else
        {
            AddLog("▶️ Simulation reprise");
            StatusText = "Simulation en cours";
        }
    }
    
    // ======= HISTORIQUE =======
    
    private void AddToHistory(double lat, double lon, string action, string details)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _history.Insert(0, new HistoryEntry
            {
                Timestamp = DateTime.Now,
                Latitude = lat,
                Longitude = lon,
                Action = action,
                Details = details
            });
            
            // Limite à 500 entrées
            while (_history.Count > 500)
            {
                _history.RemoveAt(_history.Count - 1);
            }
        });
    }
    
    private async Task ExportHistoryAsync()
    {
        try
        {
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var filename = $"gps_history_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var filepath = Path.Combine(desktopPath, filename);
            
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("Timestamp,Latitude,Longitude,Action,Details");
            
            foreach (var entry in _history)
            {
                csv.AppendLine($"{entry.Timestamp:yyyy-MM-dd HH:mm:ss},{entry.Latitude},{entry.Longitude},\"{entry.Action}\",\"{entry.Details}\"");
            }
            
            await File.WriteAllTextAsync(filepath, csv.ToString());
            
            AddLog($"✅ Historique exporté: {filename}");
            StatusText = "Historique exporté!";
        }
        catch (Exception ex)
        {
            AddLog($"❌ Erreur export historique: {ex.Message}");
        }
    }
    
    private void ClearHistory()
    {
        _history.Clear();
        AddLog("🗑️ Historique effacé");
        StatusText = "Historique vidé";
    }
    
    // ======= THEME =======
    
    private void ToggleTheme()
    {
        IsDarkTheme = !IsDarkTheme;
        AddLog($"🎨 Thème: {(IsDarkTheme ? "Sombre" : "Clair")}");
        StatusText = $"Thème {(IsDarkTheme ? "sombre" : "clair")}";
    }
    
    // ======= IMPORT/EXPORT GPX =======
    
    private async Task ImportGPXAsync()
    {
        try
        {
            var openDialog = new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = "Importer un fichier GPX",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new Avalonia.Platform.Storage.FilePickerFileType("Fichiers GPX")
                    {
                        Patterns = new[] { "*.gpx" }
                    }
                }
            };
            
            var window = Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
            
            if (window == null) return;
            
            var files = await window.StorageProvider.OpenFilePickerAsync(openDialog);
            if (files.Count == 0) return;
            
            var filePath = files[0].Path.LocalPath;
            var gpxContent = await File.ReadAllTextAsync(filePath);
            var gpx = XDocument.Parse(gpxContent);
            
            XNamespace ns = "http://www.topografix.com/GPX/1/1";
            
            // Lire les waypoints
            var waypoints = gpx.Descendants(ns + "wpt").ToList();
            if (waypoints.Count > 0)
            {
                AddLog($"📍 GPX importé: {waypoints.Count} points trouvés");
                
                // Charge le premier point
                var firstWpt = waypoints.First();
                var lat = double.Parse(firstWpt.Attribute("lat")?.Value ?? "0");
                var lon = double.Parse(firstWpt.Attribute("lon")?.Value ?? "0");
                
                Latitude = lat;
                Longitude = lon;
                
                // Si plusieurs points, propose de les sauver comme destination
                if (waypoints.Count > 1)
                {
                    var lastWpt = waypoints.Last();
                    DestinationLatitude = double.Parse(lastWpt.Attribute("lat")?.Value ?? "0");
                    DestinationLongitude = double.Parse(lastWpt.Attribute("lon")?.Value ?? "0");
                    AddLog($"🎯 Destination définie: dernier point du GPX");
                }
                
                StatusText = $"GPX chargé: {waypoints.Count} points";
            }
            else
            {
                // Lire les tracks
                var trackPoints = gpx.Descendants(ns + "trkpt").ToList();
                if (trackPoints.Count > 0)
                {
                    AddLog($"📍 GPX track importé: {trackPoints.Count} points");
                    
                    var firstPt = trackPoints.First();
                    var lat = double.Parse(firstPt.Attribute("lat")?.Value ?? "0");
                    var lon = double.Parse(firstPt.Attribute("lon")?.Value ?? "0");
                    
                    Latitude = lat;
                    Longitude = lon;
                    
                    if (trackPoints.Count > 1)
                    {
                        var lastPt = trackPoints.Last();
                        DestinationLatitude = double.Parse(lastPt.Attribute("lat")?.Value ?? "0");
                        DestinationLongitude = double.Parse(lastPt.Attribute("lon")?.Value ?? "0");
                    }
                    
                    StatusText = $"GPX track chargé: {trackPoints.Count} points";
                }
            }
        }
        catch (Exception ex)
        {
            AddLog($"❌ Erreur import GPX: {ex.Message}");
        }
    }
    
    private async Task ExportGPXAsync()
    {
        try
        {
            if (_history.Count == 0)
            {
                AddLog("⚠️ Aucune donnée à exporter");
                return;
            }
            
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var filename = $"gps_track_{DateTime.Now:yyyyMMdd_HHmmss}.gpx";
            var filepath = Path.Combine(desktopPath, filename);
            
            XNamespace ns = "http://www.topografix.com/GPX/1/1";
            
            var gpx = new XDocument(
                new XDeclaration("1.0", "UTF-8", "no"),
                new XElement(ns + "gpx",
                    new XAttribute("version", "1.1"),
                    new XAttribute("creator", "iOS Location Simulator"),
                    new XElement(ns + "metadata",
                        new XElement(ns + "name", "GPS Track Export"),
                        new XElement(ns + "time", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"))
                    ),
                    new XElement(ns + "trk",
                        new XElement(ns + "name", "Simulation Track"),
                        new XElement(ns + "trkseg",
                            _history.OrderBy(h => h.Timestamp).Select(h =>
                                new XElement(ns + "trkpt",
                                    new XAttribute("lat", h.Latitude.ToString("F6")),
                                    new XAttribute("lon", h.Longitude.ToString("F6")),
                                    new XElement(ns + "time", h.Timestamp.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")),
                                    new XElement(ns + "name", h.Action),
                                    new XElement(ns + "desc", h.Details)
                                )
                            )
                        )
                    )
                )
            );
            
            await File.WriteAllTextAsync(filepath, gpx.ToString());
            
            AddLog($"✅ GPX exporté: {filename}");
            AddLog($"   {_history.Count} points dans le fichier");
            StatusText = "GPX exporté!";
        }
        catch (Exception ex)
        {
            AddLog($"❌ Erreur export GPX: {ex.Message}");
        }
    }
    
    private async Task ReplayGPXAsync()
    {
        try
        {
            var openDialog = new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = "Rejouer un fichier GPX",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new Avalonia.Platform.Storage.FilePickerFileType("Fichiers GPX")
                    {
                        Patterns = new[] { "*.gpx" }
                    }
                }
            };
            
            var window = Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
            
            if (window == null) return;
            
            var files = await window.StorageProvider.OpenFilePickerAsync(openDialog);
            if (files.Count == 0) return;
            
            if (!IsTunnelRunning)
            {
                AddLog("⚠️ Le tunnel doit être actif pour rejouer un GPX");
                return;
            }
            
            if (IsSimulating)
            {
                AddLog("⚠️ Arrêtez la simulation en cours d'abord");
                return;
            }
            
            var filePath = files[0].Path.LocalPath;
            var gpxContent = await File.ReadAllTextAsync(filePath);
            var gpx = XDocument.Parse(gpxContent);
            
            XNamespace ns = "http://www.topografix.com/GPX/1/1";
            
            var trackPoints = gpx.Descendants(ns + "trkpt").ToList();
            if (trackPoints.Count == 0)
            {
                trackPoints = gpx.Descendants(ns + "wpt").ToList();
            }
            
            if (trackPoints.Count == 0)
            {
                AddLog("❌ Aucun point trouvé dans le GPX");
                return;
            }
            
            AddLog($"🎬 Replay GPX: {trackPoints.Count} points");
            IsSimulating = true;
            _simulationCts = new System.Threading.CancellationTokenSource();
            
            var totalPoints = trackPoints.Count;
            
            for (int i = 0; i < totalPoints && !_simulationCts.Token.IsCancellationRequested; i++)
            {
                // Gère la pause
                while (_isPaused && !_simulationCts.Token.IsCancellationRequested)
                {
                    await Task.Delay(200, _simulationCts.Token);
                }
                
                if (_simulationCts.Token.IsCancellationRequested) break;
                
                var pt = trackPoints[i];
                var lat = double.Parse(pt.Attribute("lat")?.Value ?? "0");
                var lon = double.Parse(pt.Attribute("lon")?.Value ?? "0");
                
                Latitude = lat;
                Longitude = lon;
                
                SimulationProgress = ((double)i / totalPoints) * 100;
                SimulationStatus = $"{i + 1}/{totalPoints} points";
                
                await _deviceService.SetLocationAsync(lat, lon, silent: false, udid: _selectedDeviceUdid);
                AddToHistory(lat, lon, "GPX Replay", $"Point {i + 1}/{totalPoints}");
                
                // Délai entre les points (ajustable avec le multiplicateur)
                var delayMs = (int)(1000 / _speedMultiplier);
                await Task.Delay(delayMs, _simulationCts.Token);
            }
            
            if (!_simulationCts.Token.IsCancellationRequested)
            {
                SimulationProgress = 100;
                SimulationStatus = "✓ GPX terminé";
                AddLog("🏁 Replay GPX terminé!");
            }
            
            IsSimulating = false;
            _simulationCts?.Dispose();
            _simulationCts = null;
        }
        catch (Exception ex)
        {
            AddLog($"❌ Erreur replay GPX: {ex.Message}");
            IsSimulating = false;
        }
    }
    
    // Gestion des routes et points A/B
    private void SelectPointA()
    {
        AddLog("🟢 Cliquez sur la carte pour définir le Point A (départ)");
        SelectPointARequested?.Invoke(this, EventArgs.Empty);
    }
    
    private void SelectPointB()
    {
        AddLog("🔴 Cliquez sur la carte pour définir le Point B (arrivée)");
        SelectPointBRequested?.Invoke(this, EventArgs.Empty);
    }
    
    private void ClearRoute()
    {
        AddLog("🗑️ Trajet effacé");
        ClearRouteRequested?.Invoke(this, EventArgs.Empty);
    }
    
    // ========== VERROUILLAGE DE POSITION ==========
    
    private void LockCurrentPosition()
    {
        if (!_isDeviceConnected)
        {
            AddLog("⚠️ Aucun appareil connecté pour verrouiller la position");
            IsPositionLocked = false;
            return;
        }
        
        if (!_isTunnelRunning)
        {
            AddLog("⚠️ Le tunnel doit être actif pour verrouiller la position");
            IsPositionLocked = false;
            return;
        }
        
        _lockedLatitude = _latitude;
        _lockedLongitude = _longitude;
        _lockEnforcementCount = 0;
        _lockFailureCount = 0;
        
        // Timer vérifie toutes les 5 secondes (fréquent car iOS réinitialise la position)
        _positionLockTimer = new System.Threading.Timer(
            EnforcePositionLock,
            null,
            TimeSpan.FromSeconds(2),   // Premier check après 2s
            TimeSpan.FromSeconds(5)    // Puis toutes les 5s (iOS reset ~10-15s)
        );
        
        AddLog($"🔒 Position verrouillée: {_lockedLatitude:F6}, {_lockedLongitude:F6}");
        AddLog("⚡ Surveillance toutes les 5s - la position sera maintenue");
        StatusText = "🔒 Position verrouillée";
    }
    
    private async void UnlockPosition()
    {
        _positionLockTimer?.Dispose();
        _positionLockTimer = null;
        _lockEnforcementCount = 0;
        _lockFailureCount = 0;
        
        // Arrête le processus de simulation
        await _deviceService.StopLocationSimulationAsync();
        
        AddLog("🔓 Position déverrouillée - simulation arrêtée");
        StatusText = "Prêt";
        OnPropertyChanged(nameof(LockStatusText));
    }
    
    private async void EnforcePositionLock(object? state)
    {
        if (!_isPositionLocked || !_isDeviceConnected)
        {
            return;
        }
        
        // Vérifie que le tunnel est toujours actif
        if (!_isTunnelRunning)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                AddLog("⚠️ Tunnel inactif - désactivation du verrouillage");
                IsPositionLocked = false;
            });
            return;
        }
        
        try
        {
            // Vérifie si le processus de simulation est toujours actif
            if (!_deviceService.IsLocationSimulationActive)
            {
                // Le processus s'est arrêté, on le relance
                _lockFailureCount++;
                
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    AddLog($"⚠️ Simulation arrêtée, relance... ({_lockFailureCount}/3)");
                });
                
                if (_lockFailureCount >= 3)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        AddLog($"❌ Verrouillage désactivé après {_lockFailureCount} échecs consécutifs");
                        IsPositionLocked = false;
                    });
                    return;
                }
                
                // Relance la simulation
                var success = await _deviceService.SetLocationAsync(
                    _lockedLatitude, 
                    _lockedLongitude, 
                    silent: false,
                    udid: _selectedDeviceUdid
                );
                
                if (success)
                {
                    _lockFailureCount = 0;
                    _lockEnforcementCount++;
                    
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        AddLog($"✅ Simulation relancée avec succès");
                        StatusText = "🔒 Verrouillage actif";
                    });
                }
            }
            else
            {
                // La simulation est active, tout va bien
                _lockEnforcementCount++;
                _lockFailureCount = 0;
                
                // Notification UI seulement toutes les 60 secondes
                var timeSinceLastNotif = DateTime.Now - _lastLockNotification;
                if (timeSinceLastNotif.TotalSeconds >= 60)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        AddLog($"✅ Position maintenue ({_lockEnforcementCount} vérifications)");
                        StatusText = "🔒 Verrouillage actif";
                        OnPropertyChanged(nameof(LockStatusText));
                    });
                    
                    _lastLockNotification = DateTime.Now;
                }
            }
        }
        catch (Exception ex)
        {
            _lockFailureCount++;
            
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_lockFailureCount >= 3)
                {
                    AddLog($"❌ Verrouillage désactivé: {ex.Message}");
                    IsPositionLocked = false;
                }
                else
                {
                    AddLog($"⚠️ Erreur verrouillage ({_lockFailureCount}/3): {ex.Message}");
                }
            });
        }
    }
    
    public async Task SetPositionAndLock(double latitude, double longitude, bool shouldLock)
    {
        // Met à jour les coordonnées
        Latitude = latitude;
        Longitude = longitude;
        
        // Applique la position
        var success = await _deviceService.SetLocationAsync(latitude, longitude, silent: false, udid: _selectedDeviceUdid);
        
        if (success)
        {
            AddLog($"📍 Position définie: {latitude:F6}, {longitude:F6}");
            AddToHistory(latitude, longitude, "Position manuelle", "Depuis la carte");
            
            // Toujours verrouiller la position
            if (!_isPositionLocked)
                IsPositionLocked = true;
            else
                LockCurrentPosition();
        }
        else
        {
            AddLog("❌ Erreur lors de la définition de la position");
        }
    }
    
    private void SetConnectionMode(string mode)
    {
        if (mode == "usb")
        {
            IsUsbMode = true;
            AddLog("📌 Mode USB activé - Connexion par câble");
            StatusText = "Mode USB - Branchez votre appareil";
        }
        else if (mode == "wifi")
        {
            IsUsbMode = false;
            AddLog("📶 Mode WiFi activé - Connexion réseau");
            StatusText = "Mode WiFi - Démarrez le tunnel";
        }
        
        // Actualise la liste des appareils avec le nouveau mode
        Task.Run(async () => await RefreshDevicesAsync());
    }
}


