using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Core.Services;

public enum AlertLevel { Urgent, ToDo, Info }

public class AlertItem
{
    public AlertLevel Level { get; init; }
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public int? ReservationId { get; init; }
    public bool HasReservation => ReservationId.HasValue;

    public string LevelLabel => Level switch
    {
        AlertLevel.Urgent => "Urgent",
        AlertLevel.ToDo => "À traiter",
        _ => "Info"
    };
}

/// <summary>Things the front desk should look at today. Computed on demand from the data.</summary>
public static class AlertService
{
    public static List<AlertItem> Compute(AppDbContext db)
    {
        var today = DateTime.Today;
        var horizon = today.AddDays(3);
        var list = new List<AlertItem>();

        var live = db.Reservations.AsNoTracking()
            .Include(r => r.Client).Include(r => r.Room).Include(r => r.Payments)
            .Where(r => r.Status != ReservationStatus.Cancelled && r.Status != ReservationStatus.CheckedOut
                        && r.CheckIn <= horizon)
            .ToList();

        foreach (var r in live.Where(r => r.IsOpen && r.CheckIn < today).OrderBy(r => r.CheckIn))
            list.Add(new AlertItem
            {
                Level = AlertLevel.Urgent,
                Title = $"Arrivée non enregistrée · {r.Reference}",
                Detail = $"{r.Client?.FullName} était attendu(e) le {Labels.Date(r.CheckIn)} en chambre {r.Room?.Number}. Arrivée tardive ou no-show ?",
                ReservationId = r.Id
            });

        foreach (var r in live.Where(r => r.Status == ReservationStatus.CheckedIn && r.CheckOut < today))
            list.Add(new AlertItem
            {
                Level = AlertLevel.Urgent,
                Title = $"Départ dépassé · chambre {r.Room?.Number}",
                Detail = $"{r.Client?.FullName} devait partir le {Labels.Date(r.CheckOut)}. Solde restant : {Labels.Money(r.Balance)}.",
                ReservationId = r.Id
            });

        foreach (var r in live.Where(r => r.Status == ReservationStatus.CheckedIn && r.CheckOut == today && r.Balance > 0))
            list.Add(new AlertItem
            {
                Level = AlertLevel.ToDo,
                Title = $"Solde à encaisser avant départ · {r.Reference}",
                Detail = $"{r.Client?.FullName}, chambre {r.Room?.Number} : {Labels.Money(r.Balance)} restant dus.",
                ReservationId = r.Id
            });

        foreach (var r in live.Where(r => r.Status == ReservationStatus.Pending && r.CheckIn >= today))
            list.Add(new AlertItem
            {
                Level = AlertLevel.ToDo,
                Title = $"Réservation à confirmer · {r.Reference}",
                Detail = $"{r.Client?.FullName}, arrivée le {Labels.Date(r.CheckIn)}. En attente depuis le {Labels.Date(r.CreatedAt)}.",
                ReservationId = r.Id
            });

        foreach (var r in live.Where(r => r.IsOpen && r.CheckIn >= today && r.Paid == 0))
            list.Add(new AlertItem
            {
                Level = AlertLevel.ToDo,
                Title = $"Aucun acompte · {r.Reference}",
                Detail = $"{r.Client?.FullName} arrive le {Labels.Date(r.CheckIn)} ({Labels.Money(r.TotalAmount)}). Pensez à demander un acompte.",
                ReservationId = r.Id
            });

        var rooms = db.Rooms.AsNoTracking().Where(r => r.Status != RoomStatus.Available).OrderBy(r => r.Number).ToList();
        foreach (var room in rooms)
        {
            var hasGuest = live.Any(r => r.RoomId == room.Id && r.IsOpen && r.CheckIn <= today.AddDays(1));
            list.Add(new AlertItem
            {
                Level = hasGuest ? AlertLevel.Urgent : AlertLevel.Info,
                Title = $"Chambre {room.Number} · {room.Status.Label()}",
                Detail = hasGuest
                    ? "Un client y est attendu aujourd'hui ou demain : à remettre en état ou à réaffecter."
                    : (string.IsNullOrWhiteSpace(room.Notes) ? "Pas de client attendu dans l'immédiat." : room.Notes)
            });
        }

        var arrivals = live.Count(r => r.IsOpen && r.CheckIn == today);
        if (arrivals > 0)
            list.Add(new AlertItem { Level = AlertLevel.Info, Title = $"{arrivals} arrivée(s) aujourd'hui", Detail = "Voir le tableau de bord pour la liste." });

        return list.OrderBy(a => a.Level).ToList();
    }

    public static int CountImportant(AppDbContext db) => Compute(db).Count(a => a.Level != AlertLevel.Info);
}
