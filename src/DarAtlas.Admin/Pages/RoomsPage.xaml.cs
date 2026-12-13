using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Pages;

public class RoomRow
{
    public int Id { get; init; }
    public string Number { get; init; } = "";
    public int Floor { get; init; }
    public string TypeName { get; init; } = "";
    public RoomStatus Status { get; init; }
    public string Tonight { get; init; } = "";
    public DateTime? NextArrival { get; init; }
    public string Notes { get; init; } = "";
}

public partial class RoomsPage : UserControl
{
    private const string AllTypes = "Tous les types";
    private readonly ListState _state = new(nameof(RoomRow.Number));
    private bool _ready;

    public RoomsPage()
    {
        InitializeComponent();
        using (var db = AppDbContext.CreateDefault())
        {
            var types = db.RoomTypes.OrderBy(t => t.BasePrice).Select(t => t.Name).ToList();
            types.Insert(0, AllTypes);
            TypeBox.ItemsSource = types;
            TypeBox.SelectedIndex = 0;
        }
        StatusBox.ItemsSource = Ui.EnumChoices<RoomStatus>("Tous");
        StatusBox.SelectedIndex = 0;

        Pager.State = _state;
        Pager.Changed += Load;
        GridSort.Attach(ResultsGrid, _state, Load);
        _ready = true;
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        if (!_ready) return;
        var today = DateTime.Today;
        using var db = AppDbContext.CreateDefault();
        var query = db.Rooms.AsNoTracking().Include(r => r.RoomType).AsQueryable();

        var term = SearchBox.Text.Trim();
        if (term.Length > 0) query = query.Where(r => r.Number.Contains(term));
        if (TypeBox.SelectedItem is string type && type != AllTypes) query = query.Where(r => r.RoomType!.Name == type);
        if (StatusBox.SelectedIndex > 0)
        {
            var status = (RoomStatus)(StatusBox.SelectedIndex - 1);
            query = query.Where(r => r.Status == status);
        }

        var rooms = query.ToList();
        var stays = db.Reservations.AsNoTracking().Include(r => r.Client)
            .Where(r => r.Status != ReservationStatus.Cancelled && r.Status != ReservationStatus.CheckedOut && r.CheckOut > today)
            .ToList();

        var rows = rooms.Select(r =>
        {
            var current = stays.FirstOrDefault(s => s.RoomId == r.Id && s.CheckIn <= today && s.CheckOut > today);
            var next = stays.Where(s => s.RoomId == r.Id && s.CheckIn > today).OrderBy(s => s.CheckIn).FirstOrDefault();
            return new RoomRow
            {
                Id = r.Id,
                Number = r.Number,
                Floor = r.Floor,
                TypeName = r.RoomType?.Name ?? "",
                Status = r.Status,
                Tonight = current is null ? "Libre" : $"{current.Client?.FullName} ({current.Status.Label().ToLower()})",
                NextArrival = next?.CheckIn,
                Notes = r.Notes
            };
        }).ToList();

        var page = _state.Apply(rows);
        ResultsGrid.ItemsSource = page.Items;
        Pager.Update(page);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _state.Page = 1;
        Load();
    }

    private RoomRow? Current()
    {
        if (ResultsGrid.SelectedItem is RoomRow row) return row;
        Ui.Info("Sélectionnez d'abord une chambre.");
        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new RoomDialog(null)) == true) Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && Ui.Show(new RoomDialog(r.Id)) == true) { Load(); Shell.RefreshAlerts(); }
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is RoomRow r && Ui.Show(new RoomDialog(r.Id)) == true) { Load(); Shell.RefreshAlerts(); }
    }

    private void Ready_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row == null) return;
        using var db = AppDbContext.CreateDefault();
        var room = db.Rooms.Find(row.Id)!;
        room.Status = RoomStatus.Available;
        db.SaveChanges();
        Log.Information("{User} : chambre {Room} marquée prête", Session.Name, room.Number);
        Shell.Notify($"Chambre {room.Number} prête à la vente.");
        Shell.RefreshAlerts();
        Load();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row == null) return;
        using var db = AppDbContext.CreateDefault();
        if (db.Reservations.Any(r => r.RoomId == row.Id))
        {
            Ui.Warn("Cette chambre a un historique de réservations : passez-la plutôt « Hors service ».");
            return;
        }
        if (!Ui.Confirm($"Supprimer la chambre {row.Number} ?")) return;
        db.Rooms.Remove(db.Rooms.Find(row.Id)!);
        db.SaveChanges();
        Log.Information("{User} : chambre {Room} supprimée", Session.Name, row.Number);
        Load();
    }
}
