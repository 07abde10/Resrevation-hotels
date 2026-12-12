using System.Windows;
using System.Windows.Controls;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core;
using DarAtlas.Core.Data;
using DarAtlas.Core.Services;
using Microsoft.Win32;
using Serilog;

namespace DarAtlas.Admin.Pages;

public partial class DataPage : UserControl
{
    public DataPage()
    {
        InitializeComponent();
        ExportSetBox.ItemsSource = DataExchange.ExportSets;
        ExportSetBox.SelectedIndex = 0;
        ImportSetBox.ItemsSource = DataExchange.ImportSets;
        ImportSetBox.SelectedIndex = 0;
        PathsText.Text = $"Base de données : {AppPaths.DatabaseFile}\nPhotos : {AppPaths.ImagesDir}\nJournaux : {AppPaths.LogsDir}";
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var set = (string)ExportSetBox.SelectedItem;
        var excel = ExcelRadio.IsChecked == true;
        var dialog = new SaveFileDialog
        {
            FileName = $"DarAtlas-{set}-{DateTime.Now:yyyy-MM-dd}" + (excel ? ".xlsx" : ".csv"),
            Filter = excel ? "Classeur Excel (*.xlsx)|*.xlsx" : "Fichier CSV (*.csv)|*.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            using var db = AppDbContext.CreateDefault();
            var sheet = DataExchange.Build(db, set);
            DataExchange.Save(sheet, dialog.FileName);
            ReportText.Text = $"{DateTime.Now:HH:mm} · {sheet.Rows.Count} ligne(s) « {set} » exportée(s) vers {dialog.FileName}";
            Shell.Notify($"Export terminé : {dialog.FileName}");
            Ui.Open(dialog.FileName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Échec de l'export {Set}", set);
            Ui.Error($"L'export a échoué : {ex.Message}\n(Le fichier est peut-être ouvert dans Excel.)");
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var set = (string)ImportSetBox.SelectedItem;
        var dialog = new OpenFileDialog
        {
            Filter = "Excel ou CSV (*.xlsx;*.csv)|*.xlsx;*.csv",
            Title = $"Importer : {set}"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            using var db = AppDbContext.CreateDefault();
            var result = DataExchange.Import(db, set, dialog.FileName);
            var details = result.Messages.Count == 0 ? "" : "\n" + string.Join("\n", result.Messages.Take(15));
            ReportText.Text = $"{DateTime.Now:HH:mm} · Import « {set} » : {result}{details}";
            Shell.Notify($"Import « {set} » : {result}");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Échec de l'import {Set} depuis {Path}", set, dialog.FileName);
            Ui.Error($"Le fichier n'a pas pu être lu : {ex.Message}");
        }
    }

    private void Template_Click(object sender, RoutedEventArgs e)
    {
        var set = (string)ImportSetBox.SelectedItem;
        var dialog = new SaveFileDialog
        {
            FileName = $"Modele-import-{set}.xlsx",
            Filter = "Classeur Excel (*.xlsx)|*.xlsx|Fichier CSV (*.csv)|*.csv"
        };
        if (dialog.ShowDialog() != true) return;
        DataExchange.Save(DataExchange.Template(set), dialog.FileName);
        Ui.Open(dialog.FileName);
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => Ui.Open(AppPaths.DataRoot);
    private void OpenLogs_Click(object sender, RoutedEventArgs e) => Ui.Open(AppPaths.LogsDir);
}
