using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class EmployeeDialog : Window
{
    private readonly int? _id;

    public EmployeeDialog(int? id)
    {
        InitializeComponent();
        _id = id;
        RoleBox.ItemsSource = Ui.EnumChoices<EmployeeRole>();
        RoleBox.SelectedIndex = (int)EmployeeRole.Reception;
        if (id is null) return;

        using var db = AppDbContext.CreateDefault();
        var emp = db.Employees.Find(id)!;
        TitleText.Text = emp.FullName;
        NameBox.Text = emp.FullName;
        UsernameBox.Text = emp.Username;
        EmailBox.Text = emp.Email;
        RoleBox.SelectedIndex = (int)emp.Role;
        ActiveBox.IsChecked = emp.IsActive;
        PasswordLabel.Text = "Nouveau mot de passe (laisser vide pour ne pas changer)";
        if (emp.Id == Session.User?.Id)
        {
            ActiveBox.IsEnabled = false;
            RoleBox.IsEnabled = false;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var username = UsernameBox.Text.Trim().ToLowerInvariant();
        var password = PasswordInput.Password;

        if (name.Length == 0 || username.Length == 0) { Fail("Le nom et l'identifiant sont obligatoires."); return; }
        if (username.Any(char.IsWhiteSpace)) { Fail("L'identifiant ne doit pas contenir d'espace."); return; }
        if (_id is null && password.Length < 6) { Fail("Mot de passe de 6 caractères minimum."); return; }
        if (_id is not null && password.Length is > 0 and < 6) { Fail("Mot de passe de 6 caractères minimum."); return; }

        using var db = AppDbContext.CreateDefault();
        if (db.Employees.Any(x => x.Username == username && x.Id != (_id ?? 0))) { Fail("Cet identifiant est déjà pris."); return; }

        var emp = _id is int id ? db.Employees.Find(id)! : new Employee { CreatedAt = DateTime.Now };
        if (_id is null) db.Employees.Add(emp);
        emp.FullName = name;
        emp.Username = username;
        emp.Email = EmailBox.Text.Trim();
        emp.Role = (EmployeeRole)RoleBox.SelectedIndex;
        emp.IsActive = ActiveBox.IsChecked == true;
        if (password.Length > 0) emp.PasswordHash = PasswordHasher.Hash(password);
        db.SaveChanges();

        Log.Information("{User} : compte {Username} {Action} (rôle {Role})", Session.Name, username, _id is null ? "créé" : "modifié", emp.Role);
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
