# Répartition du travail à 5

Périmètre défini sur la structure réelle du dépôt (≈ 7 000 lignes).
**Règle d'or : chaque fichier appartient à une seule personne — personne ne modifie le fichier d'un autre.**

## Les 5 pôles

### 1. Modèle & algorithmes — *6 à 7 jours*
**Fichiers :** `src/DarAtlas.Core/Entities/Entities.cs`, `Data/AppDbContext.cs`, `Data/DbInitializer.cs`, `Services/Booking.cs`, `Services/Security.cs`, `Services/Paging.cs`, `Labels.cs`, `AppPaths.cs` + **nouveau projet de tests unitaires**
**Rapport :** §modèle de données (diagramme de classes, énumérations, propriétés calculées, configuration EF), §cycle de vie d'une réservation, §algorithmes (calcul de disponibilité, tarification nuit par nuit, référence, hachage)
**Diagrammes :** diagramme de classes, diagrammes de séquence
**« J'ai fait » :** le cœur métier — disponibilité, tarification, sécurité.

### 2. Documents & échanges — *5 à 6 jours*
**Fichiers :** `src/DarAtlas.Core/Services/Documents.cs`, `Email.cs`, `DataExchange.cs`, `Alerts.cs` + `src/DarAtlas.Admin/Pages/AlertsPage.*`, `NotificationsPage.*`, `DataPage.*`, `Dialogs/QrWindow.*`
**Rapport :** §documents (QuestPDF, QR code), §notifications email (+ annexe SMTP), §import / export
**Diagrammes :** diagramme d'activité de l'envoi d'email
**« J'ai fait » :** le bon PDF avec QR code, les emails, l'import/export Excel-CSV.

### 3. Front-office web — *6 à 7 jours*
**Fichiers :** tout `src/DarAtlas.Web` (contrôleurs, vues, ViewModels, Program.cs)
**Rapport :** §besoins fonctionnels front-office, §captures 4.3 à 4.5, §dynamique « la réservation en ligne »
**Diagrammes :** diagramme de cas d'utilisation du front-office
**« J'ai fait » :** le site public — recherche, réservation en ligne, compte client.

### 4. Back-office : réservations — *6 à 7 jours*
**Fichiers :** `src/DarAtlas.Admin/Pages/ReservationsPage.*`, `PlanningPage.*`, `PaymentsPage.*`, `DashboardPage.*` + `Dialogs/ReservationDialog.*`, `PaymentDialog.*`, `ClosureDialog.*` + `Infrastructure/ReservationActions.cs`, `Rows.cs`
**Rapport :** §tableau de bord, §planning, §captures 4.6 à 4.9, §besoins fonctionnels back-office (flux de réservation)
**Diagrammes :** diagramme de cas d'utilisation du back-office
**« J'ai fait » :** le planning sur 14 jours, la fiche de réservation, les paiements.

### 5. Back-office : maison + socle — *5 à 6 jours*
**Fichiers :** `src/DarAtlas.Admin/Pages/ClientsPage.*`, `RoomsPage.*`, `RoomTypesPage.*`, `EmployeesPage.*` + `Dialogs/ClientDialog.*`, `RoomDialog.*`, `RoomTypeDialog.*`, `EmployeeDialog.*` + `Themes/`, `Controls/`, `LoginWindow.*`, `MainWindow.*`, `App.xaml*`, `Infrastructure/` (sauf `ReservationActions.cs`, `Rows.cs`)
**Rapport :** §authentification et droits, §chambres / types / tarifs, tableau « Écrans du back-office », §exigences non fonctionnelles
**« J'ai fait » :** tout le reste du back-office + l'habillage de l'application.

*Les volumes de lignes diffèrent car une page XAML CRUD s'écrit 3 fois plus vite qu'un algorithme de tarification : l'effort est équilibré.*

## Transverses

1. **Rapport** : chacun rédige les sections de son périmètre (≈ 100 lignes de LaTeX chacun) ; la personne 1 assemble, compile (`pdflatex` ×2) et gère intro/conclusion.
2. **Gel d'API Jour 1** : les signatures de `Core/Services` sont écrites par la personne 1 puis validées par les 5 ; branches `feature/p1-…`, `feature/p2-…`, etc.
3. **Intégration** : un seul intégrateur (personne 1) merge sur `main` ; démo collective chaque semaine.
4. **Recette finale** : la personne 5 exécute le tableau de tests T1–T10 du rapport avant la soutenance.
5. **Soutenance** : chaque personne présente son périmètre (colonne « J'ai fait »).

## Dépendances à respecter (ordre)

```
Semaine 1  P1 (modèle + signatures gelées)  ||  P5 (socle/thème)  ||  P3 (pages publiques)
Semaine 2  P2 (documents/email)  ||  P4 (pages réservation)  ||  P5 (CRUD maison)
Semaine 3  intégration + recette T1–T10 (P5) + rapport (chacun)
```
