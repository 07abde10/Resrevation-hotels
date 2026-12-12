namespace DarAtlas.Core.Entities;

public enum EmployeeRole { Admin, Manager, Reception }
public enum RoomStatus { Available, Cleaning, OutOfService }
public enum ReservationStatus { Pending, Confirmed, CheckedIn, CheckedOut, Cancelled }
public enum ReservationSource { Desk, Web, Phone }
public enum PaymentMethod { Cash, Card, Transfer }

public class Employee
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public EmployeeRole Role { get; set; } = EmployeeRole.Reception;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }
}

public class Client
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Country { get; set; } = "Maroc";
    public string IdNumber { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>Null when the client was created at the desk and never opened a web account.</summary>
    public string? PasswordHash { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Reservation> Reservations { get; set; } = new();

    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Display => $"{LastName.ToUpperInvariant()} {FirstName}  ·  {Email}";
    public bool HasWebAccount => !string.IsNullOrEmpty(PasswordHash);
}

public class RoomType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ShortDescription { get; set; } = "";
    public string Description { get; set; } = "";
    public int Capacity { get; set; } = 2;
    public string BedLayout { get; set; } = "";
    public int AreaM2 { get; set; }
    public decimal BasePrice { get; set; }
    /// <summary>Amenities separated by ";".</summary>
    public string Amenities { get; set; } = "";

    public List<RoomImage> Images { get; set; } = new();
    public List<SeasonalRate> Rates { get; set; } = new();
    public List<Room> Rooms { get; set; } = new();

    public IEnumerable<string> AmenityList =>
        Amenities.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public string? CoverFile =>
        Images.OrderByDescending(i => i.IsCover).ThenBy(i => i.SortOrder).Select(i => i.FileName).FirstOrDefault();
}

public class RoomImage
{
    public int Id { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public string FileName { get; set; } = "";
    public bool IsCover { get; set; }
    public int SortOrder { get; set; }
}

public class SeasonalRate
{
    public int Id { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public string Label { get; set; } = "";
    /// <summary>First night covered by the rate.</summary>
    public DateTime StartDate { get; set; }
    /// <summary>Last night covered by the rate (inclusive).</summary>
    public DateTime EndDate { get; set; }
    public decimal PricePerNight { get; set; }
}

public class Room
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int Floor { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public RoomStatus Status { get; set; } = RoomStatus.Available;
    public string Notes { get; set; } = "";

    public List<Reservation> Reservations { get; set; } = new();
    public List<RoomClosure> Closures { get; set; } = new();

    public string Label => RoomType is null ? Number : $"{Number}  ·  {RoomType.Name}";
}

/// <summary>A period during which a room cannot be sold (works, private use...).</summary>
public class RoomClosure
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime StartDate { get; set; }
    /// <summary>Last closed night (inclusive).</summary>
    public DateTime EndDate { get; set; }
    public string Reason { get; set; } = "";
}

public class Reservation
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public int ClientId { get; set; }
    public Client? Client { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime CheckOut { get; set; }
    public int Adults { get; set; } = 1;
    public int Children { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Confirmed;
    public ReservationSource Source { get; set; } = ReservationSource.Desk;
    public decimal TotalAmount { get; set; }
    public string SpecialRequests { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string CreatedBy { get; set; } = "";

    public List<Payment> Payments { get; set; } = new();

    public int Nights => Math.Max(0, (CheckOut.Date - CheckIn.Date).Days);
    public decimal Paid => Payments.Sum(p => p.Amount);
    public decimal Balance => TotalAmount - Paid;
    public bool IsOpen => Status is ReservationStatus.Pending or ReservationStatus.Confirmed;
}

public class Payment
{
    public int Id { get; set; }
    public int ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public DateTime PaidAt { get; set; } = DateTime.Now;
    public string Reference { get; set; } = "";
    public string ReceivedBy { get; set; } = "";
}

public class EmailLog
{
    public int Id { get; set; }
    public string To { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Status { get; set; } = "";
    public string Context { get; set; } = "";
    public string Error { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
