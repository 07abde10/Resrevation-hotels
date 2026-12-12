using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Admin.Pages;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Services;
using Serilog;

namespace DarAtlas.Admin;

public partial class MainWindow : Window
{
    private bool _loggingOut;

    public MainWindow()
    {
        InitializeComponent();
        Application.Current.MainWindow = this;

        TodayText.Text = Labels.LongDate(DateTime.Today);
        UserName.Text = Session.Name;
        UserRole.Text = Session.User?.Role.Label() ?? "";
        StaffNav.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

        Shell.Notified += OnNotified;
        Shell.AlertsChanged += RefreshAlertBadge;

        Loaded += (_, _) =>
        {
            FirstNav.IsChecked = true;
            RefreshAlertBadge();
        };
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        var item = (RadioButton)sender;
        string tag = (string)item.Tag;
        Host.Content = tag switch
        {
            "dashboard" => new DashboardPage(),
            "reservations" => new ReservationsPage(),
            "planning" => new PlanningPage(),
            "payments" => new PaymentsPage(),
            "clients" => new ClientsPage(),
            "rooms" => new RoomsPage(),
            "types" => new RoomTypesPage(),
            "alerts" => new AlertsPage(),
            "notifications" => new NotificationsPage(),
            "data" => new DataPage(),
            "staff" => new EmployeesPage(),
            _ => Host.Content
        };
        RefreshAlertBadge();
    }

    private void OnNotified(string text) =>
        Dispatcher.Invoke(() => StatusText.Text = $"{DateTime.Now:HH:mm}  ·  {text}");

    private void RefreshAlertBadge()
    {
        try
        {
            using var db = AppDbContext.CreateDefault();
            var count = AlertService.CountImportant(db);
            AlertCount.Text = count.ToString();
            AlertBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Calcul des alertes impossible");
        }
    }

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        Log.Information("Déconnexion de {Name}", Session.Name);
        Session.User = null;
        _loggingOut = true;
        new LoginWindow().Show();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        Shell.Notified -= OnNotified;
        Shell.AlertsChanged -= RefreshAlertBadge;
        base.OnClosed(e);
        if (!_loggingOut) Application.Current.Shutdown();
    }
}
