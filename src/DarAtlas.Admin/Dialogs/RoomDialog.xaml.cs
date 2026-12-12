using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class RoomDialog : Window
{
    private readonly int? _id;

    public RoomDialog(int? id)
    {
        InitializeComponent();
        _id = id;
        using var db = AppDbContext.CreateDefault();
        var types = db.RoomTypes.OrderBy(t => t.BasePrice).ToList();
        TypeBox.ItemsSource = types;
        StatusBox.ItemsSource = Ui.EnumChoices<RoomStatus>();
        StatusBox.SelectedIndex = (int)RoomStatus.Available;
        TypeBox.SelectedIndex = 0;

        if (id is null) return;
        var room = db.Rooms.Find(id)!;
        TitleText.Text = $"Chambre {room.Number}";
        NumberBox.Text = room.Number;
        FloorBox.Text = room.Floor.ToString();
        TypeBox.SelectedItem = types.FirstOrDefault(t => t.Id == room.RoomTypeId);
        StatusBox.SelectedIndex = (int)room.Status;
        NotesBox.Text = room.Notes;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var number = NumberBox.Text.Trim();
        if (number.Length == 0) { Fail("Le numéro est obligatoire."); return; }
        if (!int.TryParse(FloorBox.Text, out var floor) || floor < 0) { Fail("Étage invalide."); return; }
        if (TypeBox.SelectedItem is not RoomType type) { Fail("Choisissez un type."); return; }

        using var db = AppDbContext.CreateDefault();
        if (db.Rooms.Any(r => r.Number == number && r.Id != (_id ?? 0))) { Fail($"La chambre {number} existe déjà."); return; }

        var room = _id is int id ? db.Rooms.Find(id)! : new Room();
        if (_id is null) db.Rooms.Add(room);
        room.Number = number;
        room.Floor = floor;
        room.RoomTypeId = type.Id;
        room.Status = (RoomStatus)StatusBox.SelectedIndex;
        room.Notes = NotesBox.Text.Trim();
        db.SaveChanges();

        Log.Information("{User} : chambre {Number} {Action} ({Type}, {Status})", Session.Name, number, _id is null ? "créée" : "modifiée", type.Name, room.Status);
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
