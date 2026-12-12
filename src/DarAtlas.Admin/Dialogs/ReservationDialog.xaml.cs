using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class ReservationDialog : Window
{
    private readonly AppDbContext _db = AppDbContext.CreateDefault();
    private readonly Reservation _reservation;
    private readonly bool _isNew;
    private bool _loading = true;

    public ReservationDialog(int? id, int? roomId = null, DateTime? checkIn = null)
    {
        InitializeComponent();
        _isNew = id is null;

        if (id is int existing)
        {
            _reservation = _db.Reservations
                .Include(r => r.Room).Include(r => r.Payments).Include(r => r.Client)
                .First(r => r.Id == existing);
        }
        else
        {
            var start = (checkIn ?? DateTime.Today).Date;
            _reservation = new Reservation
            {
                CheckIn = start,
                CheckOut = start.AddDays(1),
                Adults = 2,
                Status = ReservationStatus.Confirmed,
                Source = ReservationSource.Desk
            };
        }

        ReloadClients();
        var types = _db.RoomTypes.Include(t => t.Rates).OrderBy(t => t.BasePrice).ToList();
        TypeBox.ItemsSource = types;
        StatusBox.ItemsSource = Ui.EnumChoices<ReservationStatus>();
        SourceBox.ItemsSource = Ui.EnumChoices<ReservationSource>();

        CheckInPicker.SelectedDate = _reservation.CheckIn;
        CheckOutPicker.SelectedDate = _reservation.CheckOut;
        AdultsBox.Text = _reservation.Adults.ToString();
        ChildrenBox.Text = _reservation.Children.ToString();
        RequestsBox.Text = _reservation.SpecialRequests;
        StatusBox.SelectedIndex = (int)_reservation.Status;
        SourceBox.SelectedIndex = (int)_reservation.Source;
        ClientBox.SelectedItem = (ClientBox.ItemsSource as List<Client>)?.FirstOrDefault(c => c.Id == _reservation.ClientId);

        var preselectedRoomId = _isNew ? roomId : _reservation.RoomId;
        if (preselectedRoomId is int rid)
        {
            var room = _db.Rooms.Find(rid);
            TypeBox.SelectedItem = types.FirstOrDefault(t => t.Id == room?.RoomTypeId);
        }

        if (_isNew)
        {
            Eyebrow.Text = "NOUVELLE RÉSERVATION";
            TitleText.Text = "Réserver une chambre";
            PaidText.Text = "";
        }
        else
        {
            Eyebrow.Text = $"RÉSERVATION {_reservation.Reference} · CRÉÉE PAR {_reservation.CreatedBy.ToUpper()}";
            TitleText.Text = _reservation.Client?.FullName ?? "Réservation";
            PaidText.Text = $"Déjà réglé : {Labels.Money(_reservation.Paid)}";
        }

        _loading = false;
        RefreshRooms(preselectedRoomId);
    }

    private void ReloadClients(int? select = null)
    {
        var clients = _db.Clients.AsNoTracking().OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToList();
        ClientBox.ItemsSource = clients;
        if (select is int id) ClientBox.SelectedItem = clients.FirstOrDefault(c => c.Id == id);
    }

    private void Stay_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        RefreshRooms((RoomBox.SelectedItem as Room)?.Id);
    }

    private void Room_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        UpdateQuote();
    }

    private void RefreshRooms(int? keepRoomId)
    {
        if (CheckInPicker.SelectedDate is not DateTime ci || CheckOutPicker.SelectedDate is not DateTime co || co <= ci)
        {
            RoomBox.ItemsSource = null;
            UpdateQuote();
            return;
        }

        var type = TypeBox.SelectedItem as RoomType;
        var free = Availability.FreeRooms(_db, ci, co, type?.Id, _isNew ? null : _reservation.Id)
            .Include(r => r.RoomType!).ThenInclude(t => t.Rates)
            .OrderBy(r => r.Number)
            .ToList();

        _loading = true;
        RoomBox.ItemsSource = free;
        RoomBox.SelectedItem = free.FirstOrDefault(r => r.Id == keepRoomId) ?? free.FirstOrDefault();
        _loading = false;
        RoomLabel.Text = free.Count == 0 ? "Aucune chambre libre sur ces dates" : $"Chambre libre sur ces dates ({free.Count})";
        UpdateQuote();
    }

    private void UpdateQuote()
    {
        var room = RoomBox.SelectedItem as Room;
        DateTime? checkIn = CheckInPicker.SelectedDate;
        DateTime? checkOut = CheckOutPicker.SelectedDate;

        if (room != null && room.RoomType != null && checkIn != null && checkOut != null && checkOut > checkIn)
        {
            RoomType type = room.RoomType;
            DateTime ci = checkIn.Value;
            DateTime co = checkOut.Value;
            var nights = Pricing.Breakdown(type, ci, co);
            QuoteText.Text = $"Total {Labels.Money(nights.Sum(n => n.Price))}";
            var distinct = nights.Select(n => n.Price).Distinct().ToList();
            QuoteDetail.Text = distinct.Count == 1
                ? $"{nights.Count} nuit(s) à {Labels.Money(distinct[0])}, {type.Name}, jusqu'à {type.Capacity} pers."
                : $"{nights.Count} nuits, tarifs de {Labels.Money(distinct.Min())} à {Labels.Money(distinct.Max())} selon la saison";
        }
        else
        {
            QuoteText.Text = "—";
            QuoteDetail.Text = "Choisissez des dates et une chambre.";
        }
    }

    private void NewClient_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ClientDialog(null);
        if (Ui.Show(dialog) == true) ReloadClients(dialog.SavedId);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ClientBox.SelectedItem is not Client client) throw new BookingException("Choisissez un client dans la liste (ou créez-le).");
            if (CheckInPicker.SelectedDate is not DateTime ci || CheckOutPicker.SelectedDate is not DateTime co)
                throw new BookingException("Indiquez les dates d'arrivée et de départ.");
            if (RoomBox.SelectedItem is not Room room) throw new BookingException("Aucune chambre sélectionnée.");
            if (!int.TryParse(AdultsBox.Text, out var adults) || !int.TryParse(ChildrenBox.Text, out var children) || children < 0)
                throw new BookingException("Nombre d'adultes ou d'enfants invalide.");

            BookingService.ValidateStay(ci, co, adults, children, room.RoomType!.Capacity, allowPast: true);
            if (!Availability.IsRoomFree(_db, room.Id, ci, co, _isNew ? null : _reservation.Id))
                throw new BookingException($"La chambre {room.Number} vient d'être prise sur ces dates.");

            var datesChanged = _isNew || _reservation.CheckIn != ci.Date || _reservation.CheckOut != co.Date || _reservation.RoomId != room.Id;
            _reservation.ClientId = client.Id;
            _reservation.RoomId = room.Id;
            _reservation.CheckIn = ci.Date;
            _reservation.CheckOut = co.Date;
            _reservation.Adults = adults;
            _reservation.Children = children;
            _reservation.Status = (ReservationStatus)StatusBox.SelectedIndex;
            _reservation.Source = (ReservationSource)SourceBox.SelectedIndex;
            _reservation.SpecialRequests = RequestsBox.Text.Trim();
            if (datesChanged) _reservation.TotalAmount = Pricing.Quote(room.RoomType, ci, co);

            if (_isNew)
            {
                _reservation.Reference = BookingService.UniqueReference(_db);
                _reservation.CreatedAt = DateTime.Now;
                _reservation.CreatedBy = Session.Name;
                _db.Reservations.Add(_reservation);
            }
            _db.SaveChanges();

            Log.Information("{User} : réservation {Reference} {Action} ({Client}, chambre {Room}, {CheckIn:d} → {CheckOut:d}, {Total})",
                Session.Name, _reservation.Reference, _isNew ? "créée" : "modifiée", client.FullName, room.Number, ci, co, _reservation.TotalAmount);
            Shell.Notify($"Réservation {_reservation.Reference} enregistrée.");

            if (_isNew && Ui.Confirm($"Réservation {_reservation.Reference} créée.\nEnvoyer la confirmation avec le bon PDF à {client.Email} ?"))
                ReservationActions.SendConfirmation(_reservation.Id);

            DialogResult = true;
        }
        catch (BookingException ex)
        {
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _db.Dispose();
        base.OnClosed(e);
    }
}
