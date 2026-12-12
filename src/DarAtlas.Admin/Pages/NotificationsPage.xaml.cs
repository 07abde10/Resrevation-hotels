using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Admin.Pages;

public partial class NotificationsPage : UserControl
{
    private const string All = "Tous";
    private readonly ListState _state = new(nameof(EmailLog.CreatedAt), descending: true);
    private bool _ready;

    public NotificationsPage()
    {
        InitializeComponent();
        ModeText.Text = AppServices.Mailer.ModeDescription;
        StatusBox.ItemsSource = new[] { All, "Envoyé", "Boîte locale", "Échec" };
        StatusBox.SelectedIndex = 0;
        TestBox.Text = Session.User?.Email ?? "";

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
        var query = db.EmailLogs.AsNoTracking().AsQueryable();
        var term = SearchBox.Text.Trim().ToLower();
        if (term.Length > 0) query = query.Where(l => l.To.ToLower().Contains(term) || l.Subject.ToLower().Contains(term));
        if (StatusBox.SelectedIndex > 0)
        {
            string status = (string)StatusBox.SelectedItem;
            query = query.Where(l => l.Status == status);
        }

        var page = _state.Apply(query.ToList());
        ResultsGrid.ItemsSource = page.Items;
        Pager.Update(page);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _state.Page = 1;
        Load();
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Load();

    private void Outbox_Click(object sender, RoutedEventArgs e)
    {
        AppPaths.Ensure();
        Ui.Open(AppPaths.OutboxDir);
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        var to = TestBox.Text.Trim();
        if (!to.Contains('@'))
        {
            Ui.Warn("Saisissez une adresse email valide.");
            return;
        }
        var button = (Button)sender;
        button.IsEnabled = false;
        Shell.Notify($"Envoi du test à {to}…");
        var ok = await AppServices.Mailer.SendAsync(Notifications.Test(to));
        button.IsEnabled = true;
        Shell.Notify(ok ? $"Test envoyé à {to}." : "Le test a échoué, voir la colonne Erreur.");
        Load();
    }
}
