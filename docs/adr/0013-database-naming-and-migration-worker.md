# ADR 0013: Ονόματα στη βάση και εκτέλεση των migrations

* **Κατάσταση:** Αποδεκτή
* **Ημερομηνία:** 2026-12-15
* **Σχετικά:** [ADR 0002](0002-layered-services-with-feature-folders.md) (layers ανά service), [ADR 0007](0007-aspire-apphost-pinning-cli-servicedefaults.md) τμήμα 3, κανόνας 1, [ADR 0009](0009-postgresql-database-role-per-service.md) (ρόλος βάσης ανά service), [ADR 0010](0010-aspire-client-integrations-in-infrastructure.md) (καταχώρηση του `DbContext`)

## Πλαίσιο

Η πρώτη migration του Members γράφει για πρώτη φορά πίνακες σε βάση του Evolve. Δύο επιλογές πρέπει να γίνουν πριν από αυτήν, γιατί αργότερα κοστίζουν:

1. **Ονόματα.** Ο EF Core (Entity Framework Core) δίνει στους πίνακες και στις στήλες τα ονόματα της C# (`Members`, `FirstName`). Η PostgreSQL κάνει πεζό κάθε όνομα χωρίς εισαγωγικά, άρα η SQL με το χέρι θα χρειαζόταν εισαγωγικά παντού. Ο ερευνητικός πυρήνας γράφει SQL με το χέρι (`SELECT FOR UPDATE`, exclusion constraint).
2. **Εκτέλεση.** Κάποιος πρέπει να εφαρμόσει τις migrations πριν ξεκινήσει το Api, τοπικά, στα integration tests και στην παραγωγή.

## Απόφαση

### 1. Ονόματα `snake_case`

* Πακέτο `EFCore.NamingConventions` στο Infrastructure και `UseSnakeCaseNamingConvention()` στην καταχώρηση του `DbContext`. Το `Member.FirstName` γίνεται `members.first_name`.
* Η κύρια έκδοση του πακέτου ακολουθεί τον EF Core: η 10.0.1 δέχεται EF Core από 10.0.1 και κάτω από 11.

### 2. Ξεχωριστό πρόγραμμα ανά service

* Κάθε service με βάση έχει ένα project `Evolve.<Service>.MigrationService`. Εφαρμόζει τις migrations με `MigrateAsync` και τερματίζει. Αν αποτύχει, τερματίζει με σφάλμα και το Api δεν ξεκινά.
* Αναφέρει το Infrastructure, ώστε να χρησιμοποιεί την ίδια καταχώρηση με το Api, και το ServiceDefaults για logs και tracing.
* Είναι το startup project του `dotnet ef`, άρα το πακέτο `Microsoft.EntityFrameworkCore.Design` μπαίνει μόνο σε αυτό και όχι στο Api.
* Τα αρχεία των migrations ζουν στο Infrastructure, στον φάκελο `Persistence/Migrations`, δίπλα στο `DbContext` (ADR 0002). Στο `.editorconfig` δηλώνονται ως παραγόμενος κώδικας.
* Το `dotnet-ef` είναι local tool του repo (`dotnet-tools.json` στη ρίζα), στην ίδια έκδοση με τον EF Core.

### 3. Δύο ρόλοι βάσης ανά service

* `<service>_migrator` (π.χ. `members_migrator`): ιδιοκτήτης της βάσης, άρα και των πινάκων. Τον χρησιμοποιεί μόνο το MigrationService.
* `<service>` (π.χ. `members`): τον χρησιμοποιεί το Api. Έχει `CONNECT` στη βάση και `SELECT`, `INSERT`, `UPDATE`, `DELETE` στους πίνακες. Δεν δημιουργεί, δεν αλλάζει και δεν σβήνει πίνακες.
* Κάθε ρόλος έχει δικό του password και δικό του connection string. Και τα δύο προγράμματα διαβάζουν το ίδιο όνομα, `ConnectionStrings:members-db`: ο κώδικας δεν ξέρει με ποιον ρόλο συνδέεται, το αποφασίζει το AppHost.
* Τα δικαιώματα δίνονται στην αρχή της πρώτης migration, πριν από το πρώτο `CREATE TABLE`, με `ALTER DEFAULT PRIVILEGES GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO members`. Ισχύει για κάθε πίνακα που θα δημιουργήσει στο εξής ο `members_migrator`, άρα οι επόμενες migrations δεν χρειάζονται `GRANT`. Δεν μπαίνει στο creation script του AppHost, γιατί η εντολή ισχύει ανά βάση και το script τρέχει συνδεδεμένο σε άλλη βάση.
* Ο ρόλος `members` πρέπει να υπάρχει πριν τρέξει η πρώτη migration, σε κάθε περιβάλλον.

