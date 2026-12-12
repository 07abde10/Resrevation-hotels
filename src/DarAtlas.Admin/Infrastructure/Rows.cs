using DarAtlas.Core.Entities;

namespace DarAtlas.Admin.Infrastructure;

/// <summary>Flat row used by every reservation list (sortable by any column).</summary>
public class ReservationRow
{
    public int Id { get; init; }
    public string Reference { get; init; } = "";
    public string ClientName { get; init; } = "";
    public string ClientEmail { get; init; } = "";
    public string RoomNumber { get; init; } = "";
    public string RoomType { get; init; } = "";
    public DateTime CheckIn { get; init; }
    public DateTime CheckOut { get; init; }
    public int Nights { get; init; }
    public int Guests { get; init; }
    public ReservationStatus Status { get; init; }
    public ReservationSource Source { get; init; }
    public decimal Total { get; init; }
    public decimal Paid { get; init; }
    public decimal Balance { get; init; }
    public DateTime CreatedAt { get; init; }

    public static ReservationRow From(Reservation r) => new()
    {
        Id = r.Id,
        Reference = r.Reference,
        ClientName = r.Client is null ? "" : $"{r.Client.LastName.ToUpperInvariant()} {r.Client.FirstName}",
        ClientEmail = r.Client?.Email ?? "",
        RoomNumber = r.Room?.Number ?? "",
        RoomType = r.Room?.RoomType?.Name ?? "",
        CheckIn = r.CheckIn,
        CheckOut = r.CheckOut,
        Nights = r.Nights,
        Guests = r.Adults + r.Children,
        Status = r.Status,
        Source = r.Source,
        Total = r.TotalAmount,
        Paid = r.Paid,
        Balance = r.Status == ReservationStatus.Cancelled ? 0 : r.Balance,
        CreatedAt = r.CreatedAt
    };
}
