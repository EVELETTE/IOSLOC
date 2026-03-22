using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Active routes (simulations in progress)
var activeRoutes = new ConcurrentDictionary<string, RouteSimulation>();

// Serve static files from wwwroot
app.UseStaticFiles();

// API Endpoints
app.MapGet("/api/devices", () =>
{
    var devices = LocationService.ListConnectedDevices();
    var deviceInfos = devices.Select(udid => new
    {
        udid,
        name = LocationService.GetDeviceName(udid),
        iosVersion = LocationService.GetiOSVersion(udid)
    }).ToList();
    return Results.Json(deviceInfos);
});

// Check tunnel status
app.MapGet("/api/tunnel/status", () =>
{
    var result = LocationService.CheckTunnelStatus();
    return Results.Json(new { 
        active = result.Active, 
        message = result.Message,
        deviceConnected = result.DeviceConnected 
    });
});

app.MapPost("/api/location", async (HttpContext context) =>
{
    var body = await JsonSerializer.DeserializeAsync<LocationRequest>(context.Request.Body);
    if (body == null)
        return Results.BadRequest(new { error = "Invalid request body" });

    var devices = LocationService.ListConnectedDevices();
    if (devices.Count == 0)
        return Results.BadRequest(new { error = "No iOS device connected" });

    var udid = string.IsNullOrEmpty(body.Udid) ? devices[0] : body.Udid;
    var result = LocationService.SetLocation(udid, body.Latitude, body.Longitude);
    
    return result.Success 
        ? Results.Ok(new { message = "Location updated successfully", latitude = body.Latitude, longitude = body.Longitude })
        : Results.BadRequest(new { error = result.Error });
});

app.MapPost("/api/reset", async (HttpContext context) =>
{
    var body = await JsonSerializer.DeserializeAsync<ResetRequest>(context.Request.Body);
    var devices = LocationService.ListConnectedDevices();
    if (devices.Count == 0)
        return Results.BadRequest(new { error = "No iOS device connected" });

    var udid = string.IsNullOrEmpty(body?.Udid) ? devices[0] : body.Udid;
    var result = LocationService.ResetLocation(udid);
    
    return result.Success 
        ? Results.Ok(new { message = "Location reset successfully" })
        : Results.BadRequest(new { error = result.Error });
});

// Route simulation endpoints
app.MapPost("/api/route/start", async (HttpContext context) =>
{
    var body = await JsonSerializer.DeserializeAsync<RouteRequest>(context.Request.Body);
    if (body == null || body.Waypoints == null || body.Waypoints.Count < 2)
        return Results.BadRequest(new { error = "At least 2 coordinates required" });

    var devices = LocationService.ListConnectedDevices();
    if (devices.Count == 0)
        return Results.BadRequest(new { error = "No iOS device connected" });

    var udid = string.IsNullOrEmpty(body.Udid) ? devices[0] : body.Udid;
    
    // Stop any existing simulation for this device
    if (activeRoutes.TryRemove(udid, out var existingRoute))
    {
        existingRoute.Stop();
    }

    // Get route from OSRM
    var routeResult = await RouteService.GetRoute(body.Waypoints);
    if (!routeResult.Success)
        return Results.BadRequest(new { error = routeResult.Error });

    // Create and start simulation
    var simulation = new RouteSimulation(udid, routeResult.Points!, body.SpeedMultiplier);
    activeRoutes[udid] = simulation;
    simulation.Start();

    return Results.Ok(new { 
        message = "Route simulation started",
        totalPoints = routeResult.Points!.Count,
        estimatedDuration = routeResult.Duration,
        distance = routeResult.Distance,
        routeId = udid
    });
});

app.MapPost("/api/route/stop", async (HttpContext context) =>
{
    var body = await JsonSerializer.DeserializeAsync<ResetRequest>(context.Request.Body);
    var devices = LocationService.ListConnectedDevices();
    if (devices.Count == 0)
        return Results.BadRequest(new { error = "No iOS device connected" });

    var udid = string.IsNullOrEmpty(body?.Udid) ? devices[0] : body.Udid;
    
    if (activeRoutes.TryRemove(udid, out var route))
    {
        route.Stop();
        return Results.Ok(new { message = "Route simulation stopped" });
    }
    
    return Results.Ok(new { message = "No active route simulation" });
});