### 4. Πίνακες του WolverineFx (προσθήκη 16 Δεκεμβρίου 2026)

* Τους πίνακες του transactional outbox τους δημιουργεί και τους ενημερώνει το MigrationService του service, με τον ρόλο `<service>_migrator`: πρώτα `MigrateAsync` για τους πίνακες του EF Core, μετά `SetupResources()` για τους πίνακες του WolverineFx.
* Το Api τρέχει με `AutoBuildMessageStorageOnStartup = AutoCreate.None`, άρα δεν προσπαθεί να αλλάξει πίνακες στην εκκίνηση.
* Κάθε εργαλείο έχει δικό του schema: ο EF Core το `public`, το WolverineFx το `wolverine`. Η τεκμηρίωση του WolverineFx προειδοποιεί για συγκρούσεις όταν ο EF Core και το Weasel (το εργαλείο migrations του WolverineFx) διαχειρίζονται τους ίδιους πίνακες. Γι' αυτό δεν καλείται το `UseEntityFrameworkCoreWolverineManagedMigrations()`.
* Ο ρόλος `<service>` χρειάζεται `USAGE` στο schema `wolverine` και στα sequences του, γιατί δύο πίνακες του WolverineFx έχουν στήλη `SERIAL`. Και τα δύο δίνονται με migration, που τρέχει πριν από το `SetupResources()`, ώστε να ισχύουν για ό,τι δημιουργηθεί μετά.
* Ο worker δεν καλεί `host.StartAsync()`. Θα ξεκινούσε και το WolverineFx, που αναζητά τους πίνακές του πριν δημιουργηθούν. Το tracing ενεργοποιείται ζητώντας το `TracerProvider` από το DI (Dependency Injection).

## Εναλλακτικές που εξετάστηκαν

* **Ονόματα της C# όπως είναι:** απορρίφθηκε λόγω των εισαγωγικών σε κάθε SQL με το χέρι.
* **`snake_case` με το χέρι σε κάθε διαμόρφωση (`ToTable`, `HasColumnName`):** απορρίφθηκε. Επανάληψη σε κάθε στήλη, που ξεχνιέται σιωπηλά.
* **Migrations στην εκκίνηση του Api:** απορρίφθηκε. Το Api θα χρειαζόταν μόνιμα δικαίωμα να αλλάζει ή να σβήνει πίνακες. Είναι αποδεκτό για μικρές εφαρμογές, γιατί ο EF Core από την έκδοση 9 κλειδώνει τη βάση κατά την εκτέλεση.
* **`AddEFMigrations` του Aspire (`Aspire.Hosting.EntityFrameworkCore`):** απορρίφθηκε για τώρα. Είναι η πρόταση της Microsoft για εφαρμογές Aspire, αλλά στις 15/12/2026 δεν βρέθηκε σταθερή έκδοση, μόνο preview (17.0.1). Επανεξετάζεται όταν βγει σταθερή.
* **SQL script ή migration bundle:** δεν απορρίφθηκε για την παραγωγή. Παράγεται από τα ίδια αρχεία migrations και εξετάζεται μαζί με το deployment.

* **Ένας ρόλος ανά service για worker και Api:** απορρίφθηκε. Το Api θα κρατούσε δικαίωμα να σβήσει τους πίνακές του, και η αλλαγή αργότερα θα απαιτούσε μεταφορά ιδιοκτησίας.
* **Οι έτοιμοι ρόλοι `pg_read_all_data` και `pg_write_all_data` της PostgreSQL για το Api:** απορρίφθηκε. Ισχύουν για όλο τον server και όχι για μία βάση.
* **`GRANT` σε κάθε migration:** απορρίφθηκε. Ένα `GRANT` που ξεχάστηκε φαίνεται μόνο όταν αποτύχει το Api.
* **Πίνακες του WolverineFx ως SQL script μέσα σε migration του EF Core (προσθήκη 16 Δεκεμβρίου 2026):** απορρίφθηκε. Δίνει ένα εργαλείο και ένα ιστορικό, αλλά το script πρέπει να βγαίνει ξανά με το χέρι σε κάθε αναβάθμιση του WolverineFx που αλλάζει τους πίνακές του.
* **Πίνακες του WolverineFx από το Api στην εκκίνηση (προσθήκη 16 Δεκεμβρίου 2026):** απορρίφθηκε, αν και είναι η προεπιλογή του WolverineFx. Το Api θα χρειαζόταν δικαίωμα να αλλάζει πίνακες, δηλαδή θα ακυρωνόταν το τμήμα 3.

## Συνέπειες

