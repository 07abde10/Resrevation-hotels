using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DarAtlas.Admin.Dialogs;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Admin.Pages;

public partial class PlanningPage : UserControl
{
    private const int Days = 14;
    private const double RowHeight = 40;
    private DateTime _start = DateTime.Today.AddDays(-1);
    private bool _syncing;

    private static readonly Brush ClosedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xD6, 0xCE, 0xC0)));
    private static readonly Brush WeekendBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0xEC, 0xE4, 0xD6)));

    public PlanningPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Render();
    }

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }

    private void Render()
    {
        _syncing = true;
        StartPicker.SelectedDate = _start;
        _syncing = false;

        var end = _start.AddDays(Days);
        using var db = AppDbContext.CreateDefault();
        var rooms = db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number).ToList();
        var stays = db.Reservations.AsNoTracking().Include(r => r.Client)
            .Where(r => r.Status != ReservationStatus.Cancelled && r.CheckIn < end && r.CheckOut > _start)
            .ToList();
        var closures = db.RoomClosures.AsNoTracking().Include(c => c.Room)
            .Where(c => c.EndDate >= _start && c.StartDate < end)
            .ToList();

        Board.Children.Clear();
        Board.RowDefinitions.Clear();
        Board.ColumnDefinitions.Clear();

        Board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        for (var i = 0; i < Days; i++)
            Board.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 58 });

        // header
        Board.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        for (var i = 0; i < Days; i++)
        {
            var d = _start.AddDays(i);
            var isToday = d == DateTime.Today;
            var header = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            header.Children.Add(new TextBlock
            {
                Text = d.ToString("ddd", Labels.French).TrimEnd('.'),
                FontSize = 11,
                Foreground = isToday ? Palette.Accent : Palette.Muted,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            header.Children.Add(new TextBlock
            {
                Text = d.ToString("d MMM", Labels.French),
                FontWeight = isToday ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = isToday ? Palette.Accent : Palette.Ink,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            var cell = new Border
            {
                Child = header,
                BorderBrush = isToday ? Palette.Accent : Palette.Ink,
                BorderThickness = new Thickness(0, 0, 0, isToday ? 2 : 1),
                Background = IsWeekend(d) ? WeekendBrush : Brushes.Transparent
            };
            Place(cell, 0, i + 1);
        }
        Place(new Border { BorderBrush = Palette.Ink, BorderThickness = new Thickness(0, 0, 0, 1) }, 0, 0);

        // rows
        for (var r = 0; r < rooms.Count; r++)
        {
            var room = rooms[r];
            var row = r + 1;
            Board.RowDefinitions.Add(new RowDefinition { Height = new GridLength(RowHeight) });

            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            var title = new TextBlock { FontWeight = FontWeights.SemiBold };
            title.Inlines.Add(new System.Windows.Documents.Run(room.Number));
            if (room.Status != RoomStatus.Available)
                title.Inlines.Add(new System.Windows.Documents.Run("  " + room.Status.Label()) { Foreground = Palette.Fore(room.Status), FontWeight = FontWeights.Normal, FontSize = 11 });
            label.Children.Add(title);
            label.Children.Add(new TextBlock { Text = room.RoomType?.Name, Foreground = Palette.Muted, FontSize = 11 });
            Place(new Border { Child = label, BorderBrush = Palette.Rule, BorderThickness = new Thickness(0, 0, 0, 1) }, row, 0);

            // empty day cells (clickable)
            for (var i = 0; i < Days; i++)
            {
                var day = _start.AddDays(i);
                var cell = new Border
                {
                    BorderBrush = Palette.Rule,
                    BorderThickness = new Thickness(1, 0, 0, 1),
                    Background = IsWeekend(day) ? WeekendBrush : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = $"Chambre {room.Number}, nuit du {Labels.Date(day)}"
                };
                var roomId = room.Id;
                cell.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ClickCount == 2 && ReservationActions.Edit(null, roomId, day)) Render();
                };
                Place(cell, row, i + 1);
            }

            // closures
            foreach (var c in closures.Where(c => c.RoomId == room.Id))
            {
                var from = Max(c.StartDate, _start);
                var to = Min(c.EndDate.AddDays(1), end);
                if (to <= from) continue;
                var block = new Border
                {
                    Background = ClosedBrush,
                    Margin = new Thickness(1, 6, 1, 6),
                    Child = new TextBlock { Text = "Fermée · " + c.Reason, Foreground = Palette.Ink, FontSize = 11, Margin = new Thickness(6, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                    ToolTip = $"{c.Reason}\n{Labels.Date(c.StartDate)} → {Labels.Date(c.EndDate)} inclus"
                };
                Place(block, row, (from - _start).Days + 1, (to - from).Days);
            }

            // stays
            foreach (var s in stays.Where(s => s.RoomId == room.Id))
            {
                var from = Max(s.CheckIn, _start);
                var to = Min(s.CheckOut, end);
                if (to <= from) continue;
                var startsHere = s.CheckIn >= _start;
                var block = new Border
                {
                    Background = Palette.Back(s.Status),
                    BorderBrush = Palette.Fore(s.Status),
                    BorderThickness = new Thickness(startsHere ? 3 : 0, 0, 0, 0),
                    Margin = new Thickness(startsHere ? 2 : 0, 5, 1, 5),
                    Cursor = Cursors.Hand,
                    ToolTip = $"{s.Reference} · {s.Client?.FullName}\n{Labels.Date(s.CheckIn)} → {Labels.Date(s.CheckOut)} ({s.Nights} nuits)\n{s.Status.Label()}",
                    Child = new TextBlock
                    {
                        Text = $"{s.Client?.LastName.ToUpperInvariant()} {s.Client?.FirstName}",
                        FontSize = 12,
                        Foreground = s.Status == ReservationStatus.CheckedOut ? Palette.Muted : Palette.Ink,
                        Margin = new Thickness(6, 0, 4, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    }
                };
                var id = s.Id;
                block.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    if (e.ClickCount == 2 && ReservationActions.Edit(id)) Render();
                };
                Place(block, row, (from - _start).Days + 1, (to - from).Days);
            }
        }

        var sellable = rooms.Count(r => r.Status != RoomStatus.OutOfService);
        var tonight = stays.Count(s => s.CheckIn <= DateTime.Today && s.CheckOut > DateTime.Today && s.Status != ReservationStatus.CheckedOut);
        SummaryText.Text = $"{rooms.Count} chambres, {sellable} vendables. Ce soir : {tonight} occupée(s), {Math.Max(0, sellable - tonight)} libre(s).";

        var today = DateTime.Today;
        ClosureList.ItemsSource = db.RoomClosures.AsNoTracking().Include(c => c.Room)
            .Where(c => c.EndDate >= today)
            .OrderBy(c => c.StartDate).ToList();
    }

    private void Place(UIElement element, int row, int column, int span = 1)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        if (span > 1) Grid.SetColumnSpan(element, span);
        Board.Children.Add(element);
    }

    private static bool IsWeekend(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private void Back_Click(object sender, RoutedEventArgs e) { _start = _start.AddDays(-7); Render(); }
    private void Forward_Click(object sender, RoutedEventArgs e) { _start = _start.AddDays(7); Render(); }
    private void Today_Click(object sender, RoutedEventArgs e) { _start = DateTime.Today.AddDays(-1); Render(); }

    private void StartPicker_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || StartPicker.SelectedDate is not DateTime d) return;
        _start = d.Date;
        Render();
    }

    private void AddClosure_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Show(new ClosureDialog()) == true)
        {
            Render();
            Shell.RefreshAlerts();
        }
    }

    private void RemoveClosure_Click(object sender, RoutedEventArgs e)
    {
        if (ClosureList.SelectedItem is not RoomClosure c)
        {
            Ui.Info("Sélectionnez une fermeture dans la liste.");
            return;
        }
        if (!Ui.Confirm($"Rouvrir la chambre {c.Room?.Number} à la vente ?")) return;
        using var db = AppDbContext.CreateDefault();
        db.RoomClosures.Remove(db.RoomClosures.Find(c.Id)!);
        db.SaveChanges();
        Log.Information("{User} : fermeture de la chambre {Room} supprimée", Session.Name, c.Room?.Number);
        Render();
    }
}
