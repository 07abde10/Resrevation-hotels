using System.Net.Mail;
using System.Windows;
using DarAtlas.Admin.Infrastructure;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Serilog;

namespace DarAtlas.Admin.Dialogs;

public partial class ClientDialog : Window
{
    private readonly int? _id;

    public int? SavedId { get; private set; }

    public ClientDialog(int? id)
    {
        InitializeComponent();
        _id = id;
        CountryBox.Text = "Maroc";
        if (id is null) return;

        using var db = AppDbContext.CreateDefault();
        var c = db.Clients.Find(id)!;
        TitleText.Text = c.FullName;
        FirstNameBox.Text = c.FirstName;
        LastNameBox.Text = c.LastName;
        EmailBox.Text = c.Email;
        PhoneBox.Text = c.Phone;
        CountryBox.Text = c.Country;
        IdBox.Text = c.IdNumber;
        NotesBox.Text = c.Notes;
        InfoText.Text = $"Client depuis le {c.CreatedAt:dd/MM/yyyy}" + (c.HasWebAccount ? " · a un compte sur le site" : " · pas de compte sur le site");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var first = FirstNameBox.Text.Trim();
        var last = LastNameBox.Text.Trim();
        var email = EmailBox.Text.Trim().ToLowerInvariant();

        if (first.Length == 0 || last.Length == 0) { Fail("Le prénom et le nom sont obligatoires."); return; }
        if (!MailAddress.TryCreate(email, out _)) { Fail("L'adresse email n'est pas valide."); return; }

        using var db = AppDbContext.CreateDefault();
        if (db.Clients.Any(c => c.Email == email && c.Id != (_id ?? 0)))
        {
            Fail("Un autre client utilise déjà cet email.");
            return;
        }

        var client = _id is int id ? db.Clients.Find(id)! : new Client { CreatedAt = DateTime.Now };
        if (_id is null) db.Clients.Add(client);
        client.FirstName = first;
        client.LastName = last;
        client.Email = email;
        client.Phone = PhoneBox.Text.Trim();
        client.Country = string.IsNullOrWhiteSpace(CountryBox.Text) ? "Maroc" : CountryBox.Text.Trim();
        client.IdNumber = IdBox.Text.Trim().ToUpperInvariant();
        client.Notes = NotesBox.Text.Trim();
        db.SaveChanges();

        SavedId = client.Id;
        Log.Information("{User} : client {Email} {Action}", Session.Name, email, _id is null ? "créé" : "modifié");
        Shell.Notify($"Fiche de {client.FullName} enregistrée.");
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
