using System.Net;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using MailKit.Security;
using MimeKit;
using Serilog;

namespace DarAtlas.Core.Services;

public class EmailSettings
{
    /// <summary>Leave empty to write emails as .eml files in the outbox folder instead of sending them.</summary>
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromName { get; set; } = HotelInfo.Name;
    public string FromAddress { get; set; } = HotelInfo.Email;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}

public record EmailAttachment(string FileName, byte[] Content, string MimeType);

public class EmailMessage
{
    public string To { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Html { get; set; } = "";
    public string Text { get; set; } = "";
    public string Context { get; set; } = "";
    public List<EmailAttachment> Attachments { get; } = new();
}

public class EmailService
{
    private readonly EmailSettings _settings;

    public EmailService(EmailSettings settings) => _settings = settings;

    public EmailSettings Settings => _settings;

    public string ModeDescription => _settings.IsConfigured
        ? $"SMTP {_settings.Host}:{_settings.Port}"
        : $"Boîte d'envoi locale ({AppPaths.OutboxDir})";

    /// <summary>Sends (or stores in the outbox) and records the attempt in EmailLogs. Never throws.</summary>
    public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        string status;
        string error = "";
        try
        {
            var mime = Build(message);
            if (_settings.IsConfigured)
            {
                using var smtp = new MailKit.Net.Smtp.SmtpClient();
                await smtp.ConnectAsync(_settings.Host, _settings.Port, SecureSocketOptions.Auto, ct);
                if (!string.IsNullOrWhiteSpace(_settings.User))
                    await smtp.AuthenticateAsync(_settings.User, _settings.Password, ct);
                await smtp.SendAsync(mime, ct);
                await smtp.DisconnectAsync(true, ct);
                status = "Envoyé";
            }
            else
            {
                Directory.CreateDirectory(AppPaths.OutboxDir);
                var safeTo = string.Concat(message.To.Where(ch => char.IsLetterOrDigit(ch) || ch is '.' or '-' or '_'));
                var file = Path.Combine(AppPaths.OutboxDir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{safeTo}.eml");
                await using var stream = File.Create(file);
                await mime.WriteToAsync(stream, ct);
                status = "Boîte locale";
            }
            Log.Information("Email « {Subject} » → {To} : {Status}", message.Subject, message.To, status);
        }
        catch (Exception ex)
        {
            status = "Échec";
            error = ex.Message;
            Log.Error(ex, "Échec d'envoi de l'email « {Subject} » à {To}", message.Subject, message.To);
        }

        try
        {
            await using var db = AppDbContext.CreateDefault();
            db.EmailLogs.Add(new EmailLog
            {
                To = message.To,
                Subject = message.Subject,
                Status = status,
                Context = message.Context,
                Error = error,
                CreatedAt = DateTime.Now
            });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Impossible d'enregistrer le journal d'email");
        }

        return error.Length == 0;
    }

    private MimeMessage Build(EmailMessage m)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_settings.FromName, _settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(m.To));
        mime.Subject = m.Subject;

        var body = new BodyBuilder { HtmlBody = m.Html, TextBody = m.Text };
        foreach (var a in m.Attachments)
            body.Attachments.Add(a.FileName, a.Content, ContentType.Parse(a.MimeType));
        mime.Body = body.ToMessageBody();
        return mime;
    }
}

