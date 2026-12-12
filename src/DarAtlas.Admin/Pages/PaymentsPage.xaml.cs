using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Pages;

public class PaymentRow
{
    public int Id { get; init; }
    public DateTime PaidAt { get; init; }
    public string Reservation { get; init; } = "";
    public string Client { get; init; } = "";
    public PaymentMethod Method { get; init; }
    public string Reference { get; init; } = "";
    public string ReceivedBy { get; init; } = "";
    public decimal Amount { get; init; }
}

public partial class PaymentsPage : UserControl
{
    private readonly ListState _state = new(nameof(PaymentRow.PaidAt), descending: true);
    private bool _ready;

    public PaymentsPage()
    {
        InitializeComponent();
        MethodBox.ItemsSource = Ui.EnumChoices<PaymentMethod>("Tous");
        MethodBox.SelectedIndex = 0;
        FromPicker.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DeleteButton.IsEnabled = Session.CanManage;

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
        var query = db.Payments.AsNoTracking().Include(p => p.Reservation!).ThenInclude(r => r.Client).AsQueryable();

        var term = SearchBox.Text.Trim().ToLower();
        if (term.Length > 0)
            query = query.Where(p => p.Reservation!.Reference.ToLower().Contains(term)
                                     || p.Reservation.Client!.LastName.ToLower().Contains(term)
                                     || p.Reference.ToLower().Contains(term));
        if (MethodBox.SelectedIndex > 0)
        {
            var method = (PaymentMethod)(MethodBox.SelectedIndex - 1);
            query = query.Where(p => p.Method == method);
        }
        if (FromPicker.SelectedDate != null)
        {
            DateTime from = FromPicker.SelectedDate.Value.Date;
            query = query.Where(p => p.PaidAt >= from);
        }
        if (ToPicker.SelectedDate != null)
        {
            DateTime to = ToPicker.SelectedDate.Value.Date.AddDays(1);
            query = query.Where(p => p.PaidAt < to);
        }

        List<PaymentRow> rows = query.ToList().Select(p => new PaymentRow
        {
            Id = p.Id,
            PaidAt = p.PaidAt,
            Reservation = p.Reservation?.Reference ?? "",
            Client = p.Reservation?.Client?.FullName ?? "",
            Method = p.Method,
            Reference = p.Reference,
            ReceivedBy = p.ReceivedBy,
            Amount = p.Amount
        }).ToList();

        TotalText.Text = $"Total : {Labels.Money(rows.Sum(r => r.Amount))}";
        var page = _state.Apply(rows);
        ResultsGrid.ItemsSource = page.Items;
        Pager.Update(page);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _state.Page = 1;
        Load();
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new PaymentDialog(null)) == true)
        {
            Load();
            Shell.RefreshAlerts();
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is not PaymentRow row)
        {
            Ui.Info("Sélectionnez d'abord un paiement.");
            return;
        }
        if (!Ui.Confirm($"Supprimer le paiement de {Labels.Money(row.Amount)} ({row.Reservation}) ? Cette opération est journalisée.")) return;
        using var db = AppDbContext.CreateDefault();
        db.Payments.Remove(db.Payments.Find(row.Id)!);
        db.SaveChanges();
        Log.Warning("{User} : paiement {Id} de {Amount} sur {Reservation} supprimé", Session.Name, row.Id, row.Amount, row.Reservation);
        Shell.RefreshAlerts();
        Load();
    }
}
