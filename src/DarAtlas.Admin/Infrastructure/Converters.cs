using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarAtlas.Core;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;

namespace DarAtlas.Admin.Infrastructure;

public class EnumLabelConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Labels.Of(value);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public class MoneyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is decimal d ? Labels.Money(d) : "";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Colour coding used across lists and the planning board.</summary>
public static class Palette
{
    private static SolidColorBrush B(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public static readonly SolidColorBrush Ink = B("#201D18");
    public static readonly SolidColorBrush Muted = B("#7A7166");
    public static readonly SolidColorBrush Rule = B("#D8CDBA");
    public static readonly SolidColorBrush Paper = B("#F5F0E6");
    public static readonly SolidColorBrush PaperDeep = B("#ECE4D6");
    public static readonly SolidColorBrush Accent = B("#9E3F24");
    public static readonly SolidColorBrush AccentSoft = B("#F0D9CD");
    public static readonly SolidColorBrush Olive = B("#56603A");
    public static readonly SolidColorBrush OliveSoft = B("#DFE2CC");
    public static readonly SolidColorBrush Ochre = B("#A87517");
    public static readonly SolidColorBrush OchreSoft = B("#F2E3BF");

    public static SolidColorBrush Fore(ReservationStatus s) => s switch
    {
        ReservationStatus.Pending => Ochre,
        ReservationStatus.Confirmed => Olive,
        ReservationStatus.CheckedIn => Ink,
        ReservationStatus.CheckedOut => Muted,
        ReservationStatus.Cancelled => Accent,
        _ => Ink
    };

    public static SolidColorBrush Back(ReservationStatus s) => s switch
    {
        ReservationStatus.Pending => OchreSoft,
        ReservationStatus.Confirmed => AccentSoft,
        ReservationStatus.CheckedIn => OliveSoft,
        ReservationStatus.CheckedOut => PaperDeep,
        _ => PaperDeep
    };

    public static SolidColorBrush Fore(AlertLevel level) => level switch
    {
        AlertLevel.Urgent => Accent,
        AlertLevel.ToDo => Ochre,
        _ => Muted
    };

    public static SolidColorBrush Fore(RoomStatus s) => s switch
    {
        RoomStatus.Available => Olive,
        RoomStatus.Cleaning => Ochre,
        _ => Accent
    };
}

public class StatusBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ReservationStatus s => Palette.Fore(s),
        AlertLevel a => Palette.Fore(a),
        RoomStatus r => Palette.Fore(r),
        bool b => b ? Palette.Olive : Palette.Accent,
        _ => Palette.Ink
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Loads an image file without locking it, so photos can be deleted afterwards.</summary>
public class ImagePathConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string name || name.Length == 0) return null;
        var path = Path.IsPathRooted(name) ? name : Path.Combine(AppPaths.ImagesDir, name);
        if (!File.Exists(path)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.DecodePixelWidth = 360;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public static class Images
{
    public static BitmapImage FromBytes(byte[] data)
    {
        var bmp = new BitmapImage();
        using var ms = new MemoryStream(data);
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
