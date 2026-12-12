using System.IO;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using Serilog;

namespace DarAtlas.Admin.Infrastructure;

/// <summary>Front-desk actions on a reservation, shared by the dashboard, the list and the planning.</summary>
public static class ReservationActions
{
    public static bool Edit(int? id, int? roomId = null, DateTime? checkIn = null)
    {
        var dialog = new ReservationDialog(id, roomId, checkIn);
        var saved = Ui.Show(dialog) == true;
        if (saved) Shell.RefreshAlerts();
        return saved;
    }

    public static bool CheckIn(int id)
    {
        using var db = AppDbContext.CreateDefault();
        var r = db.Reservations.Include(x => x.Room).Include(x => x.Client).First(x => x.Id == id);
        if (!r.IsOpen)
        {
            Ui.Warn($"Impossible d'enregistrer l'arrivée : la réservation est « {r.Status.Label()} ».");
            return false;
        }
        if (r.CheckIn.Date > DateTime.Today &&
            !Ui.Confirm($"L'arrivée était prévue le {Labels.Date(r.CheckIn)}. L'enregistrer aujourd'hui quand même ?"))
            return false;
        if (r.Room!.Status != RoomStatus.Available &&
            !Ui.Confirm($"La chambre {r.Room.Number} est marquée « {r.Room.Status.Label()} ». Installer le client quand même ?"))
            return false;

        r.Status = ReservationStatus.CheckedIn;
        db.SaveChanges();
        Log.Information("{User} : arrivée de {Client} ({Reference}) en chambre {Room}", Session.Name, r.Client?.FullName, r.Reference, r.Room.Number);
        Shell.Notify($"{r.Client?.FullName} est installé(e) en chambre {r.Room.Number}.");
        Shell.RefreshAlerts();
        return true;
    }

    public static bool CheckOut(int id)
    {
        using (var db = AppDbContext.CreateDefault())
        {
            var r = db.Reservations.Include(x => x.Payments).First(x => x.Id == id);
            if (r.Status != ReservationStatus.CheckedIn)
            {
                Ui.Warn($"Seul un client en séjour peut partir (statut actuel : « {r.Status.Label()} »).");
                return false;
            }
            if (r.Balance > 0 && Ui.Confirm($"Il reste {Labels.Money(r.Balance)} à régler. Encaisser maintenant ?"))
                Ui.Show(new PaymentDialog(r.Id));
        }

        using var db2 = AppDbContext.CreateDefault();
        var res = db2.Reservations.Include(x => x.Payments).Include(x => x.Room).Include(x => x.Client).First(x => x.Id == id);
        if (res.Balance > 0 && !Ui.Confirm($"Le solde de {Labels.Money(res.Balance)} n'est pas réglé. Enregistrer le départ malgré tout ?"))
            return false;

        res.Status = ReservationStatus.CheckedOut;
        res.Room!.Status = RoomStatus.Cleaning;
        db2.SaveChanges();
        Log.Information("{User} : départ de {Client} ({Reference}), solde {Balance}", Session.Name, res.Client?.FullName, res.Reference, res.Balance);
        Shell.Notify($"Départ enregistré. Chambre {res.Room.Number} à nettoyer.");
        Shell.RefreshAlerts();
        return true;
    }

    public static bool Cancel(int id)
    {
        using var db = AppDbContext.CreateDefault();
        var r = BookingService.LoadFull(db, id)!;
        if (!r.IsOpen)
        {
            Ui.Warn($"Cette réservation ne peut pas être annulée (statut « {r.Status.Label()} »).");
            return false;
        }
        if (!Ui.Confirm($"Annuler la réservation {r.Reference} de {r.Client?.FullName} ?")) return false;

        r.Status = ReservationStatus.Cancelled;
        db.SaveChanges();
        Log.Information("{User} : réservation {Reference} annulée", Session.Name, r.Reference);
        if (Ui.Confirm("Prévenir le client par email ?"))
            AppServices.SendInBackground(Notifications.Cancellation(r));
        Shell.RefreshAlerts();
        return true;
    }

    public static void SaveVoucher(int id)
    {
        using var db = AppDbContext.CreateDefault();
        var r = BookingService.LoadFull(db, id);
        if (r is null) return;

        var dialog = new SaveFileDialog
        {
            FileName = Voucher.FileName(r),
            Filter = "Document PDF (*.pdf)|*.pdf",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialog.ShowDialog() != true) return;

        File.WriteAllBytes(dialog.FileName, Voucher.Build(r));
        Log.Information("{User} : bon {Reference} enregistré dans {Path}", Session.Name, r.Reference, dialog.FileName);
        Shell.Notify($"Bon de réservation enregistré : {dialog.FileName}");
        Ui.Open(dialog.FileName);
    }

    public static void ShowQr(int id)
    {
        using var db = AppDbContext.CreateDefault();
        var r = BookingService.LoadFull(db, id);
        if (r is not null) Ui.Show(new QrWindow(r));
    }

    public static void SendConfirmation(int id)
    {
        using var db = AppDbContext.CreateDefault();
        var r = BookingService.LoadFull(db, id);
        if (r is null) return;
        AppServices.SendInBackground(Notifications.Confirmation(r));
    }

    public static bool AddPayment(int id)
    {
        var ok = Ui.Show(new PaymentDialog(id)) == true;
        if (ok) Shell.RefreshAlerts();
        return ok;
    }
}
