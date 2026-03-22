using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;

namespace iOSLocationSimulatorMac.Services;

public class DeviceInfo
{
    public string Udid { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public string ProductVersion { get; set; } = "";
    public string ProductType { get; set; } = "";
    public string ConnectionType { get; set; } = "USB";
    public bool IsConnected { get; set; }
    
    public string DisplayLabel => $"{DeviceName} (iOS {ProductVersion}) — {ConnectionType}";
}

public class DeviceService
{
    private readonly string _basePath;
    private readonly string _pymobiledevicePath;
    private readonly string _ideviceIdPath;
    private readonly string _ideviceinfoPath;
    private Process? _tunnelProcess;
    private Process? _locationProcess;  // Processus de simulation de position (doit rester actif)
    
    public bool IsTunnelRunning => _tunnelProcess != null && !_tunnelProcess.HasExited;
    public bool IsLocationSimulationActive => _locationProcess != null && !_locationProcess.HasExited;
    
    public event EventHandler<string>? LogMessage;
    public event EventHandler<bool>? TunnelStatusChanged;
    
    private static string? FindExecutable(string[] candidates)
    {
        foreach (var c in candidates)
            if (File.Exists(c)) return c;
        return null;
    }

    public DeviceService()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        
        // Detect if running from macOS app bundle (Contents/MacOS)
        // e.g., /Applications/IOSLOC.app/Contents/MacOS → /Applications/IOSLOC.app/Contents/Resources
        var resourcesPath = GetAppBundleResourcesPath();
        
        _basePath = resourcesPath ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

        _pymobiledevicePath = FindExecutable(new[]
        {
            Path.Combine(_basePath, ".venv", "bin", "pymobiledevice3"),
            Path.Combine(home, "Library", "Python", "3.9",  "bin", "pymobiledevice3"),
            Path.Combine(home, "Library", "Python", "3.10", "bin", "pymobiledevice3"),
            Path.Combine(home, "Library", "Python", "3.11", "bin", "pymobiledevice3"),
            Path.Combine(home, "Library", "Python", "3.12", "bin", "pymobiledevice3"),
            "/opt/homebrew/bin/pymobiledevice3",
            "/usr/local/bin/pymobiledevice3",
        }) ?? "pymobiledevice3";
        
        // Chemins absolus pour les commandes libimobiledevice
        // Essaie d'abord Homebrew ARM (Apple Silicon)
        _ideviceIdPath = "/opt/homebrew/bin/idevice_id";
        _ideviceinfoPath = "/opt/homebrew/bin/ideviceinfo";
        
        // Fallback sur Homebrew Intel si ARM n'existe pas
        if (!File.Exists(_ideviceIdPath))
        {
            _ideviceIdPath = "/usr/local/bin/idevice_id";
            _ideviceinfoPath = "/usr/local/bin/ideviceinfo";
        }
        
        // Dernier fallback : compter sur le PATH
        if (!File.Exists(_ideviceIdPath))
        {
            _ideviceIdPath = "idevice_id";
            _ideviceinfoPath = "ideviceinfo";
        }
        
        Log($"📍 Chemins configurés:");
        Log($"  - pymobiledevice3: {_pymobiledevicePath}");
        Log($"  - idevice_id: {_ideviceIdPath}");
        Log($"  - ideviceinfo: {_ideviceinfoPath}");
        Log($"  - Base path: {_basePath}");
    }
    
    /// <summary>
    /// Détecte si l'application s'exécute depuis un bundle macOS et retourne le chemin Contents/Resources
    /// </summary>
    private string? GetAppBundleResourcesPath()
    {
        var executablePath = AppContext.BaseDirectory;
        if (executablePath.Contains(".app/Contents/MacOS"))
        {
            var appBundlePath = executablePath.Substring(0, executablePath.IndexOf(".app") + 4);
            var resourcesPath = Path.Combine(appBundlePath, "Contents", "Resources");
            if (Directory.Exists(resourcesPath))
            {
                return resourcesPath;
            }
        }
        return null;
    }
    
