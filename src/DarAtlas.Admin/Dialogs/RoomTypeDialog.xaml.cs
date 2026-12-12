using System.Globalization;
using System.IO;
using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class RoomTypeDialog : Window
{
    private readonly AppDbContext _db = AppDbContext.CreateDefault();
    private readonly RoomType _type;
    private readonly bool _isNew;
    private readonly List<string> _addedFiles = new();
    private readonly List<string> _removedFiles = new();
    private bool _saved;

    public RoomTypeDialog(int? id)
    {
        InitializeComponent();
        _isNew = id is null;
        _type = id is int existing
            ? _db.RoomTypes.Include(t => t.Images).Include(t => t.Rates).First(t => t.Id == existing)
            : new RoomType { Capacity = 2, BasePrice = 900 };

        TitleText.Text = _isNew ? "Nouveau type" : _type.Name;
        NameBox.Text = _type.Name;
        PriceBox.Text = _type.BasePrice.ToString("0.##", CultureInfo.CurrentCulture);
        CapacityBox.Text = _type.Capacity.ToString();
        AreaBox.Text = _type.AreaM2 == 0 ? "" : _type.AreaM2.ToString();
        BedBox.Text = _type.BedLayout;
        ShortBox.Text = _type.ShortDescription;
        DescriptionBox.Text = _type.Description;
        AmenitiesBox.Text = _type.Amenities;

        var year = DateTime.Today.Year;
        RateStartPicker.SelectedDate = new DateTime(year, 12, 20);
        RateEndPicker.SelectedDate = new DateTime(year + 1, 1, 4);

        RefreshPhotos();
        RefreshRates();
    }

    // ---------- photos ----------

    private void RefreshPhotos()
    {
        PhotoList.ItemsSource = null;
        PhotoList.ItemsSource = _type.Images.OrderByDescending(i => i.IsCover).ThenBy(i => i.SortOrder).ToList();
    }

    private void AddPhoto_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Images (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            Multiselect = true,
            Title = "Photos de la chambre"
        };
        if (dialog.ShowDialog() != true) return;

        AppPaths.Ensure();
        var order = _type.Images.Count == 0 ? 0 : _type.Images.Max(i => i.SortOrder) + 1;
        foreach (var source in dialog.FileNames)
        {
            var info = new FileInfo(source);
            if (info.Length > 8 * 1024 * 1024)
            {
                Ui.Warn($"{info.Name} dépasse 8 Mo, elle n'a pas été ajoutée.");
                continue;
            }
            var name = $"{Guid.NewGuid():N}{info.Extension.ToLowerInvariant()}";
            File.Copy(source, Path.Combine(AppPaths.ImagesDir, name));
            _addedFiles.Add(name);
            _type.Images.Add(new RoomImage { FileName = name, SortOrder = order++, IsCover = _type.Images.Count == 0 });
        }
        RefreshPhotos();
    }

    private void Cover_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoList.SelectedItem is not RoomImage selected) return;
        foreach (var img in _type.Images) img.IsCover = ReferenceEquals(img, selected);
        RefreshPhotos();
    }

    private void RemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoList.SelectedItem is not RoomImage selected) return;
        _type.Images.Remove(selected);
        if (selected.Id != 0) _db.RoomImages.Remove(selected);
        _removedFiles.Add(selected.FileName);
        if (selected.IsCover && _type.Images.Count > 0) _type.Images.OrderBy(i => i.SortOrder).First().IsCover = true;
        RefreshPhotos();
    }

    // ---------- rates ----------

    private void RefreshRates()
    {
        RateGrid.ItemsSource = null;
        RateGrid.ItemsSource = _type.Rates.OrderBy(r => r.StartDate).ToList();
    }

    private void AddRate_Click(object sender, RoutedEventArgs e)
    {
        var label = RateLabelBox.Text.Trim();
        if (label.Length == 0) { Fail("Donnez un libellé au tarif."); return; }
        if (RateStartPicker.SelectedDate is not DateTime start || RateEndPicker.SelectedDate is not DateTime end || end < start)
        {
            Fail("Les dates du tarif ne sont pas cohérentes.");
            return;
        }
        if (!TryMoney(RatePriceBox.Text, out var price)) { Fail("Prix du tarif invalide."); return; }

        _type.Rates.Add(new SeasonalRate { Label = label, StartDate = start.Date, EndDate = end.Date, PricePerNight = price });
        RateLabelBox.Text = "";
        RatePriceBox.Text = "";
        ErrorText.Visibility = Visibility.Collapsed;
        RefreshRates();
    }

    private void RemoveRate_Click(object sender, RoutedEventArgs e)
    {
        if (RateGrid.SelectedItem is not SeasonalRate rate) return;
        _type.Rates.Remove(rate);
        if (rate.Id != 0) _db.SeasonalRates.Remove(rate);
        RefreshRates();
    }

    // ---------- save ----------

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0) { Fail("Le nom est obligatoire."); return; }
        if (!TryMoney(PriceBox.Text, out var price) || price <= 0) { Fail("Prix de base invalide."); return; }
        if (!int.TryParse(CapacityBox.Text, out var capacity) || capacity is < 1 or > 10) { Fail("Capacité invalide (1 à 10)."); return; }
        int.TryParse(AreaBox.Text, out var area);
        if (_db.RoomTypes.Any(t => t.Name == name && t.Id != _type.Id)) { Fail("Un autre type porte déjà ce nom."); return; }

        _type.Name = name;
        _type.BasePrice = price;
        _type.Capacity = capacity;
        _type.AreaM2 = area;
        _type.BedLayout = BedBox.Text.Trim();
        _type.ShortDescription = ShortBox.Text.Trim();
        _type.Description = DescriptionBox.Text.Trim();
        _type.Amenities = string.Join(";", AmenitiesBox.Text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        if (_isNew) _db.RoomTypes.Add(_type);
        _db.SaveChanges();
        _saved = true;

        foreach (var file in _removedFiles) DeleteImageFile(file);
        Log.Information("{User} : type {Name} {Action} ({Photos} photos, {Rates} tarifs)",
            Session.Name, name, _isNew ? "créé" : "modifié", _type.Images.Count, _type.Rates.Count);
        Shell.Notify($"« {name} » enregistré.");
        DialogResult = true;
    }

    private static bool TryMoney(string text, out decimal value) =>
        decimal.TryParse(text.Replace(" ", "").Replace("MAD", ""), NumberStyles.Number, CultureInfo.CurrentCulture, out value)
        || decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void DeleteImageFile(string file)
    {
        if (_db.RoomImages.Any(i => i.FileName == file)) return;
        var path = Path.Combine(AppPaths.ImagesDir, file);
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException ex) { Log.Warning(ex, "Photo {File} non supprimée", file); }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (!_saved)
            foreach (var file in _addedFiles) DeleteImageFile(file);
        _db.Dispose();
        base.OnClosed(e);
    }
}
