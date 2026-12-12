using DarAtlas.Core.Entities;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DarAtlas.Core.Services;

public static class QrCodes
{
    public static byte[] Png(string content, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(pixelsPerModule);
    }

    /// <summary>What the reception scanner reads: enough to find the booking without network access.</summary>
    public static string ForReservation(Reservation r) =>
        $"DARATLAS|{r.Reference}|{r.Client?.FullName}|{r.CheckIn:yyyy-MM-dd}|{r.CheckOut:yyyy-MM-dd}|{r.Room?.Number}";
}

/// <summary>PDF booking voucher ("bon de réservation") with its QR code.</summary>
public static class Voucher
{
    private const string Ink = "#201D18";
    private const string Muted = "#7A7166";
    private const string Rule = "#D8CDBA";
    private const string Accent = "#9E3F24";
    private const string Paper = "#F5F0E6";

    static Voucher()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static string FileName(Reservation r) => $"Bon-{r.Reference}.pdf";

    /// <param name="r">Reservation loaded with Client, Room.RoomType.Rates and Payments.</param>
    public static byte[] Build(Reservation r)
    {
        var qr = QrCodes.Png(QrCodes.ForReservation(r), 8);
        var type = r.Room?.RoomType;
        List<NightPrice> nights = type == null ? new List<NightPrice>() : Pricing.Breakdown(type, r.CheckIn, r.CheckOut);

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginHorizontal(48);
                page.MarginVertical(40);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor(Ink));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(HotelInfo.Name.ToUpperInvariant()).FontSize(22).Bold();
                            c.Item().Text(HotelInfo.Tagline).FontSize(9).FontColor(Muted);
                            c.Item().PaddingTop(2).Text(HotelInfo.Address).FontSize(8).FontColor(Muted);
                            c.Item().Text($"{HotelInfo.Phone}  ·  {HotelInfo.Email}").FontSize(8).FontColor(Muted);
                        });
                        row.ConstantItem(96).Image(qr);
                    });
                    col.Item().PaddingTop(10).LineHorizontal(1.2f).LineColor(Ink);
                });

                page.Content().PaddingTop(18).Column(col =>
                {
                    col.Spacing(14);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BON DE RÉSERVATION").FontSize(9).FontColor(Accent).Bold();
                            c.Item().Text(r.Reference).FontSize(26).Bold();
                        });
                        row.ConstantItem(170).AlignRight().AlignBottom().Column(c =>
                        {
                            c.Item().AlignRight().Text($"Statut : {r.Status.Label()}").FontSize(10).Bold();
                            c.Item().AlignRight().Text($"Émis le {Labels.Date(DateTime.Now)}").FontSize(8).FontColor(Muted);
                        });
                    });

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Element(Block).Column(c =>
                        {
                            Caption(c, "Client");
                            c.Item().Text(r.Client?.FullName ?? "").FontSize(12).Bold();
                            c.Item().Text(r.Client?.Email ?? "");
                            if (!string.IsNullOrWhiteSpace(r.Client?.Phone)) c.Item().Text(r.Client!.Phone);
                            if (!string.IsNullOrWhiteSpace(r.Client?.Country)) c.Item().Text(r.Client!.Country).FontColor(Muted);
                        });
                        row.ConstantItem(14);
                        row.RelativeItem().Element(Block).Column(c =>
                        {
                            Caption(c, "Séjour");
                            c.Item().Text(type?.Name ?? "Chambre").FontSize(12).Bold();
                            c.Item().Text($"Chambre n° {r.Room?.Number}");
                            c.Item().Text($"{r.Adults} adulte(s)" + (r.Children > 0 ? $", {r.Children} enfant(s)" : ""));
                        });
                    });

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Element(Block).Column(c =>
                        {
                            Caption(c, "Arrivée");
                            c.Item().Text(Labels.LongDate(r.CheckIn)).FontSize(12).Bold();
                            c.Item().Text($"à partir de {HotelInfo.CheckInTime}").FontColor(Muted);
                        });
                        row.ConstantItem(14);
                        row.RelativeItem().Element(Block).Column(c =>
                        {
                            Caption(c, "Départ");
                            c.Item().Text(Labels.LongDate(r.CheckOut)).FontSize(12).Bold();
                            c.Item().Text($"avant {HotelInfo.CheckOutTime}").FontColor(Muted);
                        });
                        row.ConstantItem(14);
                        row.ConstantItem(90).Element(Block).Column(c =>
                        {
                            Caption(c, "Nuits");
                            c.Item().Text(r.Nights.ToString()).FontSize(18).Bold();
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cd =>
                        {
                            cd.RelativeColumn(3);
                            cd.RelativeColumn(2);
                        });

                        table.Header(h =>
                        {
                            h.Cell().Element(HeadCell).Text("Nuit");
                            h.Cell().Element(HeadCell).AlignRight().Text("Tarif");
                        });

                        foreach (NightPrice n in nights)
                        {
                            table.Cell().Element(BodyCell).Text(n.Night.ToString("dddd d MMMM yyyy", Labels.French));
                            table.Cell().Element(BodyCell).AlignRight().Text(Labels.Money(n.Price));
                        }

                        table.Cell().Element(TotalCell).Text("Total du séjour").Bold();
                        table.Cell().Element(TotalCell).AlignRight().Text(Labels.Money(r.TotalAmount)).Bold();
                        table.Cell().Element(BodyCell).Text("Déjà réglé").FontColor(Muted);
                        table.Cell().Element(BodyCell).AlignRight().Text(Labels.Money(r.Paid)).FontColor(Muted);
                        table.Cell().Element(BodyCell).Text("Reste à payer à l'hôtel").Bold().FontColor(Accent);
                        table.Cell().Element(BodyCell).AlignRight().Text(Labels.Money(r.Balance)).Bold().FontColor(Accent);
                    });

                    if (!string.IsNullOrWhiteSpace(r.SpecialRequests))
                    {
                        col.Item().Element(Block).Column(c =>
                        {
                            Caption(c, "Vos demandes");
                            c.Item().Text(r.SpecialRequests);
                        });
                    }

                    col.Item().PaddingTop(4).Column(c =>
                    {
                        Caption(c, "Bon à savoir");
                        c.Item().Text("Présentez ce bon, imprimé ou sur votre téléphone, à la réception : le QR code suffit à retrouver votre réservation.").FontSize(9);
                        c.Item().Text("Annulation gratuite jusqu'à 48 heures avant l'arrivée. La taxe de séjour (30 MAD par personne et par nuit) est réglée sur place.").FontSize(9);
                        c.Item().Text("Le riad est accessible à pied uniquement : un porteur vous attend au parking de la place des Ferblantiers sur simple appel.").FontSize(9);
                    });
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text($"{HotelInfo.Name} · {HotelInfo.Address}").FontSize(7).FontColor(Muted);
                    row.ConstantItem(60).AlignRight().Text(t =>
                    {
                        t.DefaultTextStyle(s => s.FontSize(7).FontColor(Muted));
                        t.CurrentPageNumber();
                        t.Span(" / ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static IContainer Block(IContainer c) => c.Background(Paper).Padding(10);

    private static void Caption(ColumnDescriptor c, string text) =>
        c.Item().PaddingBottom(3).Text(text.ToUpperInvariant()).FontSize(7.5f).FontColor(Muted).Bold();

    private static IContainer HeadCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(Ink).PaddingVertical(4).DefaultTextStyle(t => t.FontSize(8).Bold().FontColor(Muted));

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(4);

    private static IContainer TotalCell(IContainer c) =>
        c.BorderTop(1).BorderColor(Ink).PaddingVertical(5);
}