app.MapGet("/api/route/status/{udid}", (string udid) =>
{
    if (activeRoutes.TryGetValue(udid, out var route))
    {
        return Results.Ok(new {
            active = true,
            progress = route.Progress,
            currentPoint = route.CurrentPointIndex,
            totalPoints = route.TotalPoints,
            currentLocation = route.CurrentLocation,
            isPaused = route.IsPaused,
            status = route.Status
        });
    }
    return Results.Ok(new { active = false });
});

app.MapPost("/api/route/pause", async (HttpContext context) =>
{
    var body = await JsonSerializer.DeserializeAsync<ResetRequest>(context.Request.Body);
    var devices = LocationService.ListConnectedDevices();
    var udid = string.IsNullOrEmpty(body?.Udid) ? (devices.Count > 0 ? devices[0] : "") : body.Udid;
    
    if (activeRoutes.TryGetValue(udid, out var route))
    {
        route.TogglePause();
        return Results.Ok(new { message = route.IsPaused ? "Paused" : "Resumed", isPaused = route.IsPaused });
    }
    return Results.BadRequest(new { error = "No active route" });
});

// Serve index.html for root
app.MapGet("/", () => Results.Redirect("/index.html"));

Console.WriteLine("🌍 iOS Location Simulator");
Console.WriteLine("📱 Open http://localhost:5000 in your browser");
Console.WriteLine("Press Ctrl+C to stop");

app.Run("http://localhost:5000");

// Request models
record LocationRequest(double Latitude, double Longitude, string? Udid);
record ResetRequest(string? Udid);
record RouteRequest(List<LatLng> Waypoints, string? Udid, double SpeedMultiplier = 1.0);
record LatLng(double Lat, double Lng);

// Route Service - Get route from OSRM
static class RouteService
{
    private static readonly HttpClient _client = new HttpClient();

