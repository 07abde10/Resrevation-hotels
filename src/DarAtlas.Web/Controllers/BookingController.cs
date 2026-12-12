using System.Security.Claims;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using DarAtlas.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Web.Controllers;

[Authorize]
[Route("reservations")]
public class BookingController : Controller
{
    private const int PageSize = 6;
    private readonly AppDbContext _db;
    private readonly EmailService _mailer;

    public BookingController(AppDbContext db, EmailService mailer)
    {
        _db = db;
        _mailer = mailer;
    }

    /// <summary>Id du client connecté (enregistré dans le cookie à la connexion).</summary>
    private int ClientId
    {
        get { return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!); }
    }

    // ---------- new booking ----------

    [HttpGet("nouvelle")]
    public IActionResult New(int type, DateTime arrivee, DateTime depart, int adultes = 2, int enfants = 0, string? demandes = null, string? error = null)
    {
        var roomType = _db.RoomTypes.AsNoTracking().Include(t => t.Rates).Include(t => t.Images).FirstOrDefault(t => t.Id == type);
        if (roomType is null) return Redirect("/chambres");

        var client = _db.Clients.AsNoTracking().FirstOrDefault(c => c.Id == ClientId);
        if (client is null) return Redirect("/compte/connexion");

        var search = new StaySearch { Arrivee = arrivee.Date, Depart = depart.Date, Adultes = adultes, Enfants = enfants };
        try
        {
            BookingService.ValidateStay(search.Arrivee, search.Depart, adultes, enfants, roomType.Capacity);
        }
        catch (BookingException ex)
        {
            error ??= ex.Message;
        }

        var free = error is null ? Availability.FreeRooms(_db, search.Arrivee, search.Depart, roomType.Id).Count() : 0;
        if (error is null && free == 0) error = "Cette chambre n'est plus disponible sur ces dates.";

        return View(new BookingViewModel
        {
            Type = roomType,
            Search = search,
            Breakdown = error is null ? Pricing.Breakdown(roomType, search.Arrivee, search.Depart) : new(),
            FreeRooms = free,
            Error = error,
            Demandes = demandes,
            Client = client
        });
    }

    [HttpPost("nouvelle"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingForm form)
    {
        Reservation reservation;
        try
        {
            reservation = BookingService.BookOnline(_db, ClientId, form.TypeId, form.Arrivee, form.Depart, form.Adultes, form.Enfants, form.Demandes);
        }
        catch (BookingException ex)
        {
            return RedirectToAction(nameof(New), new
            {
                type = form.TypeId, arrivee = form.Arrivee.ToString("yyyy-MM-dd"), depart = form.Depart.ToString("yyyy-MM-dd"),
                adultes = form.Adultes, enfants = form.Enfants, demandes = form.Demandes, error = ex.Message
            });
        }

        var full = BookingService.LoadFull(_db, reservation.Id)!;
        await _mailer.SendAsync(Notifications.Confirmation(full)); // email + bon PDF en pièce jointe
        TempData["Flash"] = $"C'est réservé. Un email de confirmation avec votre bon part vers {full.Client?.Email}.";
        return RedirectToAction(nameof(Details), new { id = reservation.Id });
    }

    // ---------- my bookings ----------

    [HttpGet("")]
    public IActionResult Mine(string? q, string? statut, string tri = "arrivee-desc", int page = 1)
    {
        var query = _db.Reservations.AsNoTracking()
            .Include(r => r.Room!).ThenInclude(r => r.RoomType!).ThenInclude(t => t.Images)
            .Include(r => r.Payments)
            .Where(r => r.ClientId == ClientId);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToUpperInvariant();
            query = query.Where(r => r.Reference.ToUpper().Contains(term) || r.Room!.RoomType!.Name.ToUpper().Contains(term));
        }

        var today = DateTime.Today;
        query = statut switch
        {
            "avenir" => query.Where(r => r.CheckOut >= today && r.Status != ReservationStatus.Cancelled && r.Status != ReservationStatus.CheckedOut),
            "passes" => query.Where(r => r.Status == ReservationStatus.CheckedOut || (r.CheckOut < today && r.Status != ReservationStatus.Cancelled)),
            "annules" => query.Where(r => r.Status == ReservationStatus.Cancelled),
            _ => query
        };

        query = tri switch
        {
            "arrivee-asc" => query.OrderBy(r => r.CheckIn),
            "montant-desc" => query.OrderByDescending(r => r.TotalAmount),
            "montant-asc" => query.OrderBy(r => r.TotalAmount),
            "creation-desc" => query.OrderByDescending(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.CheckIn)
        };

        var result = query.AsSplitQuery().ToList().ToPaged(page, PageSize);
        return View(new MyBookingsViewModel { Result = result, Q = q, Statut = statut, Tri = tri });
    }

    [HttpGet("{id:int}")]
    public IActionResult Details(int id)
    {
        var r = Own(id);
        if (r is null) return NotFound();
        return View(r);
    }

    [HttpGet("{id:int}/bon.pdf")]
    public IActionResult Voucher(int id)
    {
        var r = Own(id);
        if (r is null) return NotFound();
        Log.Information("Téléchargement du bon {Reference} par le client {ClientId}", r.Reference, ClientId);
        return File(Core.Services.Voucher.Build(r), "application/pdf", Core.Services.Voucher.FileName(r));
    }

    [HttpGet("{id:int}/qr.png")]
    public IActionResult Qr(int id)
    {
        var r = Own(id);
        if (r is null) return NotFound();
        return File(QrCodes.Png(QrCodes.ForReservation(r), 6), "image/png");
    }

    [HttpPost("{id:int}/annuler"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var r = Own(id, tracking: true);
        if (r is null) return NotFound();

        if (!r.IsOpen || r.CheckIn <= DateTime.Today)
        {
            TempData["Flash"] = "Cette réservation ne peut plus être annulée en ligne. Appelez-nous au " + Core.HotelInfo.Phone + ".";
            return RedirectToAction(nameof(Details), new { id });
        }

        r.Status = ReservationStatus.Cancelled;
        _db.SaveChanges();
        Log.Information("Réservation {Reference} annulée en ligne par le client {ClientId}", r.Reference, ClientId);
        await _mailer.SendAsync(Notifications.Cancellation(r));
        TempData["Flash"] = "Votre réservation est annulée. Vous allez recevoir une confirmation par email.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private Reservation? Own(int id, bool tracking = false)
    {
        var r = BookingService.LoadFull(_db, id);
        if (r is null || r.ClientId != ClientId) return null;
        if (!tracking) _db.ChangeTracker.Clear();
        return r;
    }
}
