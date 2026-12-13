using System.Security.Cryptography;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Core.Services;

public class BookingException : Exception
{
    public BookingException(string message) : base(message) { }
}

/// <summary>Le prix d'une nuit précise.</summary>
public class NightPrice
{
    public DateTime Night { get; set; }
    public decimal Price { get; set; }
}

public static class Pricing
{
    /// <summary>
    /// Prix d'une nuit : le tarif saisonnier qui couvre cette date s'il existe,
    /// sinon le prix de base. Si plusieurs tarifs se chevauchent, la période la plus courte gagne.
    /// </summary>
    public static decimal NightRate(RoomType type, DateTime night)
    {
        DateTime day = night.Date;
        SeasonalRate? best = null;

        foreach (SeasonalRate rate in type.Rates)
        {
            bool covers = day >= rate.StartDate.Date && day <= rate.EndDate.Date;
            if (!covers) continue;

            if (best == null || (rate.EndDate - rate.StartDate) < (best.EndDate - best.StartDate))
                best = rate;
        }

        return best == null ? type.BasePrice : best.PricePerNight;
    }

    /// <summary>Le détail nuit par nuit d'un séjour (la nuit du départ n'est pas comptée).</summary>
    public static List<NightPrice> Breakdown(RoomType type, DateTime checkIn, DateTime checkOut)
    {
        var list = new List<NightPrice>();
        for (DateTime d = checkIn.Date; d < checkOut.Date; d = d.AddDays(1))
        {
            list.Add(new NightPrice { Night = d, Price = NightRate(type, d) });
        }
        return list;
    }

    /// <summary>Prix total du séjour.</summary>
    public static decimal Quote(RoomType type, DateTime checkIn, DateTime checkOut)
    {
        decimal total = 0;
        foreach (NightPrice n in Breakdown(type, checkIn, checkOut))
            total += n.Price;
        return total;
    }
}

public static class Availability
{
    /// <summary>
    /// Rooms that can be sold for the stay [checkIn, checkOut). A room is blocked by a live
    /// reservation that overlaps, by a closure, or when it is out of service.
    /// </summary>
    public static IQueryable<Room> FreeRooms(AppDbContext db, DateTime checkIn, DateTime checkOut,
        int? roomTypeId = null, int? ignoreReservationId = null)
    {
        var ci = checkIn.Date;
        var co = checkOut.Date;
        var ignore = ignoreReservationId ?? 0;

        var rooms = db.Rooms.Where(r => r.Status != RoomStatus.OutOfService);
        if (roomTypeId is int typeId) rooms = rooms.Where(r => r.RoomTypeId == typeId);

        return rooms.Where(r =>
            !db.Reservations.Any(x => x.RoomId == r.Id
                                      && x.Id != ignore
                                      && x.Status != ReservationStatus.Cancelled
                                      && x.Status != ReservationStatus.CheckedOut
                                      && x.CheckIn < co && x.CheckOut > ci)
            && !db.RoomClosures.Any(c => c.RoomId == r.Id && c.StartDate < co && c.EndDate >= ci));
    }

    public static bool IsRoomFree(AppDbContext db, int roomId, DateTime checkIn, DateTime checkOut, int? ignoreReservationId = null) =>
        FreeRooms(db, checkIn, checkOut, null, ignoreReservationId).Any(r => r.Id == roomId);
}

public static class BookingService
{
    private const string RefChars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string UniqueReference(AppDbContext db)
    {
        while (true)
        {
            var chars = new char[5];
            for (var i = 0; i < chars.Length; i++) chars[i] = RefChars[RandomNumberGenerator.GetInt32(RefChars.Length)];
            var reference = $"DA{DateTime.Now:yyMM}-{new string(chars)}";
            if (!db.Reservations.Any(r => r.Reference == reference)) return reference;
        }
    }

    public static void ValidateStay(DateTime checkIn, DateTime checkOut, int adults, int children, int capacity, bool allowPast = false)
    {
        if (checkOut.Date <= checkIn.Date) throw new BookingException("La date de départ doit être après la date d'arrivée.");
        if (!allowPast && checkIn.Date < DateTime.Today) throw new BookingException("La date d'arrivée est déjà passée.");
        if ((checkOut.Date - checkIn.Date).Days > 30) throw new BookingException("Un séjour ne peut pas dépasser 30 nuits en ligne.");
        if (adults < 1) throw new BookingException("Il faut au moins un adulte.");
        if (adults + children > capacity) throw new BookingException($"Cette chambre accueille {capacity} personnes au maximum.");
    }

    /// <summary>Front-office booking: picks the first free room of the requested type.</summary>
    /// <remarks>
    /// Availability check and insert run inside one transaction: two guests clicking at the
    /// same instant can no longer be sold the same room (SQLite takes the write lock, the
    /// loser gets SQLITE_BUSY instead of silently double-booking).
    /// </remarks>
    public static Reservation BookOnline(AppDbContext db, int clientId, int roomTypeId, DateTime checkIn, DateTime checkOut,
        int adults, int children, string? requests)
    {
        var type = db.RoomTypes.Include(t => t.Rates).FirstOrDefault(t => t.Id == roomTypeId)
                   ?? throw new BookingException("Ce type de chambre n'existe plus.");

        ValidateStay(checkIn, checkOut, adults, children, type.Capacity);

        using var transaction = db.Database.BeginTransaction();

        var room = Availability.FreeRooms(db, checkIn, checkOut, roomTypeId)
                       .OrderBy(r => r.Floor).ThenBy(r => r.Number)
                       .FirstOrDefault()
                   ?? throw new BookingException("Il ne reste plus de chambre de ce type sur ces dates.");

        var reservation = new Reservation
        {
            Reference = UniqueReference(db),
            ClientId = clientId,
            RoomId = room.Id,
            CheckIn = checkIn.Date,
            CheckOut = checkOut.Date,
            Adults = adults,
            Children = children,
            Status = ReservationStatus.Confirmed,
            Source = ReservationSource.Web,
            TotalAmount = Pricing.Quote(type, checkIn, checkOut),
            SpecialRequests = requests?.Trim() ?? "",
            CreatedAt = DateTime.Now,
            CreatedBy = "Site web"
        };
        db.Reservations.Add(reservation);

        try
        {
            db.SaveChanges();
            transaction.Commit();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6 or 19)
        {
            // SQLITE_BUSY / SQLITE_LOCKED / contrainte violée : quelqu'un d'autre a pris
            // la main entre notre vérification et notre écriture.
            throw new BookingException("Cette réservation est en cours ailleurs, veuillez réessayer dans un instant.");
        }

        Log.Information("Réservation web {Reference} créée pour le client {ClientId}, chambre {Room}, {CheckIn:d} → {CheckOut:d}",
            reservation.Reference, clientId, room.Number, reservation.CheckIn, reservation.CheckOut);
        return reservation;
    }

    /// <summary>Loads a reservation with everything needed for the voucher and emails.</summary>
    public static Reservation? LoadFull(AppDbContext db, int id) =>
        db.Reservations
            .Include(r => r.Client)
            .Include(r => r.Room!).ThenInclude(r => r.RoomType!).ThenInclude(t => t.Rates)
            .Include(r => r.Payments)
            .AsSplitQuery()
            .FirstOrDefault(r => r.Id == id);
}
