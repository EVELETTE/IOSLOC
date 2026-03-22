using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace iOSLocationSimulatorMac.Services;

public class RoutePoint
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class RouteResult
{
    public List<RoutePoint> Points { get; set; } = new();
    public double DistanceMeters { get; set; }
    public double DurationSeconds { get; set; }
    public string Summary { get; set; } = "";
}

public class RoutingService
{
    private static readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(30) };
    
    // API OSRM gratuite - pas de limite, open source
    private const string OSRM_BASE_URL = "https://router.project-osrm.org/route/v1";
    
    // Mapping mode transport vers profil OSRM
    private static readonly Dictionary<int, string> _transportProfiles = new()
    {
        { 0, "foot" },      // À pied
        { 1, "car" },       // Transport → voiture comme approximation
        { 2, "car" }        // Voiture
    };
    
    public async Task<RouteResult?> CalculateRouteAsync(
        double startLat, double startLon,
        double endLat, double endLon,
        int transportMode)
    {
        try
        {
            var profile = _transportProfiles.GetValueOrDefault(transportMode, "foot");
            
            // Format: /route/v1/{profile}/{lon1},{lat1};{lon2},{lat2}?overview=full&geometries=geojson
            var startLonStr = startLon.ToString("F6", CultureInfo.InvariantCulture);
            var startLatStr = startLat.ToString("F6", CultureInfo.InvariantCulture);
            var endLonStr = endLon.ToString("F6", CultureInfo.InvariantCulture);
            var endLatStr = endLat.ToString("F6", CultureInfo.InvariantCulture);
            
            var url = $"{OSRM_BASE_URL}/{profile}/{startLonStr},{startLatStr};{endLonStr},{endLatStr}?overview=full&geometries=geojson&steps=false";
            
            Console.WriteLine($"🗺️ Calcul itinéraire OSRM: {profile}");
            Console.WriteLine($"   De: {startLatStr},{startLonStr} → À: {endLatStr},{endLonStr}");
            
            var response = await _httpClient.GetAsync(url);
            
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"❌ Erreur API OSRM: {response.StatusCode}");
                return CreateFallbackRoute(startLat, startLon, endLat, endLon);
            }
            
            var responseJson = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<JsonElement>(responseJson);
            
            // Vérifie le code de réponse OSRM
            if (result.TryGetProperty("code", out var code) && code.GetString() != "Ok")
            {
                Console.WriteLine($"❌ OSRM code: {code.GetString()}");
                return CreateFallbackRoute(startLat, startLon, endLat, endLon);
            }
            
            if (!result.TryGetProperty("routes", out var routes) || routes.GetArrayLength() == 0)
            {
                Console.WriteLine("❌ Aucune route trouvée");
                return CreateFallbackRoute(startLat, startLon, endLat, endLon);
            }
            
            var route = routes[0];
            
            // Récupère la géométrie GeoJSON
            if (!route.TryGetProperty("geometry", out var geometry))
            {
                Console.WriteLine("❌ Pas de géométrie dans la réponse");
                return CreateFallbackRoute(startLat, startLon, endLat, endLon);
            }
            
            // Parse les coordonnées GeoJSON
            var coordinates = geometry.GetProperty("coordinates");
            var points = new List<RoutePoint>();
            
            foreach (var coord in coordinates.EnumerateArray())
            {
                var lon = coord[0].GetDouble();
                var lat = coord[1].GetDouble();
                points.Add(new RoutePoint { Latitude = lat, Longitude = lon });
            }
            
            var distance = route.GetProperty("distance").GetDouble();
            var duration = route.GetProperty("duration").GetDouble();
            
            Console.WriteLine($"✅ Route trouvée: {points.Count} waypoints, {FormatDistance(distance)}, {FormatDuration(duration)}");
            
            return new RouteResult
            {
                Points = points,
                DistanceMeters = distance,
                DurationSeconds = duration,
                Summary = $"{FormatDistance(distance)} en {FormatDuration(duration)}"
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Erreur calcul route: {ex.Message}");
            return CreateFallbackRoute(startLat, startLon, endLat, endLon);
        }
    }
    
    // Fallback: ligne droite si l'API ne répond pas
    private RouteResult CreateFallbackRoute(double startLat, double startLon, double endLat, double endLon)
    {
        var distance = CalculateDistance(startLat, startLon, endLat, endLon);
        
        return new RouteResult
        {
            Points = new List<RoutePoint>
            {
                new RoutePoint { Latitude = startLat, Longitude = startLon },
                new RoutePoint { Latitude = endLat, Longitude = endLon }
            },
            DistanceMeters = distance,
            DurationSeconds = distance / 1.4, // Estimation à pied
            Summary = $"{FormatDistance(distance)} (ligne droite)"
        };
    }
    
    private double CalculateDistance(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000; // Rayon de la Terre en mètres
        
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        
        return R * c;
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
}