    public static async Task<(bool Success, List<RoutePoint>? Points, string? Error, double Distance, double Duration)> GetRoute(List<LatLng> waypoints)
    {
        try
        {
            // Build OSRM URL
            var coords = string.Join(";", waypoints.Select(w => $"{w.Lng.ToString(CultureInfo.InvariantCulture)},{w.Lat.ToString(CultureInfo.InvariantCulture)}"));
            var url = $"https://router.project-osrm.org/route/v1/driving/{coords}?overview=full&geometries=geojson&steps=true&annotations=true";

            var response = await _client.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();
            
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.GetProperty("code").GetString() != "Ok")
            {
                return (false, null, "Route not found", 0, 0);
            }

            var route = root.GetProperty("routes")[0];
            var geometry = route.GetProperty("geometry").GetProperty("coordinates");
            var legs = route.GetProperty("legs");
            var distance = route.GetProperty("distance").GetDouble();
            var duration = route.GetProperty("duration").GetDouble();

            var points = new List<RoutePoint>();
            var annotations = new List<(double speed, double duration)>();

            // Extract speed annotations from legs
            foreach (var leg in legs.EnumerateArray())
            {
                if (leg.TryGetProperty("annotation", out var annotation))
                {
                    var speeds = annotation.GetProperty("speed").EnumerateArray().ToList();
                    var durations = annotation.GetProperty("duration").EnumerateArray().ToList();
                    
                    for (int i = 0; i < speeds.Count; i++)
                    {
                        annotations.Add((speeds[i].GetDouble(), durations[i].GetDouble()));
                    }
                }
            }

            // Extract intersection info for traffic lights and turns
            var intersections = new List<IntersectionInfo>();
            foreach (var leg in legs.EnumerateArray())
            {
                foreach (var step in leg.GetProperty("steps").EnumerateArray())
                {
                    foreach (var intersection in step.GetProperty("intersections").EnumerateArray())
                    {
                        var loc = intersection.GetProperty("location");
                        var info = new IntersectionInfo
                        {
                            Lng = loc[0].GetDouble(),
                            Lat = loc[1].GetDouble(),
                            HasTrafficLight = false // OSRM doesn't provide this, we'll simulate randomly
                        };
                        
                        // Check for turns
                        if (intersection.TryGetProperty("bearings", out var bearings))
                        {
                            var bearingList = bearings.EnumerateArray().Select(b => b.GetInt32()).ToList();
                            info.IsTurn = bearingList.Count > 2; // Multiple exits = intersection
                        }
                        
                        intersections.Add(info);
                    }
                }
            }

            // Parse geometry points
            int annotationIndex = 0;
            foreach (var coord in geometry.EnumerateArray())
            {
                var lng = coord[0].GetDouble();
                var lat = coord[1].GetDouble();
                
                // Get speed limit (in m/s, convert to km/h)
                double speedLimit = 50; // Default 50 km/h
                if (annotationIndex < annotations.Count && annotations[annotationIndex].speed > 0)
                {
                    speedLimit = annotations[annotationIndex].speed * 3.6; // m/s to km/h
                }

                // Check if near intersection
                var nearIntersection = intersections.Any(i => 
                    Math.Abs(i.Lat - lat) < 0.0002 && Math.Abs(i.Lng - lng) < 0.0002);

                points.Add(new RoutePoint
                {
                    Lat = lat,
                    Lng = lng,
                    SpeedLimit = Math.Min(speedLimit, 130), // Cap at 130 km/h
                    IsIntersection = nearIntersection,
                    HasTrafficLight = nearIntersection && Random.Shared.NextDouble() < 0.3 // 30% chance of traffic light
                });

                if (annotationIndex < annotations.Count - 1) annotationIndex++;
            }

            // Interpolate points for smoother simulation (every ~5 meters)
            var interpolatedPoints = InterpolateRoute(points);

            return (true, interpolatedPoints, null, distance, duration);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message, 0, 0);
        }
    }

    private static List<RoutePoint> InterpolateRoute(List<RoutePoint> points)
    {
        var result = new List<RoutePoint>();
        const double intervalMeters = 5; // Update every 5 meters

        for (int i = 0; i < points.Count - 1; i++)
        {
            var p1 = points[i];
            var p2 = points[i + 1];

            var distance = Haversine(p1.Lat, p1.Lng, p2.Lat, p2.Lng);
            var numSegments = Math.Max(1, (int)(distance / intervalMeters));

            for (int j = 0; j < numSegments; j++)
            {
                var t = (double)j / numSegments;
                result.Add(new RoutePoint
                {
                    Lat = p1.Lat + t * (p2.Lat - p1.Lat),
                    Lng = p1.Lng + t * (p2.Lng - p1.Lng),
                    SpeedLimit = p1.SpeedLimit,
                    IsIntersection = j == 0 && p1.IsIntersection,
                    HasTrafficLight = j == 0 && p1.HasTrafficLight
                });
            }
        }

        // Add last point
        if (points.Count > 0)
            result.Add(points[^1]);

        return result;
    }

    private static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000; // Earth radius in meters
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLon = (lon2 - lon1) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}

class IntersectionInfo
{
    public double Lat { get; set; }
    public double Lng { get; set; }
    public bool HasTrafficLight { get; set; }
    public bool IsTurn { get; set; }
}

class RoutePoint
{
    public double Lat { get; set; }
    public double Lng { get; set; }
    public double SpeedLimit { get; set; } = 50; // km/h
    public bool IsIntersection { get; set; }
    public bool HasTrafficLight { get; set; }
}

// Route Simulation - Realistic movement
class RouteSimulation
{
    private readonly string _udid;
    private readonly List<RoutePoint> _points;
    private readonly double _speedMultiplier;
    private CancellationTokenSource _cts;
    private Task? _task;
    
    public int CurrentPointIndex { get; private set; }
    public int TotalPoints => _points.Count;
    public double Progress => TotalPoints > 0 ? (double)CurrentPointIndex / TotalPoints * 100 : 0;
    public (double Lat, double Lng)? CurrentLocation { get; private set; }
    public bool IsPaused { get; private set; }
    public string Status { get; private set; } = "Starting...";

