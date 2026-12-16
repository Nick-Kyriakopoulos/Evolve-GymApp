# ADR 0014: WolverineFx με RabbitMQ και transactional outbox

* **Κατάσταση:** Αποδεκτή
* **Ημερομηνία:** 2026-12-16
* **Σχετικά:** [ADR 0002](0002-layered-services-with-feature-folders.md) (layers και `IMembersDbContext`), [ADR 0005](0005-central-package-management.md) (κεντρικές εκδόσεις), [ADR 0010](0010-aspire-client-integrations-in-infrastructure.md) (καταχώρηση του `DbContext`), [ADR 0013](0013-database-naming-and-migration-worker.md) τμήμα 4 (πίνακες του WolverineFx), απόφαση 3.3 του `Apofaseis_Diplomatikis.md` (transactional outbox)

## Πλαίσιο

Τα services επικοινωνούν με events μέσω RabbitMQ. Ένα service που γράφει στη βάση και μετά στέλνει μήνυμα μπορεί να σταματήσει ανάμεσα στα δύο: τα δεδομένα αλλάζουν και το event χάνεται. Το transactional outbox γράφει το μήνυμα σε πίνακα της ίδιας βάσης, στο ίδιο transaction με τα δεδομένα, και το στέλνει μετά.

Από το walking skeleton έμεναν τρία κομμάτια: WolverineFx με RabbitMQ, Keycloak και gateway.

## Απόφαση

* **Σειρά:** WolverineFx, μετά Keycloak, μετά gateway. Το WolverineFx αλλάζει τη μορφή των handlers, άρα πρέπει να προηγηθεί του Classes. Το gateway ελέγχει το token του Keycloak, άρα ακολουθεί. Μέχρι το Keycloak δεν γίνεται κανένα deployment.
* **Έκδοση 6.68.4**, μία φορά στην `WolverineVersion` του `Directory.Packages.props`. Η 7.x απαιτεί Npgsql 11, ενώ ο provider του EF Core (Entity Framework Core) που χρησιμοποιούμε είναι 10.0.4. Το NuGet επιτρέπει τον συνδυασμό, αλλά η σύγκριση των στρατηγικών ταυτοχρονισμού χρειάζεται provider και driver της ίδιας κύριας έκδοσης. Μετάβαση στην 7 μαζί με τον EF Core 11.
* **Ρύθμιση στο Infrastructure**, με δύο μεθόδους εισόδου: `AddMembersInfrastructure` για το Api (βάση, outbox, broker, handlers) και `AddMembersMigrations` για το MigrationService (βάση και πίνακες μηνυμάτων). Οι ρυθμίσεις των πινάκων είναι κοινές, ώστε ο worker να φτιάχνει ακριβώς ό,τι περιμένει το Api.
* **Commands μέσω του WolverineFx, queries απευθείας.** Το endpoint καλεί `IMessageBus.InvokeAsync` για κάθε `...Command`, που εκτελείται αμέσως στο ίδιο request. Κάθε `...Query` καλεί τον handler του απευθείας, χωρίς transaction που δεν χρειάζεται.
* **Ο handler ενός command δεν καλεί `SaveChangesAsync`.** Το καλεί η transactional middleware (`AutoApplyTransactions`) μετά τον handler. Αν ο handler πετάξει exception, το transaction ακυρώνεται.
* **RabbitMQ** ως πόρος `rabbitmq` του AppHost, ένας για όλα τα services, με το όνομα του προϊόντος όπως το `postgres`. Το `WaitFor` εξυπηρετεί μόνο την τοπική εκκίνηση.
* **Περιβάλλον:** το AppHost δίνει στο Api το δικό του περιβάλλον (`ASPNETCORE_ENVIRONMENT`), δηλαδή Development τοπικά και στα tests. Πριν, το Api έτρεχε σε Production επειδή δεν έχει `launchSettings.json`. Μαζί προστέθηκε health check στο `/health`, που υπάρχει μόνο σε Development (ADR 0007): το Api θεωρείται έτοιμο όταν απαντά και βλέπει τη βάση.

## Εναλλακτικές που εξετάστηκαν

* **Keycloak πρώτα:** απορρίφθηκε. Θα έκλεινε νωρίτερα η ασφάλεια, αλλά θα καθυστερούσε κι άλλο ο ερευνητικός πυρήνας.
* **WolverineFx 7.1.1:** απορρίφθηκε για τώρα, λόγω του Npgsql 11. Επιπλέον, η 7.0.0 είχε κυκλοφορήσει στις 11 Δεκεμβρίου 2026.
* **Και οι αναγνώσεις μέσω του WolverineFx:** απορρίφθηκε. Ένας τρόπος κλήσης παντού, αλλά το `AutoApplyTransactions` θα άνοιγε transaction σε κάθε ανάγνωση.
* **Ονομασία `messaging` για τον broker:** απορρίφθηκε. Περιγράφει τον ρόλο και όχι το προϊόν, όμως ο κώδικας καλεί ούτως ή άλλως μεθόδους του RabbitMQ.

## Συνέπειες

* **Θετικές:** η αποθήκευση και το outbox μοιράζονται το ίδιο transaction χωρίς κώδικα σε κάθε handler. Το Application δεν αναφέρει το WolverineFx. Τα integration tests περιμένουν πραγματικά έτοιμο Api.
* **Αρνητικές:**
  * Ο handler ενός command δεν δείχνει μόνος του πότε αποθηκεύονται τα δεδομένα. Αν κληθεί χωρίς το WolverineFx, δεν αποθηκεύει τίποτα.
  * Δύο τρόποι κλήσης από τα endpoints.
  * Το `WolverineFx.EntityFrameworkCore` φέρνει στο Infrastructure, άρα και στο Api, το `Microsoft.EntityFrameworkCore.Design`, που το ADR 0013 κρατούσε μόνο στο MigrationService.
* **Ανοιχτά σημεία:**
  * **Παραγωγή κώδικα:** το WolverineFx παράγει κώδικα γύρω από κάθε handler την ώρα που τρέχει (`WolverineFx.RuntimeCompilation`). Για την παραγωγή εξετάζεται το `codegen write` στο build, μαζί με το deployment. Στην 7 είναι υποχρεωτικό.
  * **Retry** σε παροδικές διακοπές της βάσης ή του broker (ADR 0010).
  * **Πηγές tracing του WolverineFx** στο ServiceDefaults (ADR 0007).
  * **`SaveChangesAsync` στο `IMembersDbContext`:** δεν το καλεί πια κανένας handler. Αφαιρείται αν δεν το χρειαστεί άλλο use case.
* **Επαλήθευση (16/12/2026):**
  * `project.assets.json` του Infrastructure: Npgsql και `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, EF Core 10.0.15, WolverineFx 6.68.4.
  * Logs του `members-api`: αναζήτηση handlers στο `Evolve.Members.Application`, καταχώρηση ως `node 1`. Logs του RabbitMQ: συνδέσεις με όνομα `Wolverine`.
  * Τα 4 integration tests πέρασαν σε 49 δευτερόλεπτα, με την εγγραφή μέσω `InvokeAsync` και χωρίς `SaveChangesAsync` στον handler. Τα 400 με `code` παραμένουν, άρα το `DomainException` φτάνει αυτούσιο στον `DomainExceptionHandler`.
  * Δεν έχει δοκιμαστεί ακόμα: αποστολή μηνύματος μέσω του outbox, και συμπεριφορά με σταματημένο broker.