* **Θετικές:**
  * Η ίδια διαδρομή εφαρμόζει τις migrations τοπικά και στα integration tests.
  * Το Api μπορεί να συνδέεται με λιγότερα δικαιώματα από όποιον αλλάζει τους πίνακες.
  * Αποτυχημένη migration φαίνεται ως αποτυχημένη εκκίνηση και όχι ως σφάλματα σε requests.
* **Αρνητικές:**
  * Ένα επιπλέον project ανά service, τέσσερα συνολικά πάνω από τα 16 του ADR 0002.
  * Δύο passwords και δύο connection strings ανά service στο AppHost, και το όνομα του ρόλου `members` γράφεται μέσα σε migration.
  * Το `EFCore.NamingConventions` συντηρείται από την κοινότητα. Κάθε αναβάθμιση του EF Core σε νέα κύρια έκδοση περιμένει και τη δική του.
* **Ανοιχτά σημεία:**
  * **Νέο schema ή sequences:** τα προεπιλεγμένα δικαιώματα καλύπτουν μόνο πίνακες. Ένα νέο schema θέλει και `USAGE`.
  * **Εκτέλεση στην παραγωγή:** μαζί με το ADR του deployment.
  * ~~**Πίνακες του WolverineFx** (outbox): ποιος τους δημιουργεί~~ **Αποφασίστηκε στις 16/12/2026** (βλ. Απόφαση, τμήμα 4). Υλοποιήθηκε την ίδια μέρα (βλ. Επαλήθευση 16/12/2026).
* **Επαλήθευση (15/12/2026), πρώτη migration του Members:** `dotnet ef migrations add InitialCreate` με startup project το MigrationService και ψεύτικο connection string στα ορίσματα. Παρήχθη πίνακας `members` με στήλες `id` (`uuid`), `first_name` και `last_name` (`character varying(100)`, υποχρεωτικές), `date_of_birth` (`date`), `guardian_id` (`uuid`, προαιρετική), primary key `pk_members`, foreign key `fk_members_members_guardian_id` χωρίς cascade και index `ix_members_guardian_id`.
* **Επαλήθευση (15/12/2026), worker και δύο ρόλοι:**
  * `dotnet run` του AppHost: `members-migrations` σε `Finished` με `Applying migration '20261215113957_InitialCreate'`, και μετά `members-api` σε `Running`. Σε άδεια βάση εμφανίζεται μία φορά `Failed executing DbCommand` για τον `__EFMigrationsHistory`, που δεν υπάρχει ακόμα. Ακίνδυνο.
  * `psql`, `\d members`: οι στήλες και τα constraints της migration. Το foreign key δεν έχει `ON DELETE`.
  * `psql` με `SET ROLE members`: `SELECT count(*) FROM members` επιστρέφει 0, `DROP TABLE members` δίνει `must be owner of table members`, `CREATE TABLE` δίνει `permission denied for schema public`. Τα `INSERT`, `UPDATE`, `DELETE` δεν δοκιμάστηκαν, ούτε η σύνδεση με το password του `members` (το `SET ROLE` έγινε από τον superuser). Βλ. την επόμενη επαλήθευση.
  * Screenshots: `2026-12-15_members-migrations-finished-resources.png`, `2026-12-15_members-migrations-worker-logs.png`.
* **Επαλήθευση (15/12/2026), ο ρόλος `members` από το Api:** τα `POST /members` και `GET /members/{id}` εκτέλεσαν `INSERT` και `SELECT`, και το trace δείχνει `Username=members` στη σύνδεση. Άρα ο ρόλος συνδέεται με το δικό του password και έχει τα δύο δικαιώματα. Τα `UPDATE` και `DELETE` δεν έχουν δοκιμαστεί ακόμα. Screenshots: `2026-12-15_get-member-trace-select.png`, `2026-12-15_register-member-trace-insert.png`.
* **Επαλήθευση (16/12/2026), πίνακες του WolverineFx 6.68.4:**
  * `dotnet ef migrations add AddWolverineSchema`: κενά `Up` και `Down`. Οι πίνακες μηνυμάτων μπήκαν στο snapshot με `ExcludeFromMigrations()`.
  * Logs του `members-migrations`: `InitialCreate`, `AddWolverineSchema` και μετά `Ran Setup() on resource Envelope Storage of type Wolverine`. Τα traces των εντολών φτάνουν στο dashboard και χωρίς `StartAsync`.
  * Logs του `members-api`, με τον ρόλο `members` και `AutoCreate.None`: `Wolverine assigned node id for envelope persistence is 1`. Ο αριθμός προέρχεται από τη στήλη `SERIAL`, άρα ο ρόλος γράφει στους πίνακες και χρησιμοποιεί το sequence. Το Api συνδέθηκε και στο RabbitMQ.
  * Screenshot: `2026-12-16_members-migrations-wolverine-storage-logs.png`.