/// <summary>The emails the hotel sends. Plain, short, readable on a phone.</summary>
public static class Notifications
{
    public static EmailMessage Confirmation(Reservation r)
    {
        var name = r.Client?.FirstName ?? "";
        var type = r.Room?.RoomType?.Name ?? "votre chambre";
        var msg = new EmailMessage
        {
            To = r.Client?.Email ?? "",
            Subject = $"Votre séjour au {HotelInfo.Name} est confirmé ({r.Reference})",
            Context = $"Confirmation {r.Reference}",
            Html = Wrap($@"
<p>Bonjour {E(name)},</p>
<p>C'est noté : nous vous attendons du <b>{E(Labels.LongDate(r.CheckIn))}</b> au <b>{E(Labels.LongDate(r.CheckOut))}</b>,
en {E(type)} (chambre {E(r.Room?.Number ?? "")}).</p>
<table style=""border-collapse:collapse;margin:18px 0;font-size:14px"">
  <tr><td style=""padding:4px 24px 4px 0;color:#7a7166"">Référence</td><td><b>{E(r.Reference)}</b></td></tr>
  <tr><td style=""padding:4px 24px 4px 0;color:#7a7166"">Nuits</td><td>{r.Nights}</td></tr>
  <tr><td style=""padding:4px 24px 4px 0;color:#7a7166"">Voyageurs</td><td>{r.Adults + r.Children}</td></tr>
  <tr><td style=""padding:4px 24px 4px 0;color:#7a7166"">Montant du séjour</td><td>{E(Labels.Money(r.TotalAmount))}</td></tr>
</table>
<p>Votre bon de réservation est joint à ce message. Il contient un QR code que la réception scannera à votre arrivée
(à partir de {HotelInfo.CheckInTime}).</p>
<p>Le riad se trouve dans une ruelle piétonne : appelez-nous au {E(HotelInfo.Phone)} en arrivant au parking
de la place des Ferblantiers, quelqu'un viendra vous chercher.</p>
<p>À bientôt,<br>L'équipe du {HotelInfo.Name}</p>"),
            Text = $"Bonjour {name},\n\nVotre réservation {r.Reference} est confirmée du {Labels.Date(r.CheckIn)} au {Labels.Date(r.CheckOut)} ({type}).\n" +
                   $"Montant : {Labels.Money(r.TotalAmount)}. Le bon de réservation est joint.\n\nL'équipe du {HotelInfo.Name}"
        };
        msg.Attachments.Add(new EmailAttachment(Voucher.FileName(r), Voucher.Build(r), "application/pdf"));
        return msg;
    }

    public static EmailMessage Cancellation(Reservation r) => new()
    {
        To = r.Client?.Email ?? "",
        Subject = $"Annulation de votre réservation {r.Reference}",
        Context = $"Annulation {r.Reference}",
        Html = Wrap($@"
<p>Bonjour {E(r.Client?.FirstName ?? "")},</p>
<p>Votre réservation <b>{E(r.Reference)}</b> du {E(Labels.Date(r.CheckIn))} au {E(Labels.Date(r.CheckOut))} a bien été annulée.</p>
<p>Si un acompte a été versé, il vous sera remboursé sous 7 jours ouvrés par le même moyen de paiement.</p>
<p>Nous espérons vous accueillir une prochaine fois,<br>L'équipe du {HotelInfo.Name}</p>"),
        Text = $"Votre réservation {r.Reference} a été annulée."
    };

    public static EmailMessage Welcome(Client c) => new()
    {
        To = c.Email,
        Subject = $"Votre compte {HotelInfo.Name}",
        Context = "Création de compte",
        Html = Wrap($@"
<p>Bonjour {E(c.FirstName)},</p>
<p>Votre compte est créé. Vous pouvez désormais réserver en ligne, retrouver vos séjours et télécharger vos bons de réservation.</p>
<p>L'équipe du {HotelInfo.Name}</p>"),
        Text = $"Bonjour {c.FirstName}, votre compte {HotelInfo.Name} est créé."
    };

    public static EmailMessage Test(string to) => new()
    {
        To = to,
        Subject = $"Test d'envoi · {HotelInfo.Name}",
        Context = "Test",
        Html = Wrap($"<p>Ceci est un message de test envoyé le {DateTime.Now:dd/MM/yyyy à HH:mm}.</p>"),
        Text = "Message de test."
    };

    private static string E(string s) => WebUtility.HtmlEncode(s);

    private static string Wrap(string inner) => $@"<!doctype html>
<html><body style=""margin:0;background:#f5f0e6"">
<div style=""max-width:560px;margin:0 auto;padding:32px 28px;font-family:Georgia,'Times New Roman',serif;color:#201d18;font-size:15px;line-height:1.55"">
  <div style=""font-size:22px;letter-spacing:.06em;border-bottom:1px solid #201d18;padding-bottom:10px;margin-bottom:22px"">{HotelInfo.Name.ToUpperInvariant()}</div>
  {inner}
  <div style=""margin-top:28px;padding-top:10px;border-top:1px solid #d8cdba;font-size:12px;color:#7a7166"">
    {E(HotelInfo.Address)}<br>{E(HotelInfo.Phone)} · {HotelInfo.Email}
  </div>
</div></body></html>";
}
