using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DarAtlas.Admin.Pages;

public partial class ReservationsPage : UserControl
{
    private readonly ListState _state = new(nameof(ReservationRow.CheckIn), descending: true);
    private bool _ready;

    public ReservationsPage()
    {
        InitializeComponent();
        StatusBox.ItemsSource = Ui.EnumChoices<ReservationStatus>("Tous");
        StatusBox.SelectedIndex = 0;
        SourceBox.ItemsSource = Ui.EnumChoices<ReservationSource>("Toutes");
        SourceBox.SelectedIndex = 0;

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
        var query = db.Reservations.AsNoTracking()
            .Include(r => r.Client).Include(r => r.Room!).ThenInclude(r => r.RoomType).Include(r => r.Payments)
            .AsQueryable();

        var term = SearchBox.Text.Trim().ToLower();
        if (term.Length > 0)
            query = query.Where(r => r.Reference.ToLower().Contains(term)
                                     || r.Client!.LastName.ToLower().Contains(term)
                                     || r.Client!.FirstName.ToLower().Contains(term)
                                     || r.Client!.Email.ToLower().Contains(term)
                                     || r.Room!.Number == term);

        // index 0 = "Tous", donc la valeur de l'énumération est index - 1
        if (StatusBox.SelectedIndex > 0)
        {
            var status = (ReservationStatus)(StatusBox.SelectedIndex - 1);
            query = query.Where(r => r.Status == status);
        }
        if (SourceBox.SelectedIndex > 0)
        {
            var source = (ReservationSource)(SourceBox.SelectedIndex - 1);
            query = query.Where(r => r.Source == source);
        }
        if (FromPicker.SelectedDate != null)
        {
            DateTime from = FromPicker.SelectedDate.Value.Date;
            query = query.Where(r => r.CheckOut > from);
        }
        if (ToPicker.SelectedDate != null)
        {
            DateTime to = ToPicker.SelectedDate.Value.Date;
            query = query.Where(r => r.CheckIn <= to);
        }

        List<ReservationRow> rows = query.AsSplitQuery().ToList().Select(ReservationRow.From).ToList();
        var page = _state.Apply(rows);
        ResultsGrid.ItemsSource = page.Items;
        Pager.Update(page);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        _state.Page = 1;
        Load();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _ready = false;
        SearchBox.Text = "";
        StatusBox.SelectedIndex = 0;
        SourceBox.SelectedIndex = 0;
        FromPicker.SelectedDate = null;
        ToPicker.SelectedDate = null;
        _ready = true;
        _state.Page = 1;
        Load();
    }

    private ReservationRow? Current()
    {
        if (ResultsGrid.SelectedItem is ReservationRow row) return row;
        Ui.Info("Sélectionnez d'abord une réservation dans la liste.");
        return null;
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (ReservationActions.Edit(null)) Load();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && ReservationActions.Edit(r.Id)) Load();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsGrid.SelectedItem is ReservationRow r && ReservationActions.Edit(r.Id)) Load();
    }

    private void CheckIn_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && ReservationActions.CheckIn(r.Id)) Load();
    }

    private void CheckOut_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && ReservationActions.CheckOut(r.Id)) Load();
    }

    private void Pay_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && ReservationActions.AddPayment(r.Id)) Load();
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null) ReservationActions.SaveVoucher(r.Id);
    }

    private void Qr_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null) ReservationActions.ShowQr(r.Id);
    }

    private void Mail_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null) ReservationActions.SendConfirmation(r.Id);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        var r = Current();
        if (r != null && ReservationActions.Cancel(r.Id)) Load();
    }
}
