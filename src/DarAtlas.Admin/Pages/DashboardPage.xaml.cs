using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Admin.Pages;

public partial class DashboardPage : UserControl
{
    public DashboardPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        var today = DateTime.Today;
        DateText.Text = Labels.LongDate(today).ToUpper(Labels.French);

        using var db = AppDbContext.CreateDefault();
        var rooms = db.Rooms.AsNoTracking().ToList();
        var sellable = Math.Max(1, rooms.Count(r => r.Status != RoomStatus.OutOfService));
        var horizon = today.AddDays(14);

        var live = db.Reservations.AsNoTracking()
            .Include(r => r.Client).Include(r => r.Room!).ThenInclude(r => r.RoomType).Include(r => r.Payments)
            .Where(r => r.Status != ReservationStatus.Cancelled && r.CheckIn <= horizon && r.CheckOut >= today)
            .AsSplitQuery()
            .ToList();

        bool Sleeps(Reservation r, DateTime night) =>
            r.CheckIn <= night && r.CheckOut > night && r.Status != ReservationStatus.CheckedOut;

        // occupancy tonight
        var tonight = live.Count(r => Sleeps(r, today));
        OccupancyText.Text = $"{tonight * 100 / sellable} %";
        OccupancySub.Text = $"{tonight} chambres sur {sellable} vendables";

        // arrivals / departures
        var arrivals = live.Where(r => r.CheckIn == today && (r.IsOpen || r.Status == ReservationStatus.CheckedIn))
            .OrderBy(r => r.Status).ThenBy(r => r.Room?.Number).Select(ReservationRow.From).ToList();
        ArrivalsGrid.ItemsSource = arrivals;
        ArrivalsEmpty.Visibility = arrivals.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ArrivalsText.Text = arrivals.Count.ToString();
        var installed = arrivals.Count(a => a.Status == ReservationStatus.CheckedIn);
        ArrivalsSub.Text = arrivals.Count == 0 ? "aucune prévue" : $"{installed} déjà installée(s)";

        var departures = live.Where(r => r.CheckOut == today && r.Status is ReservationStatus.CheckedIn or ReservationStatus.CheckedOut)
            .OrderByDescending(r => r.Status == ReservationStatus.CheckedIn).ThenBy(r => r.Room?.Number).Select(ReservationRow.From).ToList();
        DeparturesGrid.ItemsSource = departures;
        DeparturesEmpty.Visibility = departures.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DeparturesText.Text = departures.Count.ToString();
        var gone = departures.Count(d => d.Status == ReservationStatus.CheckedOut);
        DeparturesSub.Text = departures.Count == 0 ? "aucun prévu" : $"{gone} déjà parti(s)";

        // money
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var sixMonthsAgo = monthStart.AddMonths(-5);
        var payments = db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= sixMonthsAgo.AddMonths(-1))
            .Select(p => new { p.PaidAt, p.Amount })
            .ToList();
        var thisMonth = payments.Where(p => p.PaidAt >= monthStart).Sum(p => p.Amount);
        var lastMonthSameDay = payments.Where(p => p.PaidAt >= monthStart.AddMonths(-1) && p.PaidAt < today.AddMonths(-1).AddDays(1)).Sum(p => p.Amount);
        MonthText.Text = Labels.Money(thisMonth);
        MonthSub.Text = $"{Labels.Money(lastMonthSameDay)} à la même date le mois dernier";

        var inHouse = live.Where(r => r.Status == ReservationStatus.CheckedIn).ToList();
        DueText.Text = Labels.Money(inHouse.Sum(r => Math.Max(0, r.Balance)));
        DueSub.Text = $"sur {inHouse.Count} séjour(s) en cours";

        // charts
        var months = Enumerable.Range(0, 6).Select(i => sixMonthsAgo.AddMonths(i)).ToList();
        RevenueChart.SetData(
            months.Select(m => (m.ToString("MMM", Labels.French),
                (double)payments.Where(p => p.PaidAt >= m && p.PaidAt < m.AddMonths(1)).Sum(p => p.Amount) / 1000.0)).ToList(),
            v => v.ToString("N0", Labels.French));

        var nights = Enumerable.Range(0, 14).Select(i => today.AddDays(i)).ToList();
        OccupancyChart.SetData(
            nights.Select(n => (n.ToString("ddd d", Labels.French), live.Count(r => Sleeps(r, n)) * 100.0 / sellable)).ToList(),
            v => $"{v:0}",
            0);
    }

    private ReservationRow? Selected(DataGrid grid, string what)
    {
        if (grid.SelectedItem is ReservationRow row) return row;
        if (grid.Items.Count == 1) return grid.Items[0] as ReservationRow;
        Ui.Info($"Sélectionnez d'abord {what} dans la liste.");
        return null;
    }

    private void CheckIn_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected(ArrivalsGrid, "une arrivée");
        if (row is not null && ReservationActions.CheckIn(row.Id)) Load();
    }

    private void CheckOut_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected(DeparturesGrid, "un départ");
        if (row is not null && ReservationActions.CheckOut(row.Id)) Load();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        var grid = (DataGrid)sender;
        var row = grid.SelectedItem as ReservationRow;
        if (row != null && ReservationActions.Edit(row.Id)) Load();
    }
}