    public RouteSimulation(string udid, List<RoutePoint> points, double speedMultiplier = 1.0)
    {
        _udid = udid;
        _points = points;
        _speedMultiplier = Math.Max(0.1, Math.Min(10, speedMultiplier)); // Clamp 0.1-10x
        _cts = new CancellationTokenSource();
    }

    public void Start()
    {
        _task = Task.Run(RunSimulation);
    }

    public void Stop()
    {
        _cts.Cancel();
    }

    public void TogglePause()
    {
        IsPaused = !IsPaused;
    }

    private async Task RunSimulation()
    {
        var random = new Random();
        double currentSpeed = 0; // km/h
        const double acceleration = 3.5; // m/s² (realistic car acceleration)
        const double deceleration = 4.0; // m/s² (comfortable braking)

        try
        {
            for (int i = 0; i < _points.Count && !_cts.Token.IsCancellationRequested; i++)
            {
                while (IsPaused && !_cts.Token.IsCancellationRequested)
                {
                    Status = "⏸️ Paused";
                    await Task.Delay(100);
                }

                var point = _points[i];
                CurrentPointIndex = i;
                CurrentLocation = (point.Lat, point.Lng);

                // Calculate target speed based on conditions
                double targetSpeed = point.SpeedLimit;

                // Look ahead for intersections/turns to slow down
                int lookAhead = Math.Min(20, _points.Count - i - 1);
                for (int j = 1; j <= lookAhead; j++)
                {
                    var futurePoint = _points[i + j];
                    if (futurePoint.IsIntersection || futurePoint.HasTrafficLight)
                    {
                        // Start slowing down
                        double distanceToIntersection = j * 5; // ~5m per point
                        double requiredSpeed = Math.Sqrt(2 * deceleration * distanceToIntersection);
                        targetSpeed = Math.Min(targetSpeed, requiredSpeed * 3.6); // Convert to km/h
                        break;
                    }
                }

                // Traffic light - may need to stop
                if (point.HasTrafficLight && random.NextDouble() < 0.4) // 40% chance red light
                {
                    Status = "🚦 Red light - waiting...";
                    targetSpeed = 0;
                    
                    // Wait at red light (3-15 seconds)
                    var waitTime = (int)(random.Next(3000, 15000) / _speedMultiplier);
                    await Task.Delay(waitTime, _cts.Token);
                    
                    Status = "🚦 Green light - accelerating";
                }
                
                // Intersection without traffic light - slight slowdown
                else if (point.IsIntersection)
                {
                    Status = "↪️ Intersection - slowing down";
                    targetSpeed = Math.Min(targetSpeed, 30 + random.Next(-5, 10));
                }
                else
                {
                    Status = $"🚗 Driving at {currentSpeed:F0} km/h";
                }

                // Add random speed variation (±5%)
                targetSpeed *= (1 + (random.NextDouble() - 0.5) * 0.1);

                // Smoothly adjust speed
                if (currentSpeed < targetSpeed)
                {
                    currentSpeed = Math.Min(targetSpeed, currentSpeed + acceleration * 3.6 * 0.1); // Accelerate
                }
                else if (currentSpeed > targetSpeed)
                {
                    currentSpeed = Math.Max(targetSpeed, currentSpeed - deceleration * 3.6 * 0.1); // Decelerate
                }

                // Minimum speed when moving
                if (currentSpeed < 5 && targetSpeed > 0) currentSpeed = 5;

                // Set location on device
                LocationService.SetLocation(_udid, point.Lat, point.Lng);

                // Calculate delay based on speed (5m segments)
                double delayMs = 100; // Default
                if (currentSpeed > 0)
                {
                    double speedMs = currentSpeed * 1000 / 3600; // km/h to m/s
                    delayMs = (5.0 / speedMs) * 1000; // Time to travel 5m
                }
                delayMs /= _speedMultiplier;
                delayMs = Math.Max(20, Math.Min(2000, delayMs)); // Clamp 20ms-2s

                await Task.Delay((int)delayMs, _cts.Token);
            }

            Status = "✅ Route completed!";
        }
        catch (OperationCanceledException)
        {
            Status = "⏹️ Stopped";
        }
        catch (Exception ex)
        {
            Status = $"❌ Error: {ex.Message}";
        }
    }
}

