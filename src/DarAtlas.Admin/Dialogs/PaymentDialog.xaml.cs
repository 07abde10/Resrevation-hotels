using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class PaymentDialog : Window
{
    private record Option(int Id, string Reference, string Label, decimal Total, decimal Paid)
    {
        public decimal Balance => Total - Paid;
    }

    public PaymentDialog(int? reservationId)
    {
        InitializeComponent();
        MethodBox.ItemsSource = Ui.EnumChoices<PaymentMethod>();
        MethodBox.SelectedIndex = (int)PaymentMethod.Cash;
        PaidDatePicker.SelectedDate = DateTime.Today;

        using var db = AppDbContext.CreateDefault();
        var since = DateTime.Today.AddDays(-30);
        var wanted = reservationId ?? 0;
        var options = db.Reservations.AsNoTracking()
            .Include(r => r.Client).Include(r => r.Payments).Include(r => r.Room)
            .Where(r => r.Status != ReservationStatus.Cancelled && (r.Id == wanted || r.CheckOut >= since))
            .ToList()
            .Where(r => r.Balance > 0 || r.Id == reservationId)
            .OrderBy(r => r.CheckIn)
            .Select(r => new Option(r.Id, r.Reference,
                $"{r.Reference}  ·  {r.Client?.LastName.ToUpperInvariant()} {r.Client?.FirstName}  ·  ch. {r.Room?.Number}  ·  reste {Labels.Money(r.Balance)}",
                r.TotalAmount, r.Paid))
            .ToList();
        ReservationBox.ItemsSource = options;
        if (reservationId is int id)
        {
            ReservationBox.SelectedItem = options.FirstOrDefault(o => o.Id == id);
            ReservationBox.IsEnabled = false;
        }
    }

    private void Reservation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ReservationBox.SelectedItem is not Option o)
        {
            BalanceText.Text = "";
            return;
        }
        BalanceText.Text = $"Séjour {Labels.Money(o.Total)}, déjà réglé {Labels.Money(o.Paid)}, reste {Labels.Money(o.Balance)}.";
        AmountBox.Text = Math.Max(0, o.Balance).ToString("0.##", CultureInfo.CurrentCulture);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (ReservationBox.SelectedItem is not Option o) { Fail("Choisissez une réservation."); return; }
        var text = AmountBox.Text.Replace(" ", "");
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) &&
            !decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
        {
            Fail("Montant invalide.");
            return;
        }
        if (amount <= 0) { Fail("Le montant doit être positif."); return; }
        if (amount > o.Balance && !Ui.Confirm($"Le montant dépasse le solde ({Labels.Money(o.Balance)}). Enregistrer quand même ?")) return;

        var date = (PaidDatePicker.SelectedDate ?? DateTime.Today).Date;
        var paidAt = date == DateTime.Today ? DateTime.Now : date.AddHours(12);

        using var db = AppDbContext.CreateDefault();
        db.Payments.Add(new Payment
        {
            ReservationId = o.Id,
            Amount = amount,
            Method = (PaymentMethod)MethodBox.SelectedIndex,
            PaidAt = paidAt,
            Reference = ReferenceBox.Text.Trim(),
            ReceivedBy = Session.Name
        });
        db.SaveChanges();

        Log.Information("{User} : paiement de {Amount} ({Method}) sur {Reference}", Session.Name, amount, MethodBox.Text, o.Reference);
        Shell.Notify($"{Labels.Money(amount)} encaissés sur {o.Reference}.");
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
