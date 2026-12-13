# Dar Atlas · Application de réservation d'hôtel

Mini-projet .NET 2026-27. Un riad fictif de 17 chambres à Marrakech, avec :

- **Back-office (WPF, desktop)** pour le personnel : `src/DarAtlas.Admin`
- **Front-office (ASP.NET Core MVC, web)** pour les clients : `src/DarAtlas.Web`
- **Bibliothèque commune** (entités, Entity Framework Core, services) : `src/DarAtlas.Core`

Les deux applications utilisent **la même base SQLite**, créée et remplie automatiquement
au premier lancement (6 mois d'historique pour que le tableau de bord ait des chiffres).

## Prérequis

- Windows 10/11
- [SDK .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 (charges de travail « Développement web ASP.NET » et « Développement .NET Desktop »), ou la ligne de commande

## Lancer le projet

**Avec Visual Studio** : ouvrir `DarAtlas.sln`, clic droit sur la solution → *Configurer les projets de démarrage* →
*Plusieurs projets* → `DarAtlas.Web` et `DarAtlas.Admin` sur *Démarrer*, puis F5.

**En ligne de commande** (deux terminaux) :

```
dotnet run --project src/DarAtlas.Web       # site client sur http://localhost:5080
dotnet run --project src/DarAtlas.Admin     # back-office
```

Le premier `dotnet run` télécharge les paquets NuGet (connexion internet nécessaire).

## Comptes de démonstration

| Où | Identifiant | Mot de passe | Rôle |
|---|---|---|---|
| Back-office | `admin` | `admin123` | Administrateur (tout, y compris l'équipe) |
| Back-office | `direction` | `direction123` | Direction |
| Back-office | `reception` | `reception123` | Réception |
| Site web | `sara.bennani@example.com` | `client123` | Client |

## Où sont les données ?

Dans `%LOCALAPPDATA%\DarAtlas\` :

| Dossier / fichier | Contenu |
|---|---|
| `daratlas.db` | base SQLite (supprimez-la pour repartir de zéro) |
| `images\` | photos des chambres |
| `logs\` | fichiers journaux `web-AAAAMMJJ.log` et `admin-AAAAMMJJ.log` |
| `outbox\` | emails au format `.eml` quand aucun serveur SMTP n'est configuré |

## Envoyer de vrais emails

Par défaut, les emails sont écrits dans `outbox\` (ils s'ouvrent avec Outlook ou Thunderbird).

Pour les envoyer vraiment, il faut renseigner la section `Smtp`. **Ne mettez jamais le mot de passe
dans `appsettings.json`** : ce fichier est suivi par git. Deux façons sûres :

**Site web** — *user secrets* (valable en développement) :

```
cd src/DarAtlas.Web
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Port" "587"
dotnet user-secrets set "Smtp:User" "votre.adresse@gmail.com"
dotnet user-secrets set "Smtp:Password" "mot-de-passe-d-application"
```

**Back-office** — variables d'environnement (lues en priorité sur `appsettings.json`) :

```
setx Smtp__Host "smtp.gmail.com"
setx Smtp__Port "587"
setx Smtp__User "votre.adresse@gmail.com"
setx Smtp__Password "mot-de-passe-d-application"
```

Sinon, remplir la section `Smtp` de `src/DarAtlas.Web/appsettings.json` et de
`src/DarAtlas.Admin/appsettings.json` (à ne faire que pour une démo locale, jamais avant un commit).
Exemple avec Gmail (mot de passe d'application obligatoire) :

```json
"Smtp": {
  "Host": "smtp.gmail.com",
  "Port": 587,
  "User": "votre.adresse@gmail.com",
  "Password": "mot-de-passe-d-application",
  "FromName": "Dar Atlas",
  "FromAddress": "votre.adresse@gmail.com"
}
```

## Correspondance avec le cahier des charges

### Back-office (WPF)

| Exigence | Où dans l'application | Code |
|---|---|---|
| Gestion des employés / utilisateurs | menu **Équipe** (admin seulement) | `Pages/EmployeesPage`, `Dialogs/EmployeeDialog` |
| Gestion des clients | menu **Clients** | `Pages/ClientsPage`, `Dialogs/ClientDialog` |
| Types de chambres, images, tarifs | menu **Types, photos et tarifs** (3 onglets) | `Pages/RoomTypesPage`, `Dialogs/RoomTypeDialog` |
| Disponibilité des chambres | menu **Planning** (14 jours) + fermetures, menu **Chambres** (état) | `Pages/PlanningPage`, `Core/Services/Booking.cs` (`Availability`) |
| Gestion et suivi des réservations | menu **Réservations** : créer, modifier, arrivée, départ, annuler | `Pages/ReservationsPage`, `Infrastructure/ReservationActions.cs` |
| Gestion des paiements | menu **Paiements**, bouton **Encaisser** | `Pages/PaymentsPage`, `Dialogs/PaymentDialog` |
| Alertes | menu **Alertes** + pastille rouge dans le menu | `Core/Services/Alerts.cs` |
| Export / import Excel et CSV | menu **Import / export** | `Core/Services/DataExchange.cs` (ClosedXML, CsvHelper) |
| Génération du QR code | bouton **QR code** | `Core/Services/Documents.cs` (QRCoder) |
| PDF du bon avec QR code | bouton **Bon PDF** | `Core/Services/Documents.cs` (QuestPDF) |
| Notification par email | confirmation, annulation, test ; menu **Emails envoyés** | `Core/Services/Email.cs` (MailKit) |
| Tableau de bord | écran **Aujourd'hui** : occupation, arrivées, départs, caisse, 2 graphiques | `Pages/DashboardPage`, `Controls/BarChart.cs` |

### Front-office (web, ASP.NET Core MVC)

| Exigence | Page |
|---|---|
| Création de compte | `/compte/inscription` |
| Réservation avec confirmation par email | `/chambres` → choisir les dates → **Réserver** |
| PDF du bon de réservation | `/reservations/{id}/bon.pdf` (aussi joint à l'email) |
| En plus | liste « Mes séjours » avec recherche, filtre, tri, pagination ; annulation en ligne |

### Spécifications techniques

| Exigence | Choix |
|---|---|
| Base de données | SQLite (fichier unique, aucune installation). Passer à SQL Server = changer `UseSqlite` en `UseSqlServer` dans `AppDbContext` |
| Accès aux données | Entity Framework Core 8 (`Core/Data/AppDbContext.cs`) |
| Desktop | WPF (.NET 8) |
| Web | ASP.NET Core MVC (.NET 8) |
| Authentification | Web : cookie + mot de passe haché PBKDF2. Desktop : écran de connexion, 3 rôles |
| Recherche, filtre, tri, pagination | toutes les listes du back-office (clic sur l'en-tête = tri), « Mes séjours » sur le site |
| Email asynchrone | `async/await` avec MailKit (`EmailService.SendAsync`) |
| Fichiers logs | Serilog, un fichier par jour dans `logs\` |
| GitHub | voir plus bas |

## Structure

```
DarAtlas.sln
src/
  DarAtlas.Core/        entités, DbContext, données de démo, services (prix, dispo, PDF, QR, email, Excel/CSV, alertes)
  DarAtlas.Web/         Controllers/ Models/ Views/ wwwroot/
  DarAtlas.Admin/       Pages/ (écrans), Dialogs/ (fenêtres d'édition), Controls/, Infrastructure/, Themes/
```

## Mettre sur GitHub

```
git init
git add .
git commit -m "Dar Atlas : application de réservation d'hôtel"
git branch -M main
git remote add origin https://github.com/<votre-compte>/dar-atlas.git
git push -u origin main
```