// Location Service - Uses pymobiledevice3 for iOS 17+ support
static class LocationService
{
    // Path to pymobiledevice3 in the virtual environment
    private static readonly string PymobiledevicePath = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", ".venv", "bin", "pymobiledevice3");
    
    public static (bool Active, string Message, bool DeviceConnected) CheckTunnelStatus()
    {
        try
        {
            // First check if device is connected
            var devices = ListConnectedDevices();
            if (devices.Count == 0)
            {
                return (false, "Aucun appareil connecté", false);
            }

            // Try to list developer services - this will fail if tunnel is not active
            var pymobiledevice = "/Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3";
            var startInfo = new ProcessStartInfo
            {
                FileName = pymobiledevice,
                Arguments = "developer dvt simulate-location clear",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                process.WaitForExit(5000); // 5 second timeout
                var error = process.StandardError.ReadToEnd();
                
                if (process.ExitCode == 0)
                {
                    return (true, "Tunnel actif et fonctionnel", true);
                }
                else if (error.Contains("Tunneld") || error.Contains("tunnel") || error.Contains("connect"))
                {
                    return (false, "Service tunnel non détecté - lancez 'sudo pymobiledevice3 remote tunneld'", true);
                }
                else
                {
                    return (false, error.Length > 100 ? error.Substring(0, 100) : error, true);
                }
            }
            return (false, "Impossible de vérifier le tunnel", true);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"CheckTunnelStatus exception: {ex.Message}");
            return (false, ex.Message, false);
        }
    }
    
    public static List<string> ListConnectedDevices()
    {
        var deviceUdids = new List<string>();
        try
        {
            // First try idevice_id for basic device listing
            var startInfo = new ProcessStartInfo
            {
                FileName = "idevice_id",
                Arguments = "-l",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                var result = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (!string.IsNullOrWhiteSpace(result))
                {
                    var devices = result.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    deviceUdids.AddRange(devices);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error listing devices: {ex.Message}");
        }
        return deviceUdids;
    }

    public static string GetDeviceName(string udid)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "ideviceinfo",
                Arguments = $"--udid {udid} -k DeviceName",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                var result = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return result;
            }
        }
        catch { }
        return "Unknown Device";
    }

    public static string GetiOSVersion(string udid)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "ideviceinfo",
                Arguments = $"--udid {udid} -k ProductVersion",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                var result = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return result;
            }
        }
        catch { }
        return "Unknown";
    }

    public static (bool Success, string? Error) SetLocation(string udid, double latitude, double longitude)
    {
        // Use pymobiledevice3 for iOS 17+ support
        try
        {
            var pymobiledevice = "/Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3";
            var args = $"developer dvt simulate-location set -- {latitude.ToString(CultureInfo.InvariantCulture)} {longitude.ToString(CultureInfo.InvariantCulture)}";
            
            var startInfo = new ProcessStartInfo
            {
                FileName = pymobiledevice,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                var output = process.StandardOutput.ReadToEnd();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                // pymobiledevice3 may output to stderr even on success
                if (process.ExitCode != 0)
                {
                    Console.WriteLine($"SetLocation error: {error}");
                    return (false, string.IsNullOrEmpty(error) ? "Location update failed" : error);
                }
                return (true, null);
            }
            return (false, "Failed to start pymobiledevice3");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SetLocation exception: {ex.Message}");
            return (false, ex.Message);
        }
    }

    public static (bool Success, string? Error) ResetLocation(string udid)
    {
        // Use pymobiledevice3 for iOS 17+ support
        try
        {
            var pymobiledevice = "/Users/dylan/Desktop/IOSLocationSimulator/.venv/bin/pymobiledevice3";
            var args = "developer dvt simulate-location clear";
            
            var startInfo = new ProcessStartInfo
            {
                FileName = pymobiledevice,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process != null)
            {
                var output = process.StandardOutput.ReadToEnd();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    Console.WriteLine($"ResetLocation error: {error}");
                    return (false, string.IsNullOrEmpty(error) ? "Location reset failed" : error);
                }
                return (true, null);
            }
            return (false, "Failed to start pymobiledevice3");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ResetLocation exception: {ex.Message}");
            return (false, ex.Message);
        }
    }
}
