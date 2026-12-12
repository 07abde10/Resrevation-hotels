using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class ClosureDialog : Window
{
    public ClosureDialog()
    {
        InitializeComponent();
        using var db = AppDbContext.CreateDefault();
        RoomBox.ItemsSource = db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number).ToList();
        RoomBox.SelectedIndex = 0;
        StartPicker.SelectedDate = DateTime.Today;
        EndPicker.SelectedDate = DateTime.Today.AddDays(2);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (RoomBox.SelectedItem is not Room room) { Fail("Choisissez une chambre."); return; }
        if (StartPicker.SelectedDate is not DateTime start || EndPicker.SelectedDate is not DateTime end || end < start)
        {
            Fail("Les dates ne sont pas cohérentes.");
            return;
        }
        var reason = ReasonBox.Text.Trim();
        if (reason.Length == 0) { Fail("Indiquez un motif."); return; }

        using var db = AppDbContext.CreateDefault();
        var conflicts = db.Reservations.AsNoTracking().Include(r => r.Client)
            .Where(r => r.RoomId == room.Id && r.Status != ReservationStatus.Cancelled && r.Status != ReservationStatus.CheckedOut
                        && r.CheckIn <= end.Date && r.CheckOut > start.Date)
            .ToList();
        if (conflicts.Count > 0)
        {
            var list = string.Join("\n", conflicts.Select(c => $"  {c.Reference} · {c.Client?.FullName} · {c.CheckIn:dd/MM} → {c.CheckOut:dd/MM}"));
            if (!Ui.Confirm($"Des clients sont déjà prévus dans cette chambre :\n{list}\n\nIl faudra les déplacer. Fermer quand même ?"))
                return;
        }

        db.RoomClosures.Add(new RoomClosure { RoomId = room.Id, StartDate = start.Date, EndDate = end.Date, Reason = reason });
        db.SaveChanges();
        Log.Information("{User} : chambre {Room} fermée du {Start:d} au {End:d} ({Reason})", Session.Name, room.Number, start, end, reason);
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
