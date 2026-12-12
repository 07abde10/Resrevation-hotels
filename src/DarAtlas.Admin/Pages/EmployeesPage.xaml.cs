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

public class EmployeeRow
{
    public int Id { get; init; }
    public string FullName { get; init; } = "";
    public string Username { get; init; } = "";
    public string Email { get; init; } = "";
    public EmployeeRole Role { get; init; }
    public bool IsActive { get; init; }
    public DateTime? LastLoginAt { get; init; }
    public string ActiveLabel => IsActive ? "Actif" : "Désactivé";
}

public partial class EmployeesPage : UserControl
{
    private readonly ListState _state = new(nameof(EmployeeRow.FullName));
    private bool _ready;

    public EmployeesPage()
    {
        InitializeComponent();
        RoleBox.ItemsSource = Ui.EnumChoices<EmployeeRole>("Tous");
        RoleBox.SelectedIndex = 0;
        Pager.State = _state;
        Pager.Changed += Load;
        GridSort.Attach(ResultsGrid, _state, Load);
        _ready = true;
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        if (!_ready) return;
        using var db = AppDbContext.CreateDefault();
        var query = db.Employees.AsNoTracking().AsQueryable();
        var term = SearchBox.Text.Trim().ToLower();
        if (term.Length > 0)
            query = query.Where(e => e.FullName.ToLower().Contains(term) || e.Username.Contains(term) || e.Email.ToLower().Contains(term));
        if (RoleBox.SelectedIndex > 0)
        {
            var role = (EmployeeRole)(RoleBox.SelectedIndex - 1);
            query = query.Where(e => e.Role == role);
        }

        List<EmployeeRow> rows = query.ToList().Select(e => new EmployeeRow
        {
            Id = e.Id, FullName = e.FullName, Username = e.Username, Email = e.Email,
            Role = e.Role, IsActive = e.IsActive, LastLoginAt = e.LastLoginAt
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

    private EmployeeRow? Current()
    {
        if (ResultsGrid.SelectedItem is EmployeeRow row) return row;
        Ui.Info("Sélectionnez d'abord une personne.");
        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new EmployeeDialog(null)) == true) Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row != null && Ui.Show(new EmployeeDialog(row.Id)) == true) Load();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is EmployeeRow row && Ui.Show(new EmployeeDialog(row.Id)) == true) Load();
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row == null) return;
        if (row.Id == Session.User?.Id)
        {
            Ui.Warn("Vous ne pouvez pas désactiver votre propre compte.");
            return;
        }
        using var db = AppDbContext.CreateDefault();
        var emp = db.Employees.Find(row.Id)!;
        emp.IsActive = !emp.IsActive;
        db.SaveChanges();
        Log.Information("{User} : compte {Username} {State}", Session.Name, emp.Username, emp.IsActive ? "réactivé" : "désactivé");
        Load();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var row = Current();
        if (row == null) return;
        if (row.Id == Session.User?.Id)
        {
            Ui.Warn("Vous ne pouvez pas supprimer votre propre compte.");
            return;
        }
        using var db = AppDbContext.CreateDefault();
        if (row.Role == EmployeeRole.Admin && db.Employees.Count(x => x.Role == EmployeeRole.Admin && x.IsActive) <= 1)
        {
            Ui.Warn("Il doit rester au moins un administrateur actif.");
            return;
        }
        if (!Ui.Confirm($"Supprimer le compte de {row.FullName} ? Préférez « désactiver » pour garder une trace.")) return;
        db.Employees.Remove(db.Employees.Find(row.Id)!);
        db.SaveChanges();
        Log.Warning("{User} : compte {Username} supprimé", Session.Name, row.Username);
        Load();
    }
}
