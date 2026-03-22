using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using AvColor = Avalonia.Media.Color;
using MS = Mapsui.Styles;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Tiling;
using Mapsui.UI.Avalonia;
using NetTopologySuite.Geometries;
using System;
using System.Collections.Generic;
using System.Linq;
using iOSLocationSimulatorMac.ViewModels;
using iOSLocationSimulatorMac.Services;

namespace iOSLocationSimulatorMac;

public partial class MainWindow : Window
{
    private ILayer? _markerLayer;
    private ILayer? _routeLayer;
    private ILayer? _pointALayer;
    private ILayer? _pointBLayer;
    private MainWindowViewModel? _viewModel;
    private readonly RoutingService _routingService = new();
    
    private bool _isSelectingPointA = false;
    private bool _isSelectingPointB = false;
    private MPoint? _pointA = null;
    private MPoint? _pointB = null;
    
    private bool _initialLocationSet = false;
    
    // Pour le drag de la carte
    private bool _isDragging = false;
    private Avalonia.Point _lastDragPoint;
    private MPoint? _contextMenuPosition = null;
    
    public MainWindow()
    {
        InitializeComponent();
        
        // Force set the title after initialization to ensure it sticks
        Loaded += (s, e) => 
        {
            this.Title = "IOSLOC - evecorp.Agency";
            InitializeMap();
        };
    }
    
    private void InitializeMap()
    {
        _viewModel = DataContext as MainWindowViewModel;
        
        // Connecte les événements du ViewModel
        if (_viewModel != null)
        {
            _viewModel.SelectPointARequested += (s, e) => StartSelectingPointA();
            _viewModel.SelectPointBRequested += (s, e) => StartSelectingPointB();
            _viewModel.ClearRouteRequested += (s, e) => ClearRoute();
        }
        
        // Configure la carte avec OpenStreetMap
        MapControl.Map.Layers.Add(OpenStreetMap.CreateTileLayer());
        
        // Centre sur Paris par défaut
        var centerCoords = SphericalMercator.FromLonLat(2.3522, 48.8566);
        var centerPoint = new MPoint(centerCoords.x, centerCoords.y);
        MapControl.Map.Navigator.CenterOnAndZoomTo(centerPoint, 10);
        
        // Ajoute la couche de marqueurs
        _markerLayer = CreateMarkerLayer(2.3522, 48.8566);
        MapControl.Map.Layers.Add(_markerLayer);
        
        // Gère les clics sur la carte
        MapControl.PointerPressed += MapControl_PointerPressed;
        MapControl.PointerMoved += MapControl_PointerMoved;
        MapControl.PointerReleased += MapControl_PointerReleased;
        
        // Observe les changements de coordonnées du ViewModel
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(MainWindowViewModel.Latitude) || 
                    e.PropertyName == nameof(MainWindowViewModel.Longitude))
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        UpdateMarker(_viewModel.Longitude, _viewModel.Latitude);
                        
