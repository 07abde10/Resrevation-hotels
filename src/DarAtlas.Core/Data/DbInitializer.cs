using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DarAtlas.Core.Data;

/// <summary>
/// Creates the SQLite database on first launch and fills it with a realistic six months of activity
/// so the dashboard, lists and alerts have something to show.
/// </summary>
public static class DbInitializer
{
    public static void Initialize(AppDbContext db)
    {
        AppPaths.Ensure();
        db.Database.EnsureCreated();

        // Le site web et le back-office ouvrent le même fichier : le mode WAL permet
        // à l'un d'écrire pendant que l'autre lit, au lieu de « database is locked ».
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");

        if (db.Employees.Any()) return;

        Log.Information("Base vide : création des données de démonstration dans {Path}", AppPaths.DatabaseFile);
        Seed(db);
    }

    private static void Seed(AppDbContext db)
    {
        var rnd = new Random(1998);
        var today = DateTime.Today;

        // ----- staff -----
        db.Employees.AddRange(
            new Employee { FullName = "Nadia El Idrissi", Username = "admin", Email = "nadia@daratlas.ma", Role = EmployeeRole.Admin, PasswordHash = PasswordHasher.Hash("admin123") },
            new Employee { FullName = "Leïla Haddad", Username = "direction", Email = "leila@daratlas.ma", Role = EmployeeRole.Manager, PasswordHash = PasswordHasher.Hash("direction123") },
            new Employee { FullName = "Karim Ouazzani", Username = "reception", Email = "karim@daratlas.ma", Role = EmployeeRole.Reception, PasswordHash = PasswordHasher.Hash("reception123") });

        // ----- room types -----
        var patio = new RoomType
        {
            Name = "Chambre Patio",
            ShortDescription = "Au rez-de-chaussée, porte en cèdre ouvrant sur le patio et ses orangers.",
            Description = "Murs en tadelakt ocre, plafond peint à la main et une grande porte à double battant qui donne directement sur le patio. " +
                          "Le matin, on entend la fontaine avant le muezzin. Salle de douche en zellige vert, sans baignoire.",
            Capacity = 2, BedLayout = "Lit double 160", AreaM2 = 18, BasePrice = 850,
            Amenities = "Climatisation réversible;Douche à l'italienne;Wi-Fi;Coffre-fort;Petit-déjeuner servi au patio"
        };
        var jardin = new RoomType
        {
            Name = "Chambre Jardin",
            ShortDescription = "Premier étage, fenêtres à moucharabieh sur le jardin intérieur.",
            Description = "Plus calme que les chambres du patio, elle donne sur le petit jardin de cyprès et de bougainvilliers. " +
                          "Deux lits simples qu'on peut rapprocher, un bureau en noyer et une banquette sous la fenêtre.",
            Capacity = 2, BedLayout = "Deux lits 90 ou lit 180", AreaM2 = 22, BasePrice = 1050,
            Amenities = "Climatisation réversible;Baignoire;Bureau;Wi-Fi;Thé à la menthe à l'arrivée"
        };
        var atlas = new RoomType
        {
            Name = "Suite Atlas",
            ShortDescription = "Salon séparé et cheminée ; par temps clair, l'Atlas enneigé depuis la fenêtre.",
            Description = "Une chambre et un petit salon marocain séparés par une arche. La cheminée est allumée de novembre à mars. " +
                          "Un lit d'appoint peut être installé pour un enfant ou un troisième adulte.",
            Capacity = 3, BedLayout = "Lit 180 + banquette-lit", AreaM2 = 34, BasePrice = 1650,
            Amenities = "Salon séparé;Cheminée;Baignoire et douche;Peignoirs;Wi-Fi;Machine à café"
        };
        var terrasse = new RoomType
        {
            Name = "Suite Terrasse",
            ShortDescription = "Sur le toit du riad, avec sa propre terrasse face au minaret.",
            Description = "La plus grande du riad, au dernier étage. La terrasse privée a une table pour le dîner et deux transats ; " +
                          "on y voit le soleil se coucher derrière le minaret de la Kasbah. Deux chambres communicantes, idéale en famille.",
            Capacity = 4, BedLayout = "Lit 180 + deux lits 90", AreaM2 = 45, BasePrice = 2200,
            Amenities = "Terrasse privée;Deux chambres;Baignoire;Douche;Wi-Fi;Minibar;Dîner possible sur la terrasse"
        };
        var types = new[] { patio, jardin, atlas, terrasse };
        db.RoomTypes.AddRange(types);

        AttachImage(patio, "patio-1.jpg");
        AttachImage(jardin, "jardin-1.jpg");
        AttachImage(atlas, "atlas-1.jpg");
        AttachImage(terrasse, "terrasse-1.jpg");
        CopySeedImage("maison.jpg");

        foreach (var t in types)
        {
            for (var year = today.Year - 1; year <= today.Year + 1; year++)
            {
                t.Rates.Add(new SeasonalRate { Label = $"Fêtes de fin d'année {year}", StartDate = new DateTime(year, 12, 20), EndDate = new DateTime(year + 1, 1, 4), PricePerNight = Math.Round(t.BasePrice * 1.30m / 10) * 10 });
                t.Rates.Add(new SeasonalRate { Label = $"Printemps {year}", StartDate = new DateTime(year, 3, 15), EndDate = new DateTime(year, 5, 15), PricePerNight = Math.Round(t.BasePrice * 1.15m / 10) * 10 });
                t.Rates.Add(new SeasonalRate { Label = $"Été {year}", StartDate = new DateTime(year, 7, 1), EndDate = new DateTime(year, 8, 31), PricePerNight = Math.Round(t.BasePrice * 0.85m / 10) * 10 });
            }
        }
        db.SaveChanges();

        // ----- rooms -----
        var rooms = new List<Room>();
        void AddRoom(string n, int floor, RoomType t, RoomStatus s = RoomStatus.Available, string notes = "") =>
            rooms.Add(new Room { Number = n, Floor = floor, RoomTypeId = t.Id, Status = s, Notes = notes });

        for (var i = 1; i <= 6; i++) AddRoom($"10{i}", 1, patio);
        for (var i = 1; i <= 5; i++) AddRoom($"20{i}", 2, jardin);
        AddRoom("206", 2, atlas); AddRoom("207", 2, atlas);
        AddRoom("301", 3, atlas); AddRoom("302", 3, atlas);
        AddRoom("303", 3, terrasse); AddRoom("304", 3, terrasse);
        db.Rooms.AddRange(rooms);
        db.SaveChanges();

        // ----- clients -----
        var people = new (string First, string Last, string Country)[]
        {
            ("Sara", "Bennani", "Maroc"), ("Youssef", "Alaoui", "Maroc"), ("Imane", "Berrada", "Maroc"), ("Mehdi", "Chraibi", "Maroc"),
            ("Salma", "Fassi", "Maroc"), ("Omar", "Kettani", "Maroc"), ("Hind", "Lahlou", "Maroc"), ("Anas", "Sqalli", "Maroc"),
            ("Claire", "Dubois", "France"), ("Julien", "Moreau", "France"), ("Camille", "Lefèvre", "France"), ("Thomas", "Girard", "France"),
            ("Élodie", "Roux", "France"), ("Antoine", "Fournier", "Belgique"), ("Lucía", "García", "Espagne"), ("Javier", "Martín", "Espagne"),
            ("Giulia", "Rossi", "Italie"), ("Marco", "Bianchi", "Italie"), ("Hannah", "Schmidt", "Allemagne"), ("Lukas", "Weber", "Allemagne"),
            ("Emily", "Clarke", "Royaume-Uni"), ("James", "Walker", "Royaume-Uni"), ("Sophie", "Janssen", "Pays-Bas"), ("Pieter", "de Vries", "Pays-Bas"),
            ("Nour", "Haddad", "Liban"), ("Karim", "Mansour", "Égypte"), ("Amel", "Bouzid", "Tunisie"), ("Riad", "Benali", "Algérie"),
            ("Mariam", "Diallo", "Sénégal"), ("Ibrahima", "Ndiaye", "Sénégal"), ("Laura", "Silva", "Portugal"), ("Daniel", "Costa", "Portugal"),
            ("Ines", "Amrani", "Maroc"), ("Hamza", "Tahiri", "Maroc"), ("Kenza", "El Ouali", "Maroc"), ("Rachid", "Zerouali", "Maroc"),
            ("Emma", "Johnson", "États-Unis"), ("Noah", "Miller", "Canada"), ("Aiko", "Tanaka", "Japon"), ("Chloé", "Lambert", "Suisse")
        };
        var clients = people.Select((p, i) => new Client
        {
            FirstName = p.First,
            LastName = p.Last,
            Country = p.Country,
            Email = $"{Slug(p.First)}.{Slug(p.Last)}@example.com",
            Phone = p.Country == "Maroc" ? $"+212 6 {rnd.Next(10, 99)} {rnd.Next(10, 99)} {rnd.Next(10, 99)} {rnd.Next(10, 99)}" : $"+{rnd.Next(30, 49)} {rnd.Next(600, 799)} {rnd.Next(100, 999)} {rnd.Next(100, 999)}",
            IdNumber = p.Country == "Maroc" ? $"{(char)('A' + rnd.Next(0, 26))}{(char)('A' + rnd.Next(0, 26))}{rnd.Next(100000, 999999)}" : $"P{rnd.Next(10000000, 99999999)}",
            CreatedAt = today.AddDays(-rnd.Next(30, 400))
        }).ToList();
        clients[0].PasswordHash = PasswordHasher.Hash("client123"); // demo web account
        clients[0].Notes = "Préfère une chambre au calme. Allergique aux plumes.";
        db.Clients.AddRange(clients);
        db.SaveChanges();

        // ----- reservations & payments -----
        var staff = new[] { "Karim Ouazzani", "Leïla Haddad", "Nadia El Idrissi" };
        var typeById = types.ToDictionary(t => t.Id);
        var used = new HashSet<string>();
        var start = today.AddDays(-185);
        var end = today.AddDays(50);

        foreach (var room in rooms)
        {
            var type = typeById[room.RoomTypeId];
            var d = start.AddDays(rnd.Next(0, 5));
            while (d < end)
            {
                // fuller at weekends and in high season, a bit emptier for the big suites
                var gap = rnd.Next(0, type.Capacity >= 3 ? 6 : 4);
                d = d.AddDays(gap);
                var nights = rnd.Next(1, 100) switch { < 30 => 2, < 55 => 3, < 72 => 4, < 85 => 1, < 94 => 5, _ => 7 };
                var ci = d;
                var co = d.AddDays(nights);
                d = co;
                if (ci >= end) break;
                if (ci > today.AddDays(14) && rnd.Next(100) < 45) continue; // the far future is not booked yet

                var client = clients[rnd.Next(clients.Count)];
                ReservationStatus status;
                if (co < today) status = rnd.Next(100) < 9 ? ReservationStatus.Cancelled : ReservationStatus.CheckedOut;
                else if (co == today) status = rnd.Next(100) < 50 ? ReservationStatus.CheckedIn : ReservationStatus.CheckedOut;
                else if (ci <= today) status = ReservationStatus.CheckedIn;
                else status = rnd.Next(100) switch { < 82 => ReservationStatus.Confirmed, < 94 => ReservationStatus.Pending, _ => ReservationStatus.Cancelled };

                // leave a couple of arrivals of the day un-checked-in so the desk has work
                if (ci == today && status == ReservationStatus.CheckedIn && rnd.Next(100) < 60) status = ReservationStatus.Confirmed;

                var adults = Math.Min(type.Capacity, rnd.Next(1, 100) < 75 ? 2 : 1);
                var children = type.Capacity > adults && rnd.Next(100) < 30 ? 1 : 0;
                var source = (ReservationSource)rnd.Next(0, 3);
                string reference;
                do reference = $"DA{ci:yyMM}-{RandomCode(rnd)}"; while (!used.Add(reference));

                var res = new Reservation
                {
                    Reference = reference,
                    ClientId = client.Id,
                    RoomId = room.Id,
                    CheckIn = ci,
                    CheckOut = co,
                    Adults = adults,
                    Children = children,
                    Status = status,
                    Source = source,
                    TotalAmount = Pricing.Quote(type, ci, co),
                    CreatedAt = ci.AddDays(-rnd.Next(3, 60)).AddHours(rnd.Next(8, 22)),
                    CreatedBy = source == ReservationSource.Web ? "Site web" : staff[rnd.Next(staff.Length)],
                    SpecialRequests = rnd.Next(100) < 12 ? new[] { "Arrivée tardive vers 23h", "Lit bébé si possible", "Anniversaire de mariage", "Transfert depuis l'aéroport", "Petit-déjeuner sans gluten" }[rnd.Next(5)] : ""
                };
                if (res.CreatedAt > DateTime.Now) res.CreatedAt = DateTime.Now.AddDays(-rnd.Next(1, 5));

                var method = (PaymentMethod)rnd.Next(0, 3);
                var cashier = staff[rnd.Next(staff.Length)];
                switch (status)
                {
                    case ReservationStatus.CheckedOut:
                        if (rnd.Next(100) < 40)
                        {
                            var deposit = Math.Round(res.TotalAmount * 0.3m);
                            res.Payments.Add(new Payment { Amount = deposit, Method = PaymentMethod.Transfer, PaidAt = res.CreatedAt.AddDays(1), Reference = $"VIR-{rnd.Next(100000, 999999)}", ReceivedBy = cashier });
                            res.Payments.Add(new Payment { Amount = res.TotalAmount - deposit, Method = method, PaidAt = co.AddHours(11), ReceivedBy = cashier });
                        }
                        else res.Payments.Add(new Payment { Amount = res.TotalAmount, Method = method, PaidAt = co.AddHours(11), ReceivedBy = cashier });
                        break;
                    case ReservationStatus.CheckedIn:
                        if (rnd.Next(100) < 70)
                            res.Payments.Add(new Payment { Amount = Math.Round(res.TotalAmount * 0.3m), Method = method, PaidAt = ci.AddHours(15), ReceivedBy = cashier });
                        break;
                    case ReservationStatus.Confirmed:
                        if (rnd.Next(100) < 55)
                        {
                            var paidAt = res.CreatedAt.AddDays(1);
                            if (paidAt > DateTime.Now) paidAt = DateTime.Now.AddHours(-2);
                            res.Payments.Add(new Payment { Amount = Math.Round(res.TotalAmount * 0.3m), Method = PaymentMethod.Transfer, PaidAt = paidAt, Reference = $"VIR-{rnd.Next(100000, 999999)}", ReceivedBy = cashier });
                        }
                        break;
                }
                db.Reservations.Add(res);
            }
        }
        db.SaveChanges();

        // one ground-floor room without a guest in it goes under repair for a few days
        var r104 = rooms.Where(r => r.Floor == 1)
            .FirstOrDefault(r => !db.Reservations.Any(x => x.RoomId == r.Id && x.Status == ReservationStatus.CheckedIn))
            ?? rooms.First(r => r.Floor == 1);
        r104.Status = RoomStatus.OutOfService;
        r104.Notes = "Fuite dans la douche, plombier attendu.";
        foreach (var res in db.Reservations.Where(r => r.RoomId == r104.Id && r.CheckIn >= today && r.Status != ReservationStatus.Cancelled).ToList())
            res.Status = ReservationStatus.Cancelled;
        db.RoomClosures.Add(new RoomClosure { RoomId = r104.Id, StartDate = today, EndDate = today.AddDays(4), Reason = "Travaux de plomberie" });

        // rooms whose guests left this morning need cleaning
        foreach (var room in rooms.Where(r => r.Status == RoomStatus.Available))
        {
            var leftToday = db.Reservations.Any(r => r.RoomId == room.Id && r.CheckOut == today && r.Status == ReservationStatus.CheckedOut);
            if (leftToday) room.Status = RoomStatus.Cleaning;
        }
        db.SaveChanges();

        Log.Information("Données de démonstration créées : {Rooms} chambres, {Clients} clients, {Res} réservations",
            rooms.Count, clients.Count, db.Reservations.Count());
    }

    private static string RandomCode(Random rnd)
    {
        const string chars = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, 5).Select(_ => chars[rnd.Next(chars.Length)]).ToArray());
    }

    private static string Slug(string s)
    {
        var normalized = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        return new string(normalized.Where(c => c is >= 'a' and <= 'z').ToArray());
    }

    private static void AttachImage(RoomType type, string file)
    {
        if (CopySeedImage(file))
            type.Images.Add(new RoomImage { FileName = file, IsCover = true, SortOrder = 0 });
    }

    private static bool CopySeedImage(string file)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "SeedImages", file);
        var target = Path.Combine(AppPaths.ImagesDir, file);
        if (!File.Exists(source)) return false;
        if (!File.Exists(target)) File.Copy(source, target);
        return true;
    }
}
