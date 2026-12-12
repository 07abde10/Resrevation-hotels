using System.ComponentModel.DataAnnotations;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;

namespace DarAtlas.Web.Models;

public class StaySearch
{
    public DateTime Arrivee { get; set; } = DateTime.Today.AddDays(7);
    public DateTime Depart { get; set; } = DateTime.Today.AddDays(10);
    public int Adultes { get; set; } = 2;
    public int Enfants { get; set; }

    public int Nights => Math.Max(0, (Depart.Date - Arrivee.Date).Days);
    public int Guests => Adultes + Enfants;

    public object Route(int? typeId = null) => new
    {
        type = typeId,
        arrivee = Arrivee.ToString("yyyy-MM-dd"),
        depart = Depart.ToString("yyyy-MM-dd"),
        adultes = Adultes,
        enfants = Enfants
    };
}

public class RoomOffer
{
    public RoomType Type { get; init; } = null!;
    public int FreeRooms { get; init; }
    public decimal? Total { get; init; }
    public bool FitsGuests { get; init; } = true;
}

public class RoomRowModel
{
    public RoomOffer Offer { get; init; } = null!;
    public StaySearch Search { get; init; } = new();
    public bool Searched { get; init; }
}

public class HomeViewModel
{
    public StaySearch Search { get; init; } = new();
    public List<RoomOffer> Rooms { get; init; } = new();
    public int RoomCount { get; init; }
}

public class RoomsViewModel
{
    public StaySearch Search { get; init; } = new();
    public bool Searched { get; init; }
    public string? Error { get; init; }
    public List<RoomOffer> Rooms { get; init; } = new();
}

public class RoomDetailsViewModel
{
    public RoomType Type { get; init; } = null!;
    public StaySearch Search { get; init; } = new();
    public bool Searched { get; init; }
    public string? Error { get; init; }
    public int FreeRooms { get; init; }
    public List<NightPrice> Breakdown { get; init; } = new List<NightPrice>();
    public decimal Total => Breakdown.Sum(b => b.Price);
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Indiquez votre email.")]
    [EmailAddress(ErrorMessage = "Cet email n'est pas valide.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Indiquez votre mot de passe.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public bool Remember { get; set; } = true;
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Votre prénom ?"), StringLength(60)]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Votre nom ?"), StringLength(60)]
    public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Indiquez votre email."), EmailAddress(ErrorMessage = "Cet email n'est pas valide.")]
    public string Email { get; set; } = "";

    [Phone(ErrorMessage = "Ce numéro n'est pas valide.")]
    public string? Phone { get; set; }

    public string Country { get; set; } = "Maroc";

    [Required(ErrorMessage = "Choisissez un mot de passe."), MinLength(6, ErrorMessage = "6 caractères minimum.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "Les deux mots de passe ne correspondent pas.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class BookingViewModel
{
    public RoomType Type { get; init; } = null!;
    public StaySearch Search { get; init; } = new();
    public List<NightPrice> Breakdown { get; init; } = new List<NightPrice>();
    public decimal Total => Breakdown.Sum(b => b.Price);
    public int FreeRooms { get; init; }
    public string? Error { get; init; }
    public string? Demandes { get; init; }
    public Client Client { get; init; } = null!;
}

public class BookingForm
{
    public int TypeId { get; set; }
    public DateTime Arrivee { get; set; }
    public DateTime Depart { get; set; }
    public int Adultes { get; set; }
    public int Enfants { get; set; }
    [StringLength(500)]
    public string? Demandes { get; set; }
}

public class MyBookingsViewModel
{
    public PagedResult<Reservation> Result { get; init; } = new();
    public string? Q { get; init; }
    public string? Statut { get; init; }
    public string Tri { get; init; } = "arrivee-desc";
}

public class PagerModel
{
    public int Page { get; init; }
    public int TotalPages { get; init; }
    public int Total { get; init; }
    public int From { get; init; }
    public int To { get; init; }
    public Func<int, string> Url { get; init; } = _ => "#";
}
