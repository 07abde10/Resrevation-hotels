using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Core.Services;

public record DataSheet(string Name, string[] Headers, List<object?[]> Rows);

public record ImportResult(int Added, int Updated, int Skipped, List<string> Messages)
{
    public override string ToString() =>
        $"{Added} ajout(s), {Updated} mise(s) à jour, {Skipped} ligne(s) ignorée(s)";
}

/// <summary>Excel / CSV export and import.</summary>
public static class DataExchange
{
    public static readonly string[] ExportSets = { "Clients", "Réservations", "Paiements", "Chambres" };
    public static readonly string[] ImportSets = { "Clients", "Chambres" };

    private static readonly string[] ClientHeaders = { "Prénom", "Nom", "Email", "Téléphone", "Pays", "Pièce d'identité", "Notes" };
    private static readonly string[] RoomHeaders = { "Numéro", "Étage", "Type", "Statut", "Notes" };

    // ---------- export ----------

    public static DataSheet Build(AppDbContext db, string set) => set switch
    {
        "Clients" => Clients(db),
        "Réservations" => Reservations(db),
        "Paiements" => Payments(db),
        "Chambres" => Rooms(db),
        _ => throw new ArgumentException($"Jeu de données inconnu : {set}")
    };

    private static DataSheet Clients(AppDbContext db)
    {
        var rows = db.Clients.AsNoTracking().OrderBy(c => c.LastName).ThenBy(c => c.FirstName)
            .AsEnumerable()
            .Select(c => new object?[] { c.FirstName, c.LastName, c.Email, c.Phone, c.Country, c.IdNumber, c.Notes, c.HasWebAccount ? "Oui" : "Non", c.CreatedAt })
            .ToList();
        return new DataSheet("Clients", ClientHeaders.Concat(new[] { "Compte web", "Créé le" }).ToArray(), rows);
    }

    private static DataSheet Reservations(AppDbContext db)
    {
        var rows = db.Reservations.AsNoTracking()
            .Include(r => r.Client).Include(r => r.Room!).ThenInclude(r => r.RoomType).Include(r => r.Payments)
            .OrderByDescending(r => r.CheckIn)
            .AsEnumerable()
            .Select(r => new object?[]
            {
                r.Reference, r.Client?.FullName, r.Client?.Email, r.Room?.Number, r.Room?.RoomType?.Name,
                r.CheckIn, r.CheckOut, r.Nights, r.Adults, r.Children, r.Status.Label(), r.Source.Label(),
                r.TotalAmount, r.Paid, r.Balance, r.CreatedAt
            }).ToList();
        return new DataSheet("Réservations", new[]
        {
            "Référence", "Client", "Email", "Chambre", "Type", "Arrivée", "Départ", "Nuits", "Adultes", "Enfants",
            "Statut", "Origine", "Total (MAD)", "Payé (MAD)", "Solde (MAD)", "Créée le"
        }, rows);
    }

    private static DataSheet Payments(AppDbContext db)
    {
        var rows = db.Payments.AsNoTracking()
            .Include(p => p.Reservation!).ThenInclude(r => r.Client)
            .OrderByDescending(p => p.PaidAt)
            .AsEnumerable()
            .Select(p => new object?[]
            {
                p.PaidAt, p.Reservation?.Reference, p.Reservation?.Client?.FullName, p.Amount, p.Method.Label(), p.Reference, p.ReceivedBy
            }).ToList();
        return new DataSheet("Paiements", new[] { "Date", "Réservation", "Client", "Montant (MAD)", "Mode", "Référence", "Encaissé par" }, rows);
    }