                        // Recentre + zoom la carte lors du premier chargement de position
                        if (!_initialLocationSet)
                        {
                            _initialLocationSet = true;
                            CenterMapOn(_viewModel.Longitude, _viewModel.Latitude, 12);
                        }
                    });
                }
                
                // Recentre quand un appareil est connecté
                if (e.PropertyName == nameof(MainWindowViewModel.IsDeviceConnected) && _viewModel.IsDeviceConnected)
                {
                    _initialLocationSet = false;
                }
                
                // Theme switching
                if (e.PropertyName == nameof(MainWindowViewModel.IsDarkTheme))
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => ApplyTheme(_viewModel.IsDarkTheme));
                }
            };
        }
    }
    
    private async void MapControl_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var properties = e.GetCurrentPoint(MapControl).Properties;
        
        // Clic gauche : commence le drag
        if (properties.IsLeftButtonPressed)
        {
            _isDragging = true;
            _lastDragPoint = e.GetPosition(MapControl);
            e.Handled = true;
        }
        // Clic droit : affiche le menu contextuel
        else if (properties.IsRightButtonPressed)
        {
            var point = e.GetPosition(MapControl);
            var screenPos = new Mapsui.Manipulations.ScreenPosition(point.X, point.Y);
            var worldPos = MapControl.Map.Navigator.Viewport.ScreenToWorld(screenPos);
            
            if (worldPos != null)
            {
                _contextMenuPosition = worldPos;
                ShowContextMenu(e);
            }
            
            e.Handled = true;
        }
    }
    
    private void MapControl_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_isDragging)
        {
            var currentPoint = e.GetPosition(MapControl);
            var deltaX = currentPoint.X - _lastDragPoint.X;
            var deltaY = currentPoint.Y - _lastDragPoint.Y;
            
            // Convertit le delta en coordonnées monde
            var viewport = MapControl.Map.Navigator.Viewport;
            var resolution = viewport.Resolution;
            
            var worldDeltaX = -deltaX * resolution;
            var worldDeltaY = deltaY * resolution;
            
            // Déplace la carte
            var centerX = viewport.CenterX + worldDeltaX;
            var centerY = viewport.CenterY + worldDeltaY;
            MapControl.Map.Navigator.CenterOn(centerX, centerY);
            
            _lastDragPoint = currentPoint;
            
            e.Handled = true;
        }
    }
    
    private void MapControl_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            e.Handled = true;
        }
    }
    
    private void ShowContextMenu(PointerPressedEventArgs e)
    {
        if (_contextMenuPosition == null)
            return;
        
        var lonLat = SphericalMercator.ToLonLat(_contextMenuPosition.X, _contextMenuPosition.Y);
        
        var menu = new ContextMenu();
        
        // Option 1: Définir comme position actuelle
        var setCurrentItem = new MenuItem
        {
            Header = "📍 Définir comme position actuelle",
            Icon = new TextBlock { Text = "📍" }
        };
        setCurrentItem.Click += (s, args) =>
        {
            if (_viewModel != null)
            {
                _viewModel.Latitude = Math.Round(lonLat.lat, 6);
                _viewModel.Longitude = Math.Round(lonLat.lon, 6);
            }
            UpdateMarker(lonLat.lon, lonLat.lat);
        };
        menu.Items.Add(setCurrentItem);
        
        menu.Items.Add(new Separator());
        
        // Option 2: Définir comme Point A
        var setPointAItem = new MenuItem
        {
            Header = "🟢 Définir comme Point A (départ)",
            Icon = new TextBlock { Text = "🟢" }
        };
        setPointAItem.Click += async (s, args) =>
        {
            _pointA = _contextMenuPosition;
            
            if (_viewModel != null)
            {
                _viewModel.Latitude = Math.Round(lonLat.lat, 6);
                _viewModel.Longitude = Math.Round(lonLat.lon, 6);
            }
            
            UpdatePointAMarker(_contextMenuPosition!);
            
            if (_pointB != null)
            {
                await CalculateAndDisplayRoute();
            }
        };
        menu.Items.Add(setPointAItem);
        
        // Option 3: Définir comme Point B
        var setPointBItem = new MenuItem
        {
            Header = "🔴 Définir comme Point B (arrivée)",
            Icon = new TextBlock { Text = "🔴" }
        };
        setPointBItem.Click += async (s, args) =>
        {
            _pointB = _contextMenuPosition;
            
            if (_viewModel != null)
            {
                _viewModel.DestinationLatitude = Math.Round(lonLat.lat, 6);
                _viewModel.DestinationLongitude = Math.Round(lonLat.lon, 6);
            }
            
            UpdatePointBMarker(_contextMenuPosition!);
            
            if (_pointA != null)
            {
                await CalculateAndDisplayRoute();
            }
        };
        menu.Items.Add(setPointBItem);
        
        menu.Items.Add(new Separator());
        
        // Option 4: Copier les coordonnées
        var copyItem = new MenuItem
        {
            Header = "📋 Copier les coordonnées",
            Icon = new TextBlock { Text = "📋" }
        };
        copyItem.Click += async (s, args) =>
        {
            var coords = $"{lonLat.lat:F6}, {lonLat.lon:F6}";
            if (Clipboard != null)
            {
                await Clipboard.SetTextAsync(coords);
            }
        };
        menu.Items.Add(copyItem);
        
        // Affiche le menu à la position du clic
        menu.Open(MapControl);
    }
    
    private void UpdateMarker(double lon, double lat)
    {
        if (_markerLayer != null)
        {
            MapControl.Map.Layers.Remove(_markerLayer);
        }
        
        _markerLayer = CreateMarkerLayer(lon, lat);
        MapControl.Map.Layers.Add(_markerLayer);
        
        // Centre la carte sur le nouveau point
        var coords = SphericalMercator.FromLonLat(lon, lat);
        var point = new MPoint(coords.x, coords.y);
        MapControl.Map.Navigator.CenterOn(point);
        
        MapControl.Map.Refresh();
    }
    
    private void CenterMapOn(double lon, double lat, double zoomLevel = 12)
    {
        var coords = SphericalMercator.FromLonLat(lon, lat);
        var point = new MPoint(coords.x, coords.y);
        MapControl.Map.Navigator.CenterOnAndZoomTo(point, zoomLevel);
        MapControl.Map.Refresh();
    }
    
    private static ILayer CreateMarkerLayer(double lon, double lat)
    {
        var coords = SphericalMercator.FromLonLat(lon, lat);
        var point = new MPoint(coords.x, coords.y);
        
        var features = new[] { new PointFeature(point) };
        
        var layer = new MemoryLayer
        {
            Name = "Marker",
            Features = features,
            Style = new MS.SymbolStyle
            {
                SymbolScale = 0.8,
                Fill = new MS.Brush(MS.Color.FromString("#e94560")),
                Outline = new MS.Pen(MS.Color.White, 2)
            }
        };
        
        return layer;
    }
    
    // Méthodes pour gérer les points A et B
    public void StartSelectingPointA()
    {
        _isSelectingPointA = true;
        _isSelectingPointB = false;
    }
    
    public void StartSelectingPointB()
    {
        _isSelectingPointB = true;
        _isSelectingPointA = false;
    }
    
    private void UpdatePointAMarker(MPoint worldPos)
    {
        if (_pointALayer != null)
        {
            MapControl.Map.Layers.Remove(_pointALayer);
        }
        
        var features = new[] { new PointFeature(worldPos) };
        
        _pointALayer = new MemoryLayer
        {
            Name = "PointA",
            Features = features,
            Style = new MS.SymbolStyle
            {
                SymbolScale = 1.0,
                Fill = new MS.Brush(MS.Color.FromString("#00ff00")), // Vert
                Outline = new MS.Pen(MS.Color.White, 3)
            }
        };
        
        MapControl.Map.Layers.Add(_pointALayer);
        MapControl.Map.Refresh();
    }
    
    private void UpdatePointBMarker(MPoint worldPos)
    {
        if (_pointBLayer != null)
        {
            MapControl.Map.Layers.Remove(_pointBLayer);
        }
        
        var features = new[] { new PointFeature(worldPos) };
        
        _pointBLayer = new MemoryLayer
        {
            Name = "PointB",
            Features = features,
            Style = new MS.SymbolStyle
            {
                SymbolScale = 1.0,
                Fill = new MS.Brush(MS.Color.FromString("#ff0000")), // Rouge
                Outline = new MS.Pen(MS.Color.White, 3)
            }
        };
        
        MapControl.Map.Layers.Add(_pointBLayer);
        MapControl.Map.Refresh();
    }
    
    private async System.Threading.Tasks.Task CalculateAndDisplayRoute()
    {
        if (_pointA == null || _pointB == null || _viewModel == null)
            return;
        
        // Convertit les points en lat/lon
        var startLatLon = SphericalMercator.ToLonLat(_pointA.X, _pointA.Y);
        var endLatLon = SphericalMercator.ToLonLat(_pointB.X, _pointB.Y);
        
        // Calcule le trajet via l'API
        var route = await _routingService.CalculateRouteAsync(
            startLatLon.lat, startLatLon.lon,
            endLatLon.lat, endLatLon.lon,
            _viewModel.SelectedTransportMode
        );
        
        if (route != null && route.Points.Count > 0)
        {
            // Affiche le trajet sur la carte
            DisplayRoute(route);
            
            // Met à jour les infos dans le ViewModel
            _viewModel.TotalDistance = FormatDistance(route.DistanceMeters);
            _viewModel.EstimatedTime = FormatDuration(route.DurationSeconds);
        }
    }
    
    private void DisplayRoute(RouteResult route)
    {
        // Supprime l'ancien trajet
        if (_routeLayer != null)
        {
            MapControl.Map.Layers.Remove(_routeLayer);
        }
        
        if (route.Points.Count < 2)
            return;
        
        // Convertit les points en coordonnées Mapsui
        var coordinates = route.Points
            .Select(p =>
            {
                var coords = SphericalMercator.FromLonLat(p.Longitude, p.Latitude);
                return new Coordinate(coords.x, coords.y);
            })
            .ToArray();
        
        // Crée une LineString
        var lineString = new LineString(coordinates);
        var feature = new GeometryFeature { Geometry = lineString };
        
        // Style de la ligne selon le mode de transport
        var color = _viewModel?.SelectedTransportMode switch
        {
            0 => "#4CAF50", // Vert pour à pied
            1 => "#2196F3", // Bleu pour transport
            2 => "#FF9800", // Orange pour voiture
            _ => "#2196F3"
        };
        
        _routeLayer = new MemoryLayer
        {
            Name = "Route",
            Features = new[] { feature },
            Style = new MS.VectorStyle
            {
                Line = new MS.Pen(MS.Color.FromString(color), 4)
                {
                    PenStrokeCap = MS.PenStrokeCap.Round
                }
            }
        };
        
        MapControl.Map.Layers.Add(_routeLayer);
        
        // Ajuste la vue pour voir tout le trajet
        var envelope = lineString.EnvelopeInternal;
        MapControl.Map.Navigator.ZoomToBox(
            new MRect(envelope.MinX, envelope.MinY, envelope.MaxX, envelope.MaxY),
            MBoxFit.Fit
        );
        
        MapControl.Map.Refresh();
    }
    
    public void ClearRoute()
    {
        if (_routeLayer != null)
        {
            MapControl.Map.Layers.Remove(_routeLayer);
            _routeLayer = null;
        }
        
        if (_pointALayer != null)
        {
            MapControl.Map.Layers.Remove(_pointALayer);
            _pointALayer = null;
        }
        
        if (_pointBLayer != null)
        {
            MapControl.Map.Layers.Remove(_pointBLayer);
            _pointBLayer = null;
        }
        
        _pointA = null;
        _pointB = null;
        
        MapControl.Map.Refresh();
    }
    
    private string FormatDistance(double meters)
    {
        if (meters < 1000)
            return $"{Math.Round(meters, 0)} m";
        else
            return $"{Math.Round(meters / 1000, 1)} km";
    }
    
    private string FormatDuration(double seconds)
    {
        if (seconds < 60)
            return $"{Math.Round(seconds, 0)} sec";
        else if (seconds < 3600)
            return $"{Math.Round(seconds / 60, 0)} min";
        else
        {
            var hours = Math.Floor(seconds / 3600);
            var minutes = Math.Round((seconds % 3600) / 60, 0);
            return $"{hours}h{minutes:00}";
        }
    }
    
    private void DonationButton_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            // Ouvre le lien de donation dans le navigateur par défaut
            var donationUrl = "https://evecorp.agency/donation";
            
            var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "open",
                    Arguments = donationUrl,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
        }
        catch
        {
            // Ignore silencieusement les erreurs
        }
    }
    
    private void ThemeToggle_Tapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.IsDarkTheme = !_viewModel.IsDarkTheme;
            _viewModel.StatusText = _viewModel.IsDarkTheme ? "Thème sombre" : "Thème clair";
        }
    }
    
    private void ApplyTheme(bool isDark)
    {
        // 1. Switch Avalonia FluentTheme variant
        if (Avalonia.Application.Current != null)
        {
            Avalonia.Application.Current.RequestedThemeVariant = isDark 
                ? ThemeVariant.Dark 
                : ThemeVariant.Light;
        }
        
        // 2. Toggle Window CSS class
        if (isDark)
            Classes.Remove("light");
        else
            Classes.Add("light");
        
        // 3. Update background panel
        if (this.FindControl<Panel>("BackgroundPanel") is Panel bgPanel)
        {
            bgPanel.Background = new SolidColorBrush(
                AvColor.Parse(isDark ? "#0A0A0A" : "#F0F0F0"));
        }
        
        // 4. Update sidebar acrylic
        if (this.FindControl<ExperimentalAcrylicBorder>("SidebarAcrylic") is ExperimentalAcrylicBorder sidebar)
        {
            sidebar.Material = new ExperimentalAcrylicMaterial
            {
                BackgroundSource = AcrylicBackgroundSource.Digger,
                TintColor = AvColor.Parse(isDark ? "#0A0C14" : "#F8F8FC"),
                TintOpacity = isDark ? 0.78 : 0.85,
                MaterialOpacity = isDark ? 0.92 : 0.95
            };
        }
        
        // 5. Update sidebar inner border
        if (this.FindControl<Border>("SidebarInnerBorder") is Border sidebarBorder)
        {
            sidebarBorder.BorderBrush = new SolidColorBrush(
                AvColor.Parse(isDark ? "#30FFFFFF" : "#22000000"));
        }
        
        // 6. Update coordinate pill
        if (this.FindControl<ExperimentalAcrylicBorder>("CoordPillAcrylic") is ExperimentalAcrylicBorder coordPill)
        {
            coordPill.Material = new ExperimentalAcrylicMaterial
            {
                BackgroundSource = AcrylicBackgroundSource.Digger,
                TintColor = AvColor.Parse(isDark ? "#0A0C14" : "#F8F8FC"),
                TintOpacity = isDark ? 0.75 : 0.82,
                MaterialOpacity = isDark ? 0.88 : 0.92
            };
        }
        
        if (this.FindControl<Border>("CoordPillBorder") is Border coordBorder)
        {
            coordBorder.BorderBrush = new SolidColorBrush(
                AvColor.Parse(isDark ? "#25FFFFFF" : "#18000000"));
        }
        
        // 7. Update banner acrylic
        if (this.FindControl<ExperimentalAcrylicBorder>("BannerAcrylic") is ExperimentalAcrylicBorder banner)
        {
            banner.Material = new ExperimentalAcrylicMaterial
            {
                BackgroundSource = AcrylicBackgroundSource.Digger,
                TintColor = AvColor.Parse(isDark ? "#0A0E1A" : "#F0F2F8"),
                TintOpacity = isDark ? 0.82 : 0.88,
                MaterialOpacity = isDark ? 0.92 : 0.95
            };
        }
        
        if (this.FindControl<Border>("BannerBorder") is Border bannerBorder)
        {
            bannerBorder.BorderBrush = new SolidColorBrush(
                AvColor.Parse(isDark ? "#22FFFFFF" : "#18000000"));
        }
    }
}
