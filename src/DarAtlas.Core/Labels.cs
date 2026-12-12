using System.Globalization;
using DarAtlas.Core.Entities;

namespace DarAtlas.Core;

/// <summary>French labels and number/date formatting shared by the web and desktop apps.</summary>
public static class Labels
{
    public static readonly CultureInfo French = new("fr-FR");

    private static readonly NumberFormatInfo MoneyFormat = new()
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = ",",
        NumberGroupSizes = new[] { 3 }
    };

    public static string Money(decimal value) => value.ToString("#,0", MoneyFormat) + " MAD";
    public static string Date(DateTime d) => d.ToString("dd MMM yyyy", French);
    public static string LongDate(DateTime d) => d.ToString("dddd d MMMM yyyy", French);

    public static string Label(this ReservationStatus s) => s switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "En séjour",
        ReservationStatus.CheckedOut => "Partie",
        ReservationStatus.Cancelled => "Annulée",
        _ => s.ToString()
    };

    public static string Label(this RoomStatus s) => s switch
    {
        RoomStatus.Available => "Prête",
        RoomStatus.Cleaning => "À nettoyer",
        RoomStatus.OutOfService => "Hors service",
        _ => s.ToString()
    };

    public static string Label(this PaymentMethod m) => m switch
    {
        PaymentMethod.Cash => "Espèces",
        PaymentMethod.Card => "Carte bancaire",
        PaymentMethod.Transfer => "Virement",
        _ => m.ToString()
    };

    public static string Label(this EmployeeRole r) => r switch
    {
        EmployeeRole.Admin => "Administrateur",
        EmployeeRole.Manager => "Direction",
        EmployeeRole.Reception => "Réception",
        _ => r.ToString()
    };

    public static string Label(this ReservationSource s) => s switch
    {
        ReservationSource.Desk => "Comptoir",
        ReservationSource.Web => "Site web",
        ReservationSource.Phone => "Téléphone",
        _ => s.ToString()
    };

    /// <summary>Label for any of the enums above (used by WPF converters).</summary>
    public static string Of(object? value) => value switch
    {
        ReservationStatus s => s.Label(),
        RoomStatus s => s.Label(),
        PaymentMethod m => m.Label(),
        EmployeeRole r => r.Label(),
        ReservationSource s => s.Label(),
        null => "",
        _ => value.ToString() ?? ""
    };
}

public static class HotelInfo
{
    public const string Name = "Dar Atlas";
    public const string Tagline = "Maison d'hôtes, médina de Marrakech";
    public const string Address = "14 Derb Sidi Bouloukat, Riad Zitoun el Kedim, 40000 Marrakech";
    public const string Phone = "+212 5 24 38 41 07";
    public const string Email = "sejour@daratlas.ma";
    public const string CheckInTime = "14h00";
    public const string CheckOutTime = "12h00";
}
