using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using DarAtlas.Core;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.Extensions.Configuration;

namespace DarAtlas.Admin.Infrastructure;

/// <summary>Services partagés par tout le back-office (configuration email).</summary>
public static class AppServices
{
    public static EmailSettings EmailSettings = new EmailSettings();
    public static EmailService Mailer = new EmailService(new EmailSettings());

    /// <summary>Lit appsettings.json (section "Smtp"), puis les variables d'environnement
    /// (Smtp__Password, Smtp__Host…) pour qu'un vrai mot de passe ne soit jamais écrit
    /// dans un fichier suivé par git.</summary>
    public static void Load()
    {
        IConfiguration config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        EmailSettings = new EmailSettings();
        config.GetSection("Smtp").Bind(EmailSettings);
        Mailer = new EmailService(EmailSettings);
    }

    /// <summary>
    /// Envoi asynchrone : l'interface reste utilisable pendant l'envoi,
    /// le résultat s'affiche dans la barre d'état.
    /// </summary>
    public static async void SendInBackground(EmailMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.To))
        {
            Shell.Notify("Ce client n'a pas d'adresse email.");
            return;
        }

        Shell.Notify("Envoi de l'email à " + message.To + "...");
        bool ok = await Mailer.SendAsync(message);

        if (!ok)
            Shell.Notify("L'email à " + message.To + " n'a pas pu partir. Voir « Emails envoyés ».");
        else if (EmailSettings.IsConfigured)
            Shell.Notify("Email envoyé à " + message.To + ".");
        else
            Shell.Notify("Email déposé dans la boîte d'envoi locale (" + message.To + ").");
    }
}

/// <summary>L'employé connecté.</summary>
public static class Session
{
    public static Employee? User;

    public static string Name
    {
        get { return User == null ? "?" : User.FullName; }
    }

    public static bool IsAdmin
    {
        get { return User != null && User.Role == EmployeeRole.Admin; }
    }

    public static bool CanManage
    {
        get { return User != null && (User.Role == EmployeeRole.Admin || User.Role == EmployeeRole.Manager); }
    }
}

/// <summary>Permet aux pages de parler à la fenêtre principale (barre d'état, badge des alertes).</summary>
public static class Shell
{
    public static event Action<string>? Notified;
    public static event Action? AlertsChanged;

    public static void Notify(string text)
    {
        if (Notified != null) Notified(text);
    }

    public static void RefreshAlerts()
    {
        if (AlertsChanged != null) AlertsChanged();
    }
}

/// <summary>Boîtes de message et ouverture de fenêtres.</summary>
public static class Ui
{
    private const string Title = "Dar Atlas";

    /// <summary>
    /// Ouvre une boîte de dialogue modal, centrée sur la fenêtre principale.
    /// WindowStartupLocation ne peut pas être défini dans un Setter de style :
    /// ce n'est pas un DependencyProperty (d'où l'exception XamlParseException).
    /// </summary>
    public static bool? Show(Window dialog)
    {
        var main = Application.Current?.MainWindow;
        if (main is not null && main.IsLoaded && !ReferenceEquals(main, dialog))
            dialog.Owner = main;

        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        return dialog.ShowDialog();
    }

    public static void Info(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public static void Warn(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public static void Error(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    public static bool Confirm(string message)
    {
        var answer = MessageBox.Show(message, Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        return answer == MessageBoxResult.Yes;
    }

    /// <summary>Ouvre un fichier ou un dossier avec le programme Windows par défaut.</summary>
    public static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Warn("Impossible d'ouvrir " + path + " : " + ex.Message);
        }
    }

    /// <summary>
    /// Libellés français d'une énumération, pour remplir une ComboBox.
    /// L'ordre est celui de l'énumération : SelectedIndex 0 = première valeur.
    /// Si allLabel est donné (ex. "Tous"), il est ajouté en tête et les valeurs commencent à l'index 1.
    /// </summary>
    public static List<string> EnumChoices<T>(string? allLabel = null) where T : struct, Enum
    {
        var list = new List<string>();
        if (allLabel != null) list.Add(allLabel);
        foreach (T value in Enum.GetValues<T>())
            list.Add(Labels.Of(value));
        return list;
    }
}

/// <summary>État d'une liste : page courante, taille de page, colonne de tri.</summary>
public class ListState
{
    public int Page = 1;
    public int PageSize = 20;
    public string SortKey;
    public bool Descending;

    public ListState(string sortKey, bool descending = false)
    {
        SortKey = sortKey;
        Descending = descending;
    }

    /// <summary>Clic sur une colonne : même colonne = on inverse le sens, sinon tri croissant.</summary>
    public void ToggleSort(string key)
    {
        if (key == SortKey)
        {
            Descending = !Descending;
        }
        else
        {
            SortKey = key;
            Descending = false;
        }
        Page = 1;
    }

    /// <summary>Trie toute la liste, puis renvoie la page demandée.</summary>
    public PagedResult<T> Apply<T>(List<T> rows)
    {
        List<T> sorted = Paging.SortBy(rows, SortKey, Descending);
        return sorted.ToPaged(Page, PageSize);
    }
}

public static class GridSort
{
    /// <summary>
    /// Par défaut une DataGrid ne trie que la page affichée.
    /// Ici on intercepte le clic sur l'en-tête pour trier toutes les lignes.
    /// </summary>
    public static void Attach(DataGrid grid, ListState state, Action reload)
    {
        grid.Sorting += delegate (object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true;
            string key = e.Column.SortMemberPath;
            if (string.IsNullOrEmpty(key)) return;

            state.ToggleSort(key);
            foreach (DataGridColumn column in grid.Columns) column.SortDirection = null;
            e.Column.SortDirection = state.Descending ? ListSortDirection.Descending : ListSortDirection.Ascending;
            reload();
        };
    }
}
