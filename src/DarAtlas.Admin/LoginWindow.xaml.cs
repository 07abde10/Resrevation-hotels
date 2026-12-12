using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Services;
using Serilog;

namespace DarAtlas.Admin;

public partial class LoginWindow : Window
{
    private bool _loggedIn;

    public LoginWindow()
    {
        InitializeComponent();
        Picture.Source = new ImagePathConverter().Convert("maison.jpg", typeof(object), null, System.Globalization.CultureInfo.CurrentCulture) as System.Windows.Media.ImageSource;
        Loaded += (_, _) => UsernameBox.Focus();
    }

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameBox.Text.Trim().ToLowerInvariant();
        var password = PasswordInput.Password;
        if (username.Length == 0 || password.Length == 0)
        {
            ShowError("Saisissez votre identifiant et votre mot de passe.");
            return;
        }

        using var db = AppDbContext.CreateDefault();
        var employee = db.Employees.FirstOrDefault(x => x.Username == username);
        if (employee is null || !PasswordHasher.Verify(password, employee.PasswordHash))
        {
            Log.Warning("Échec de connexion au back-office pour {Username}", username);
            ShowError("Identifiant ou mot de passe incorrect.");
            PasswordInput.Clear();
            PasswordInput.Focus();
            return;
        }
        if (!employee.IsActive)
        {
            Log.Warning("Connexion refusée : compte désactivé {Username}", username);
            ShowError("Ce compte a été désactivé. Voyez avec la direction.");
            return;
        }

        employee.LastLoginAt = DateTime.Now;
        db.SaveChanges();
        Session.User = employee;
        Log.Information("Connexion de {Name} ({Role})", employee.FullName, employee.Role);

        _loggedIn = true;
        new MainWindow().Show();
        Close();
    }

    private void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorText.Visibility = Visibility.Visible;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (!_loggedIn) Application.Current.Shutdown();
    }
}
