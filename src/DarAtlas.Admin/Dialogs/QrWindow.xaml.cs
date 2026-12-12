using System.IO;
using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.Win32;

namespace DarAtlas.Admin.Dialogs;

public partial class QrWindow : Window
{
    private readonly byte[] _png;
    private readonly string _reference;

    public QrWindow(Reservation reservation)
    {
        InitializeComponent();
        _reference = reservation.Reference;
        var content = QrCodes.ForReservation(reservation);
        _png = QrCodes.Png(content, 12);

        Eyebrow.Text = $"QR CODE · {reservation.Reference}";
        TitleText.Text = reservation.Client?.FullName ?? reservation.Reference;
        QrImage.Source = Images.FromBytes(_png);
        ContentText.Text = content;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { FileName = $"QR-{_reference}.png", Filter = "Image PNG (*.png)|*.png" };
        if (dialog.ShowDialog() != true) return;
        File.WriteAllBytes(dialog.FileName, _png);
        Shell.Notify($"QR code enregistré : {dialog.FileName}");
    }
}