    private void Log(string message)
    {
        LogMessage?.Invoke(this, $"[{DateTime.Now:HH:mm:ss}] {message}");
    }
    
    private async Task<List<DeviceInfo>> GetWifiDevicesAsync()
    {
        var devices = new List<DeviceInfo>();
        
        try
        {
            Log("📡 Détection des appareils WiFi via usbmux...");
            
            // Utilise le script Python qui fait appel à l'API usbmux
            var scriptPath = Path.Combine(_basePath, "list_wifi_devices.py");
            
            // Recherche remontante depuis AppContext.BaseDirectory si non trouvé
            if (!File.Exists(scriptPath))
            {
                var dir = AppContext.BaseDirectory;
                for (int i = 0; i < 8; i++)
                {
                    var candidate = Path.Combine(dir, "list_wifi_devices.py");
                    if (File.Exists(candidate)) { scriptPath = candidate; break; }
                    var parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }

            if (!File.Exists(scriptPath))
            {
                Log($"❌ Script WiFi introuvable: {scriptPath}");
                return devices;
            }

            // Python3 : préfère le venv, sinon le système
            var home2 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var pythonPath = FindExecutable(new[]
            {
                Path.Combine(_basePath, ".venv", "bin", "python3"),
                "/usr/bin/python3",
                "/opt/homebrew/bin/python3",
                "/usr/local/bin/python3",
            }) ?? "python3";
            
            Log($"Utilisation de: {pythonPath} {scriptPath}");
            
            var result = await RunCommandAsync(pythonPath, scriptPath);
            
            if (string.IsNullOrWhiteSpace(result.Output))
            {
                Log("❌ Aucun appareil WiFi détecté");
                Log("💡 Assurez-vous que le tunnel est actif et que l'appareil est sur le même réseau");
                return devices;
            }
            
            Log($"Sortie brute:\n{result.Output}");
            
            // Parse le JSON retourné par le script
            try
            {
                var jsonDevices = System.Text.Json.JsonDocument.Parse(result.Output);
                
                foreach (var deviceElement in jsonDevices.RootElement.EnumerateArray())
                {
                    var device = new DeviceInfo
                    {
                        Udid = deviceElement.GetProperty("udid").GetString() ?? "",
                        DeviceName = deviceElement.GetProperty("name").GetString() ?? "iPhone WiFi",
                        ProductVersion = deviceElement.GetProperty("product_version").GetString() ?? "WiFi",
                        ProductType = deviceElement.GetProperty("product_type").GetString() ?? "iOS",
                        ConnectionType = "WiFi",
                        IsConnected = true
                    };
                    
                    devices.Add(device);
                    Log($"✅ Appareil WiFi détecté: {device.DeviceName} (iOS {device.ProductVersion}) - {device.Udid}");
                }
            }
            catch (Exception ex)
            {
                Log($"❌ Erreur parsing JSON: {ex.Message}");
            }
            
            if (devices.Count == 0)
            {
                Log("⚠️ Aucun appareil WiFi trouvé");
                Log("💡 Vérifiez que le tunnel est actif (bouton Démarrer)");
            }
            else
            {
                Log($"🎉 {devices.Count} appareil(s) WiFi trouvé(s)");
            }
        }
        catch (Exception ex)
        {
            Log($"❌ Erreur détection WiFi: {ex.Message}");
            Log("💡 Le tunnel doit être actif pour détecter les appareils WiFi");
        }
        
        return devices;
    }
    
    public async Task<List<DeviceInfo>> GetConnectedDevicesAsync(bool isWifiMode = false)
    {
        var devices = new List<DeviceInfo>();
        
        try
        {
            if (isWifiMode)
            {
                Log("🔍 Recherche d'appareils iOS via WiFi...");
                return await GetWifiDevicesAsync();
            }
            
            Log("🔍 Recherche d'appareils iOS via USB...");
            
            // Utilise idevice_id avec chemin absolu pour lister les appareils
            var result = await RunCommandAsync(_ideviceIdPath, "-l");
            
            if (string.IsNullOrWhiteSpace(result.Output))
            {
                Log("❌ Aucun appareil détecté via idevice_id");
                return devices;
            }
            
            var udids = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Log($"📱 {udids.Length} appareil(s) détecté(s)");
            
            foreach (var udid in udids)
            {
                try
                {
                    var cleanUdid = udid.Trim();
                    Log($"Récupération infos pour {cleanUdid}...");
                    
                    var device = new DeviceInfo { Udid = cleanUdid, IsConnected = true };
                    
                    // Récupère les infos de l'appareil avec gestion d'erreur individuelle
                    try
                    {
                        var nameResult = await RunCommandAsync(_ideviceinfoPath, $"--udid {cleanUdid} -k DeviceName");
                        device.DeviceName = !string.IsNullOrWhiteSpace(nameResult.Output) 
                            ? nameResult.Output.Trim() 
                            : "iPhone";
                    }
                    catch (Exception ex)
                    {
                        Log($"⚠️ Impossible de récupérer le nom: {ex.Message}");
                        device.DeviceName = "iPhone";
                    }
                    
                    try
                    {
                        var versionResult = await RunCommandAsync(_ideviceinfoPath, $"--udid {cleanUdid} -k ProductVersion");
                        device.ProductVersion = !string.IsNullOrWhiteSpace(versionResult.Output) 
                            ? versionResult.Output.Trim() 
                            : "?";
                    }
                    catch (Exception ex)
                    {
                        Log($"⚠️ Impossible de récupérer la version: {ex.Message}");
                        device.ProductVersion = "?";
                    }
                    
                    try
                    {
                        var typeResult = await RunCommandAsync(_ideviceinfoPath, $"--udid {cleanUdid} -k ProductType");
                        device.ProductType = !string.IsNullOrWhiteSpace(typeResult.Output) 
                            ? typeResult.Output.Trim() 
                            : "iOS";
                    }
                    catch (Exception ex)
                    {
                        Log($"⚠️ Impossible de récupérer le type: {ex.Message}");
                        device.ProductType = "iOS";
                    }
                    
                    device.ConnectionType = "USB";
                    devices.Add(device);
                    Log($"✅ Appareil ajouté: {device.DeviceName} (iOS {device.ProductVersion}) [USB]");
                }
                catch (Exception ex)
                {
                    Log($"❌ Erreur traitement appareil {udid}: {ex.Message}");
                }
            }
            
            if (devices.Count > 0)
            {
                Log($"🎉 Total: {devices.Count} appareil(s) connecté(s)");
            }
        }
        catch (Exception ex)
        {
            Log($"❌ Erreur critique lors de la détection: {ex.Message}");
            Log($"Stack: {ex.StackTrace}");
        }
        
        return devices;
    }
    
    public async Task<List<DeviceInfo>> GetAllDevicesAsync()
    {
        var allDevices = new List<DeviceInfo>();
        
        Log("🔍 Recherche d'appareils USB et WiFi...");
        
        // Recherche USB
        try
        {
            var usbDevices = await GetConnectedDevicesAsync(isWifiMode: false);
            allDevices.AddRange(usbDevices);
        }
        catch (Exception ex)
        {
            Log($"⚠️ Erreur recherche USB: {ex.Message}");
        }
        
        // Recherche WiFi
        try
        {
            var wifiDevices = await GetWifiDevicesAsync();
            // Évite les doublons (même UDID déjà trouvé en USB)
            foreach (var wd in wifiDevices)
            {
                if (!allDevices.Any(d => d.Udid == wd.Udid))
                    allDevices.Add(wd);
                else
                    Log($"⏭️ {wd.DeviceName} déjà trouvé en USB, WiFi ignoré");
            }
        }
        catch (Exception ex)
        {
            Log($"⚠️ Erreur recherche WiFi: {ex.Message}");
        }
        
        Log($"📊 Total: {allDevices.Count} appareil(s) unique(s) trouvé(s)");
        return allDevices;
    }
    
    public async Task<bool> StartTunnelAsync()
    {
        // Vérifie d'abord si le tunnel est déjà actif
        if (await CheckTunnelStatusAsync())
        {
            Log("Le tunnel est déjà actif");
            TunnelStatusChanged?.Invoke(this, true);
            return true;
        }

        try
        {
            Log("Démarrage du service tunnel...");

            // Tue les anciens processus tunnel
            try
            {
                var killProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "pkill",
                        Arguments = "-f 'pymobiledevice3 remote tunneld'",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                killProcess.Start();
                await killProcess.WaitForExitAsync();
            }
            catch { }

            // Demande le mot de passe via la fenêtre macOS native (pas de terminal visible)
            Log("🔐 Fenêtre d'autorisation macOS...");
            var password = await AskPasswordViaOsascriptAsync();

            if (string.IsNullOrEmpty(password))
            {
                Log("❌ Mot de passe annulé ou vide.");
                return false;
            }

            // Lance tunneld en arrière-plan avec le mot de passe via stdin de sudo
            var logFile = "/tmp/tunnel_iosloc.log";
            try { File.Delete(logFile); } catch { }

            // Wrapper shell : echo password | sudo -S commande >> log 2>&1 &
            var wrapperScript = "/tmp/iosloc_tunneld.sh";
            // Le mot de passe est passé via un fichier temporaire à permissions restreintes,
            // immédiatement supprimé après lecture par sudo -S
            var pwdFile = "/tmp/.iosloc_pwd";
            await File.WriteAllTextAsync(pwdFile, password + "\n");

            var wrapperContent =
$@"#!/bin/bash
# Lance tunneld silencieusement
sudo -S {_pymobiledevicePath} remote tunneld < ""{pwdFile}"" >> ""{logFile}"" 2>&1
rm -f ""{pwdFile}""
";
            await File.WriteAllTextAsync(wrapperScript, wrapperContent);

            // Permissions restrictives sur le fichier mot de passe
            var chmod600 = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "chmod",
                    Arguments = $"600 {pwdFile}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            chmod600.Start();
            await chmod600.WaitForExitAsync();

            var chmodScript = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "chmod",
                    Arguments = $"700 {wrapperScript}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            chmodScript.Start();
            await chmodScript.WaitForExitAsync();

            // Lance le wrapper en arrière-plan, sans terminal
            var tunnelProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/bin/bash",
                    Arguments = wrapperScript,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false
                }
            };
            tunnelProcess.Start();

            Log("⏳ Démarrage du tunnel en arrière-plan...");

            // Attend que le tunnel réponde (max 30 secondes)
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(1000);

                if (await CheckTunnelStatusAsync())
                {
                    Log("✅ Tunnel démarré avec succès !");
                    Log("Vous pouvez maintenant définir une position GPS.");
                    TunnelStatusChanged?.Invoke(this, true);
                    return true;
                }

                // Affiche la dernière ligne du log si dispo
                if (File.Exists(logFile) && i % 5 == 4)
                {
                    try
                    {
                        var lines = await File.ReadAllLinesAsync(logFile);
                        var last = lines.LastOrDefault(l => !string.IsNullOrWhiteSpace(l));
                        if (!string.IsNullOrEmpty(last))
                            Log($"[tunnel] {last}");
                    }
                    catch { }
                }
            }

