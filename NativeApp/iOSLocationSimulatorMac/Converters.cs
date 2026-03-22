using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace iOSLocationSimulatorMac;

/// <summary>
/// Convertit le mode de transport sélectionné en couleur de bouton (Glassmorphism)
/// </summary>
public class TransportModeConverter : IValueConverter
{
    public static readonly TransportModeConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int selectedMode && parameter is string paramStr && int.TryParse(paramStr, out int buttonMode))
        {
            // Si ce bouton est sélectionné, gradient moderne
            if (selectedMode == buttonMode)
            {
                return buttonMode switch
                {
                    0 => new LinearGradientBrush
                    {
                        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                        EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                        GradientStops = new Avalonia.Media.GradientStops
                        {
                            new Avalonia.Media.GradientStop(Color.Parse("#10B981"), 0),
                            new Avalonia.Media.GradientStop(Color.Parse("#34D399"), 1)
                        }
                    },
                    1 => new LinearGradientBrush
                    {
                        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                        EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                        GradientStops = new Avalonia.Media.GradientStops
                        {
                            new Avalonia.Media.GradientStop(Color.Parse("#3B82F6"), 0),
                            new Avalonia.Media.GradientStop(Color.Parse("#60A5FA"), 1)
                        }
                    },
                    2 => new LinearGradientBrush
                    {
                        StartPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
                        EndPoint = new Avalonia.RelativePoint(1, 1, Avalonia.RelativeUnit.Relative),
                        GradientStops = new Avalonia.Media.GradientStops
                        {
                            new Avalonia.Media.GradientStop(Color.Parse("#F59E0B"), 0),
                            new Avalonia.Media.GradientStop(Color.Parse("#FBBF24"), 1)
                        }
                    },
                    _ => new SolidColorBrush(Color.Parse("#20FFFFFF"))
                };
            }
        }
        // Couleur inactive glassmorphism
        return new SolidColorBrush(Color.Parse("#20FFFFFF"));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit le pourcentage de progression (0-100) en largeur de barre
/// </summary>
public class ProgressToWidthConverter : IValueConverter
{
    public static readonly ProgressToWidthConverter Instance = new();
    private const double MaxWidth = 300; // Largeur max de la barre

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double progress)
        {
            return (progress / 100.0) * MaxWidth;
        }
        return 0.0;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Inverse un booléen
/// </summary>
public class InverseBoolConverter : IValueConverter
{
    public static readonly InverseBoolConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }
}

/// <summary>
/// Convertit l'état pause en texte de bouton
/// </summary>
public class PauseButtonConverter : IValueConverter
{
    public static readonly PauseButtonConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isPaused)
        {
            return isPaused ? "▶️ Reprendre" : "⏸️ Pause";
        }
        return "⏸️ Pause";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit le thème en couleur de fond
/// </summary>
public class ThemeBackgroundConverter : IValueConverter
{
    public static readonly ThemeBackgroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isDark)
        {
            return isDark 
                ? new SolidColorBrush(Color.Parse("#0d1117"))  // Sombre GitHub
                : new SolidColorBrush(Color.Parse("#ffffff"));  // Clair blanc
        }
        return new SolidColorBrush(Color.Parse("#0d1117"));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit le thème en icône
/// </summary>
public class ThemeIconConverter : IValueConverter
{
    public static readonly ThemeIconConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isDark)
        {
            return isDark ? "🌙" : "☀️";
        }
        return "🌙";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit l'état du tunnel en couleur
/// </summary>
public class TunnelStatusColorConverter : IValueConverter
{
    public static readonly TunnelStatusColorConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isTunnelRunning)
        {
            return isTunnelRunning ? "#10B981" : "#64748B";  // Vert si actif, gris sinon
        }
        return "#64748B";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit le mode de connexion en couleur de fond de bouton
/// </summary>
public class ConnectionModeBackgroundConverter : IValueConverter
{
    public static readonly ConnectionModeBackgroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool isSelected = false;
        
        if (parameter is string mode && value is bool isActive)
        {
            // Si le paramètre correspond au mode actuel
            if ((mode == "usb" && isActive) || (mode == "wifi" && isActive))
            {
                isSelected = true;
            }
        }

        return isSelected ? "#1f6feb" : "#21262d";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Convertit le mode de connexion en couleur de texte
/// </summary>
public class ConnectionModeForegroundConverter : IValueConverter
{
    public static readonly ConnectionModeForegroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isSelected)
        {
            return isSelected ? "#ffffff" : "#8b949e";
        }
        return "#8b949e";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
