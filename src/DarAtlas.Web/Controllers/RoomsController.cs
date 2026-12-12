using DarAtlas.Core.Data;
using DarAtlas.Core.Services;
using DarAtlas.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Web.Controllers;

[Route("chambres")]
public class RoomsController : Controller
{
    private readonly AppDbContext _db;

    public RoomsController(AppDbContext db) => _db = db;

    [HttpGet("")]
    public IActionResult Index(DateTime? arrivee, DateTime? depart, int adultes = 2, int enfants = 0)
    {
        var search = new StaySearch { Adultes = Math.Clamp(adultes, 1, 6), Enfants = Math.Clamp(enfants, 0, 4) };
        var searched = arrivee.HasValue && depart.HasValue;
        string? error = null;
        if (searched)
        {
            search.Arrivee = arrivee!.Value.Date;
            search.Depart = depart!.Value.Date;
            error = Check(search);
        }

        var types = _db.RoomTypes.AsNoTracking()
            .Include(t => t.Images).Include(t => t.Rates)
            .OrderBy(t => t.BasePrice).ToList();

        var offers = types.Select(t =>
        {
            if (!searched || error is not null) return new RoomOffer { Type = t };
            var free = Availability.FreeRooms(_db, search.Arrivee, search.Depart, t.Id).Count();
            return new RoomOffer
            {
                Type = t,
                FreeRooms = free,
                Total = Pricing.Quote(t, search.Arrivee, search.Depart),
                FitsGuests = t.Capacity >= search.Guests
            };
        })
        .OrderByDescending(o => o.FitsGuests && (o.FreeRooms > 0 || !searched))
        .ThenBy(o => o.Type.BasePrice)
        .ToList();

        return View(new RoomsViewModel { Search = search, Searched = searched, Error = error, Rooms = offers });
    }

    [HttpGet("{id:int}")]
    public IActionResult Details(int id, DateTime? arrivee, DateTime? depart, int adultes = 2, int enfants = 0)
    {
        var type = _db.RoomTypes.AsNoTracking()
            .Include(t => t.Images).Include(t => t.Rates)
            .FirstOrDefault(t => t.Id == id);
        if (type is null) return NotFound();

        var search = new StaySearch { Adultes = Math.Clamp(adultes, 1, 6), Enfants = Math.Clamp(enfants, 0, 4) };
        var searched = arrivee.HasValue && depart.HasValue;
        string? error = null;
        var free = 0;
        var breakdown = new List<NightPrice>();
        if (searched)
        {
            search.Arrivee = arrivee!.Value.Date;
            search.Depart = depart!.Value.Date;
            error = Check(search);
            if (error is null && search.Guests > type.Capacity)
                error = $"Cette chambre accueille {type.Capacity} personnes au maximum.";
            if (error is null)
            {
                free = Availability.FreeRooms(_db, search.Arrivee, search.Depart, type.Id).Count();
                breakdown = Pricing.Breakdown(type, search.Arrivee, search.Depart);
            }
        }

        return View(new RoomDetailsViewModel
        {
            Type = type, Search = search, Searched = searched, Error = error, FreeRooms = free, Breakdown = breakdown
        });
    }

    private static string? Check(StaySearch s)
    {
        if (s.Arrivee < DateTime.Today) return "La date d'arrivée est déjà passée.";
        if (s.Depart <= s.Arrivee) return "Le départ doit être au moins un jour après l'arrivée.";
        if (s.Nights > 30) return "Pour un séjour de plus de 30 nuits, écrivez-nous directement.";
        return null;
    }
}