    private static DataSheet Rooms(AppDbContext db)
    {
        var rows = db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number)
            .AsEnumerable()
            .Select(r => new object?[] { r.Number, r.Floor, r.RoomType?.Name, r.Status.Label(), r.Notes })
            .ToList();
        return new DataSheet("Chambres", RoomHeaders, rows);
    }

    public static DataSheet Template(string set) => set switch
    {
        "Clients" => new DataSheet("Clients", ClientHeaders, new List<object?[]>
        {
            new object?[] { "Amina", "Tazi", "amina.tazi@example.com", "+212 6 12 34 56 78", "Maroc", "BE123456", "" }
        }),
        "Chambres" => new DataSheet("Chambres", RoomHeaders, new List<object?[]>
        {
            new object?[] { "305", 3, "Suite Terrasse", "Prête", "" }
        }),
        _ => throw new ArgumentException(set)
    };

    public static void Save(DataSheet sheet, string path)
    {
        if (Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase)) WriteCsv(sheet, path);
        else WriteExcel(sheet, path);
        Log.Information("Export {Set} ({Count} lignes) vers {Path}", sheet.Name, sheet.Rows.Count, path);
    }

    private static void WriteExcel(DataSheet sheet, string path)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheet.Name);
        for (var c = 0; c < sheet.Headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = sheet.Headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#ECE4D6");
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }
        for (var r = 0; r < sheet.Rows.Count; r++)
        {
            var row = sheet.Rows[r];
            for (var c = 0; c < row.Length; c++)
            {
                var cell = ws.Cell(r + 2, c + 1);
                switch (row[c])
                {
                    case null: break;
                    case DateTime d:
                        cell.Value = d;
                        cell.Style.DateFormat.Format = d.TimeOfDay == TimeSpan.Zero ? "dd/mm/yyyy" : "dd/mm/yyyy hh:mm";
                        break;
                    case decimal m:
                        cell.Value = (double)m;
                        cell.Style.NumberFormat.Format = "#,##0.00";
                        break;
                    case int i: cell.Value = (double)i; break;
                    case double dbl: cell.Value = dbl; break;
                    default: cell.Value = row[c]!.ToString(); break;
                }
            }
        }
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        wb.SaveAs(path);
    }

    private static void WriteCsv(DataSheet sheet, string path)
    {
        var config = new CsvConfiguration(CultureInfo.InvariantCulture) { Delimiter = ";" };
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
        using var csv = new CsvWriter(writer, config);
        foreach (var h in sheet.Headers) csv.WriteField(h);
        csv.NextRecord();
        foreach (var row in sheet.Rows)
        {
            foreach (var v in row)
            {
                csv.WriteField(v switch
                {
                    null => "",
                    DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd") : d.ToString("yyyy-MM-dd HH:mm"),
                    decimal m => m.ToString("0.00", CultureInfo.InvariantCulture),
                    _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""
                });
            }
            csv.NextRecord();
        }
    }

    // ---------- import ----------

    public static List<Dictionary<string, string>> ReadTable(string path)
    {
        var result = new List<Dictionary<string, string>>();
        if (Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                DetectDelimiter = true,
                MissingFieldFound = null,
                BadDataFound = null,
                HeaderValidated = null
            };
            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, config);
            csv.Read();
            csv.ReadHeader();
            var headers = csv.HeaderRecord ?? Array.Empty<string>();
            while (csv.Read())
            {
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in headers) row[h.Trim()] = (csv.GetField(h) ?? "").Trim();
                result.Add(row);
            }
        }
        else
        {
            using var wb = new XLWorkbook(path);
            var ws = wb.Worksheet(1);
            var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            var headers = Enumerable.Range(1, lastCol).Select(c => ws.Cell(1, c).GetString().Trim()).ToArray();
            for (var r = 2; r <= lastRow; r++)
            {
                var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (var c = 1; c <= lastCol; c++)
                    if (headers[c - 1].Length > 0) row[headers[c - 1]] = ws.Cell(r, c).GetFormattedString().Trim();
                if (row.Values.Any(v => v.Length > 0)) result.Add(row);
            }
        }
        return result;
    }

    private static string Get(Dictionary<string, string> row, params string[] keys)
    {
        foreach (var k in keys)
            if (row.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v)) return v.Trim();
        return "";
    }

    public static ImportResult Import(AppDbContext db, string set, string path) => set switch
    {
        "Clients" => ImportClients(db, path),
        "Chambres" => ImportRooms(db, path),
        _ => throw new ArgumentException(set)
    };

    private static ImportResult ImportClients(AppDbContext db, string path)
    {
        int added = 0, updated = 0, skipped = 0, line = 1;
        var messages = new List<string>();
        foreach (var row in ReadTable(path))
        {
            line++;
            var email = Get(row, "Email", "E-mail", "Courriel").ToLowerInvariant();
            var last = Get(row, "Nom", "LastName");
            var first = Get(row, "Prénom", "Prenom", "FirstName");
            if (email.Length == 0 || !email.Contains('@') || last.Length == 0)
            {
                skipped++;
                messages.Add($"Ligne {line} : email ou nom manquant.");
                continue;
            }

            var client = db.Clients.FirstOrDefault(c => c.Email == email);
            if (client is null)
            {
                client = new Client { Email = email, CreatedAt = DateTime.Now };
                db.Clients.Add(client);
                added++;
            }
            else updated++;

            client.FirstName = first;
            client.LastName = last;
            var phone = Get(row, "Téléphone", "Telephone", "Phone");
            if (phone.Length > 0) client.Phone = phone;
            var country = Get(row, "Pays", "Country");
            if (country.Length > 0) client.Country = country;
            var id = Get(row, "Pièce d'identité", "Piece d'identite", "CIN", "Passeport");
            if (id.Length > 0) client.IdNumber = id;
            var notes = Get(row, "Notes");
            if (notes.Length > 0) client.Notes = notes;
            db.SaveChanges();
        }
        Log.Information("Import clients depuis {Path} : {Added} ajoutés, {Updated} mis à jour, {Skipped} ignorés", path, added, updated, skipped);
        return new ImportResult(added, updated, skipped, messages);
    }

    private static ImportResult ImportRooms(AppDbContext db, string path)
    {
        int added = 0, updated = 0, skipped = 0, line = 1;
        var messages = new List<string>();
        var types = db.RoomTypes.ToList();
        foreach (var row in ReadTable(path))
        {
            line++;
            var number = Get(row, "Numéro", "Numero", "Number");
            var typeName = Get(row, "Type");
            var type = types.FirstOrDefault(t => t.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase));
            if (number.Length == 0 || type is null)
            {
                skipped++;
                messages.Add($"Ligne {line} : numéro manquant ou type « {typeName} » inconnu.");
                continue;
            }
            var room = db.Rooms.FirstOrDefault(r => r.Number == number);
            if (room is null)
            {
                room = new Room { Number = number };
                db.Rooms.Add(room);
                added++;
            }
            else updated++;

            room.RoomTypeId = type.Id;
            room.Floor = int.TryParse(Get(row, "Étage", "Etage", "Floor"), out var f) ? f : room.Floor;
            var status = Get(row, "Statut", "Status");
            room.Status = Enum.GetValues<RoomStatus>().FirstOrDefault(s => s.Label().Equals(status, StringComparison.OrdinalIgnoreCase), room.Status);
            var notes = Get(row, "Notes");
            if (notes.Length > 0) room.Notes = notes;
            db.SaveChanges();
        }
        Log.Information("Import chambres depuis {Path} : {Added} ajoutées, {Updated} mises à jour, {Skipped} ignorées", path, added, updated, skipped);
        return new ImportResult(added, updated, skipped, messages);
    }
}