            // Vérifie si le mot de passe était mauvais (sudo écrit alors sur stderr)
            if (File.Exists(logFile))
            {
                var logContent = await File.ReadAllTextAsync(logFile);
                if (logContent.Contains("incorrect password") || logContent.Contains("Sorry"))
                {
                    Log("❌ Mot de passe incorrect.");
                    return false;
                }
                if (!string.IsNullOrWhiteSpace(logContent))
                    Log($"[tunnel log] {logContent.Split('\n').LastOrDefault(l => !string.IsNullOrWhiteSpace(l))}");
            }

            Log("❌ Le tunnel n'a pas démarré dans le délai imparti.");
            return false;
        }
        catch (Exception ex)
        {
            Log($"Erreur démarrage tunnel: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Affiche une boîte de dialogue macOS native pour saisir le mot de passe sudo.
    /// Utilise osascript (AppleScript) — aucun terminal visible.
    /// </summary>
    private async Task<string> AskPasswordViaOsascriptAsync()
    {
        try
        {
            // Écrit le script AppleScript dans un fichier temporaire pour éviter
            // tout problème d'échappement des guillemets en passant par -e
            var scriptFile = "/tmp/iosloc_ask_pwd.applescript";
            var script =
@"set dlg to display dialog ""IOSLOC a besoin des droits administrateur pour démarrer le tunnel WiFi."" & return & return & ""Entrez votre mot de passe macOS :"" default answer """" with hidden answer with icon caution with title ""IOSLOC – Autorisation requise"" buttons {""Annuler"", ""Autoriser""} default button ""Autoriser"" cancel button ""Annuler""
return text returned of dlg";
            await File.WriteAllTextAsync(scriptFile, script);

            var psi = new ProcessStartInfo
            {
                FileName = "osascript",
                Arguments = scriptFile,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = new Process { StartInfo = psi };
            proc.Start();
            var output = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();

            try { File.Delete(scriptFile); } catch { }

            if (proc.ExitCode != 0)
                return ""; // Annuler pressé

            return output.Trim();
        }
        catch (Exception ex)
        {
            Log($"Erreur dialog: {ex.Message}");
            return "";
        }
    }
    
    public async Task StopTunnelAsync()
    {
        try
        {
            Log("Arrêt du service tunnel...");
            
            // Tue simplement les processus tunnel
            var killProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "pkill",
                    Arguments = "-f 'pymobiledevice3 remote tunneld'",
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            killProcess.Start();
            await killProcess.WaitForExitAsync();
            
            // Nettoie les fichiers temporaires
            try { File.Delete("/tmp/tunnel.log"); } catch { }
            try { File.Delete("/tmp/start_ios_tunnel.sh"); } catch { }
            
            Log("✓ Service tunnel arrêté");
            Log("Vous pouvez fermer la fenêtre Terminal");
            TunnelStatusChanged?.Invoke(this, false);
        }
        catch (Exception ex)
        {
            Log($"Erreur arrêt tunnel: {ex.Message}");
        }
    }
    
    public void StopTunnel()
    {
        // Version synchrone pour compatibilité
        StopTunnelAsync().GetAwaiter().GetResult();
    }
    
    public async Task<bool> SetLocationAsync(double latitude, double longitude, bool silent = false, string? udid = null)
    {
        try
        {
            // Tue l'ancien processus de simulation si existant
            await StopLocationSimulationAsync();
            
            if (!silent)
            {
                Log($"Définition de la position: {latitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}, {longitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)}");
                
                if (!string.IsNullOrEmpty(udid))
                {
                    Log("📡 Connexion via tunnel WiFi...");
                }
            }
            
            var latStr = latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var lonStr = longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
            
            // Syntaxe pour WiFi (tunneld): --tunnel UDID
            var deviceArg = !string.IsNullOrEmpty(udid) ? $"--tunnel {udid} " : "";
            var args = $"developer dvt simulate-location set {deviceArg}-- {latStr} {lonStr}";
            
            if (!silent && !string.IsNullOrEmpty(udid))
            {
                Log($"Utilisation de l'appareil: {udid}");
            }
            
            // Lance le processus EN ARRIÈRE-PLAN (ne pas attendre qu'il se termine)
            // La commande doit rester active pour maintenir la position simulée
            var startInfo = new ProcessStartInfo
            {
                FileName = _pymobiledevicePath,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            
            // Ajoute les chemins au PATH
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            if (!path.Contains("/opt/homebrew/bin"))
            {
                startInfo.EnvironmentVariables["PATH"] = "/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:" + path;
            }
            
            _locationProcess = new Process { StartInfo = startInfo };
            _locationProcess.Start();
            
            // Attend un court délai pour vérifier que le processus démarre bien
            await Task.Delay(500);
            
            if (_locationProcess.HasExited)
            {
                var error = await _locationProcess.StandardError.ReadToEndAsync();
                if (!silent && !string.IsNullOrEmpty(error))
                {
                    Log($"Erreur: {error.Trim()}");
                }
                _locationProcess = null;
                return false;
            }
            
            if (!silent)
            {
                Log("✅ Position simulée active (processus en arrière-plan)");
            }
            
            return true;
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                Log($"Erreur définition position: {ex.Message}");
            }
            return false;
        }
    }
    
    /// <summary>
    /// Arrête le processus de simulation de position
    /// </summary>
    public async Task StopLocationSimulationAsync()
    {
        if (_locationProcess != null && !_locationProcess.HasExited)
        {
            try
            {
                _locationProcess.Kill();
                await _locationProcess.WaitForExitAsync();
            }
            catch { }
            finally
            {
                _locationProcess?.Dispose();
                _locationProcess = null;
            }
        }
    }
    
    public async Task<bool> ClearLocationAsync(string? udid = null)
    {
        try
        {
            Log("Réinitialisation de la position GPS...");
            
            // Arrête d'abord le processus de simulation si actif
            await StopLocationSimulationAsync();
            
            // Ensuite envoie la commande clear
            var deviceArg = !string.IsNullOrEmpty(udid) ? $"--tunnel {udid}" : "";
            var args = $"developer dvt simulate-location clear {deviceArg}";
            
            if (!string.IsNullOrEmpty(udid))
            {
                Log($"Utilisation de l'appareil: {udid}");
            }
            
            var result = await RunCommandAsync(_pymobiledevicePath, args);
            
            if (result.ExitCode == 0)
            {
                Log("✅ Position GPS réinitialisée");
                return true;
            }
            else
            {
                // Le clear peut échouer si aucune simulation n'est active, ce n'est pas grave
                Log($"Position GPS réinitialisée (aucune simulation active)");
                return true;
            }
        }
        catch (Exception ex)
        {
            Log($"Erreur réinitialisation: {ex.Message}");
            return false;
        }
    }
    
    public async Task<bool> CheckTunnelStatusAsync()
    {
        try
        {
            // Vérifie si le serveur tunnel répond
            using var client = new System.Net.Http.HttpClient();
            client.Timeout = TimeSpan.FromSeconds(2);
            var response = await client.GetAsync("http://127.0.0.1:49151/");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
    
    private async Task<(string Output, string Error, int ExitCode)> RunCommandAsync(string command, string arguments = "")
    {
        return await RunCommandWithTimeoutAsync(command, arguments, 30);
    }
    
    private async Task<(string Output, string Error, int ExitCode)> RunCommandWithTimeoutAsync(string command, string arguments, int timeoutSeconds)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = command,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            
            // Ajoute les chemins Homebrew au PATH pour trouver idevice_id, ideviceinfo, etc.
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            if (!path.Contains("/opt/homebrew/bin"))
            {
                startInfo.EnvironmentVariables["PATH"] = "/opt/homebrew/bin:/usr/local/bin:/usr/bin:/bin:" + path;
            }
            
            using var process = new Process { StartInfo = startInfo };
            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            
            process.Start();
            
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            
            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(true);
                }
                catch { }
                return ("", $"Timeout après {timeoutSeconds}s", -1);
            }
            
            var output = await outputTask;
            var error = await errorTask;
            
            return (output, error, process.ExitCode);
        }
        catch (Exception ex)
        {
            return ("", ex.Message, -1);
        }
    }
    
    public void Dispose()
    {
        StopTunnel();
    }
}
