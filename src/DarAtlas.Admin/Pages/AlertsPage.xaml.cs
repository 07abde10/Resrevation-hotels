using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Services;

namespace DarAtlas.Admin.Pages;

public partial class AlertsPage : UserControl
{
    public AlertsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        using var db = AppDbContext.CreateDefault();
        var alerts = AlertService.Compute(db);
        AlertList.ItemsSource = alerts;
        var urgent = alerts.Count(a => a.Level == AlertLevel.Urgent);
        var todo = alerts.Count(a => a.Level == AlertLevel.ToDo);
        SummaryText.Text = alerts.Count == 0
            ? "Rien à signaler."
            : $"{urgent} urgente(s), {todo} à traiter, {alerts.Count - urgent - todo} pour information.";
        Shell.RefreshAlerts();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Load();

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        int id = (int)button.Tag;   // l'id de la réservation est stocké dans Tag
        if (ReservationActions.Edit(id)) Load();
    }
}
