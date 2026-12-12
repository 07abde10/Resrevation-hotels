using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Pages;

public class RoomTypeRow
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string ShortDescription { get; init; } = "";
    public string? Cover { get; init; }
    public int Capacity { get; init; }
    public int AreaM2 { get; init; }
    public decimal BasePrice { get; init; }
    public int Rooms { get; init; }
    public int Photos { get; init; }
    public int Rates { get; init; }
}

public partial class RoomTypesPage : UserControl
{
    private readonly ListState _state = new(nameof(RoomTypeRow.BasePrice)) { PageSize = 100 };

    public RoomTypesPage()
    {
        InitializeComponent();
        GridSort.Attach(ResultsGrid, _state, Load);
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        var today = DateTime.Today;
        using var db = AppDbContext.CreateDefault();
        var rows = db.RoomTypes.AsNoTracking()
            .Include(t => t.Images).Include(t => t.Rates).Include(t => t.Rooms)
            .AsSplitQuery()
            .ToList()
            .Select(t => new RoomTypeRow
            {
                Id = t.Id,
                Name = t.Name,
                ShortDescription = t.ShortDescription,
                Cover = t.CoverFile,
                Capacity = t.Capacity,
                AreaM2 = t.AreaM2,
                BasePrice = t.BasePrice,
                Rooms = t.Rooms.Count,
                Photos = t.Images.Count,
                Rates = t.Rates.Count(r => r.EndDate >= today)
            }).ToList();
        ResultsGrid.ItemsSource = _state.Apply(rows).Items;
    }

    private RoomTypeRow? Current()
    {
        if (ResultsGrid.SelectedItem is RoomTypeRow row) return row;
        Ui.Info("Sélectionnez d'abord un type de chambre.");
        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new RoomTypeDialog(null)) == true) Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var t = Current();
        if (t != null && Ui.Show(new RoomTypeDialog(t.Id)) == true) Load();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is RoomTypeRow t && Ui.Show(new RoomTypeDialog(t.Id)) == true) Load();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row == null) return;
        if (row.Rooms > 0)
        {
            Ui.Warn($"{row.Rooms} chambre(s) utilisent ce type. Changez-les de type avant de le supprimer.");
            return;
        }
        if (!Ui.Confirm($"Supprimer le type « {row.Name} », ses photos et ses tarifs ?")) return;

        using var db = AppDbContext.CreateDefault();
        var type = db.RoomTypes.Include(t => t.Images).First(t => t.Id == row.Id);
        var files = type.Images.Select(i => i.FileName).ToList();
        db.RoomTypes.Remove(type);
        db.SaveChanges();
        foreach (var f in files)
        {
            var stillUsed = db.RoomImages.Any(i => i.FileName == f);
            var path = Path.Combine(AppPaths.ImagesDir, f);
            if (!stillUsed && File.Exists(path))
            {
                try { File.Delete(path); } catch (IOException) { /* in use, left for later */ }
            }
        }
        Log.Information("{User} : type de chambre {Name} supprimé", Session.Name, row.Name);
        Load();
    }
}
