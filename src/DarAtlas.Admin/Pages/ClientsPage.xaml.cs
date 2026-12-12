using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Pages;

public class ClientRow
{
    public int Id { get; init; }
    public string LastName { get; init; } = "";
    public string FirstName { get; init; } = "";
    public string Email { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Country { get; init; } = "";
    public int Stays { get; init; }
    public DateTime? LastStay { get; init; }
    public decimal Spent { get; init; }
    public bool HasWebAccount { get; init; }
    public string WebLabel => HasWebAccount ? "Oui" : "";
}

public partial class ClientsPage : UserControl
{
    private const string AllCountries = "Tous les pays";
    private readonly ListState _state = new(nameof(ClientRow.LastName));
    private bool _ready;

    public ClientsPage()
    {
        InitializeComponent();
        Pager.State = _state;
        Pager.Changed += Load;
        GridSort.Attach(ResultsGrid, _state, Load);
        LoadCountries();
        _ready = true;
        Loaded += (_, _) => Load();
    }

    private void LoadCountries()
    {
        using var db = AppDbContext.CreateDefault();
        var countries = db.Clients.Select(c => c.Country).Distinct().OrderBy(c => c).ToList();
        countries.Insert(0, AllCountries);
        CountryBox.ItemsSource = countries;
        CountryBox.SelectedIndex = 0;
    }

    private void Load()
    {
        if (!_ready) return;
        using var db = AppDbContext.CreateDefault();
        var query = db.Clients.AsNoTracking().AsQueryable();

        var term = SearchBox.Text.Trim().ToLower();
        if (term.Length > 0)
            query = query.Where(c => c.LastName.ToLower().Contains(term) || c.FirstName.ToLower().Contains(term)
                                     || c.Email.ToLower().Contains(term) || c.Phone.Contains(term) || c.IdNumber.ToLower().Contains(term));
        if (CountryBox.SelectedItem is string country && country != AllCountries)
            query = query.Where(c => c.Country == country);
        if (WebOnly.IsChecked == true)
            query = query.Where(c => c.PasswordHash != null);

        var rows = query
            .Select(c => new
            {
                c.Id, c.LastName, c.FirstName, c.Email, c.Phone, c.Country, c.PasswordHash,
                Stays = c.Reservations.Count(r => r.Status != ReservationStatus.Cancelled),
                LastStay = c.Reservations.Where(r => r.Status != ReservationStatus.Cancelled).Max(r => (DateTime?)r.CheckIn),
                Spent = c.Reservations.Where(r => r.Status == ReservationStatus.CheckedOut).Select(r => r.TotalAmount).ToList()
            })
            .ToList()
            .Select(c => new ClientRow
            {
                Id = c.Id, LastName = c.LastName, FirstName = c.FirstName, Email = c.Email, Phone = c.Phone, Country = c.Country,
                Stays = c.Stays, LastStay = c.LastStay, Spent = c.Spent.Sum(), HasWebAccount = !string.IsNullOrEmpty(c.PasswordHash)
            })
            .ToList();

        var page = _state.Apply(rows);
        ResultsGrid.ItemsSource = page.Items;
        Pager.Update(page);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _state.Page = 1;
        Load();
    }

    private ClientRow? Current()
    {
        if (ResultsGrid.SelectedItem is ClientRow row) return row;
        Ui.Info("Sélectionnez d'abord un client.");
        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new ClientDialog(null)) == true) Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var c = Current();
        if (c != null && Ui.Show(new ClientDialog(c.Id)) == true) Load();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is ClientRow c && Ui.Show(new ClientDialog(c.Id)) == true) Load();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var c = Current();
        if (c == null) return;
        using var db = AppDbContext.CreateDefault();
        if (db.Reservations.Any(r => r.ClientId == c.Id))
        {
            Ui.Warn("Ce client a des réservations : il ne peut pas être supprimé (l'historique comptable doit être conservé).");
            return;
        }
        if (!Ui.Confirm($"Supprimer définitivement {c.FirstName} {c.LastName} ?")) return;
        db.Clients.Remove(db.Clients.Find(c.Id)!);
        db.SaveChanges();
        Log.Information("{User} : client {Email} supprimé", Session.Name, c.Email);
        Shell.Notify($"Client {c.FirstName} {c.LastName} supprimé.");
        Load();
    }
}
