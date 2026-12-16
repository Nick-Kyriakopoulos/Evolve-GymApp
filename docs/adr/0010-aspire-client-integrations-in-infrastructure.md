# ADR 0010: Client integrations του Aspire στο layer Infrastructure

* **Κατάσταση:** Αποδεκτή
* **Ημερομηνία:** 2026-12-11
* **Σχετικά:** [ADR 0002](0002-layered-services-with-feature-folders.md) (layers ανά service), [ADR 0007](0007-aspire-apphost-pinning-cli-servicedefaults.md) τμήμα 3, κανόνας 1 (επανεξέταση στο πρώτο service με βάση), [ADR 0009](0009-postgresql-database-role-per-service.md) (ρόλος βάσης ανά service)

## Πλαίσιο

Το Members είναι το πρώτο service που θα διαβάζει από τη βάση του. Το AppHost του περνά ήδη το `ConnectionStrings:members-db` με τον ρόλο `members` (ADR 0009), αλλά κανένα project του service δεν το διαβάζει ακόμα.

Για τη σύνδεση ενός service με PostgreSQL μέσω EF Core (Entity Framework Core), το Aspire δίνει το client integration `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`. Στον πηγαίο κώδικα του branch `release/17.0` η μέθοδος είναι extension του `IHostApplicationBuilder`:

```csharp
builder.AddNpgsqlDbContext<TContext>(string connectionName, configureSettings, configureDbContextOptions)
```

Η μία κλήση:

1. διαβάζει το `ConnectionStrings:<connectionName>`,
2. καταχωρεί το `DbContext` στο DI (Dependency Injection) με τον provider `UseNpgsql`,
3. προσθέτει health check (`AddDbContextCheck<TContext>`), tracing (`AddNpgsql`) και metrics στο OpenTelemetry,
4. ενεργοποιεί, αν δεν έχει οριστεί `DisableRetry`, το `EnableRetryOnFailure`, δηλαδή retrying execution strategy.

Υπάρχει και δεύτερη μορφή: καταχώρηση με `AddDbContext` και `UseNpgsql` από τον κώδικά μας, και μετά `EnrichNpgsqlDbContext<TContext>()`, που προσθέτει μόνο τα 3 και 4 και δεν διαβάζει το `ConnectionStrings`.

Τρία δεδομένα του repo καθορίζουν πού πρέπει να γίνει η κλήση:

* Το ADR 0002 βάζει EF Core και PostgreSQL στο **Infrastructure** και αφήνει στο **Api** τα endpoints και τη σύνθεση. Οι δύο στρατηγικές ταυτοχρονισμού του ερευνητικού πυρήνα (optimistic, pessimistic) υλοποιούνται στο Infrastructure.
* Το σημείο 4 αγγίζει τον ταυτοχρονισμό. Με retrying execution strategy, ο EF Core δεν δέχεται transaction που ανοίγει ο κώδικας (`BeginTransaction`) έξω από το execution strategy. Η pessimistic στρατηγική (`SELECT FOR UPDATE`) χρειάζεται ακριβώς τέτοιο transaction. Η ρύθμιση του retry είναι άρα μέρος της στρατηγικής ταυτοχρονισμού και όχι γενική ρύθμιση του host.
* Ο κανόνας 1 του ADR 0007 («μόνο το layer Api αναφέρει το ServiceDefaults») ορίστηκε με επανεξέταση στο πρώτο service με βάση, δηλαδή τώρα.

## Απόφαση

* **Τα client integrations του Aspire που συνδέουν ένα service με δικό του πόρο υποδομής (βάση, cache) ζουν στο Infrastructure του service.** Για το Members: `PackageReference` στο `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` από το `Evolve.Members.Infrastructure`, με `PackageVersion` `$(AspireVersion)` στο `Directory.Packages.props` (ADR 0005, ADR 0008).
* **Το Infrastructure δίνει μία μέθοδο εισόδου:** `AddMembersInfrastructure(this IHostApplicationBuilder builder)`. Μέσα της γίνεται η καταχώρηση του `DbContext` με το όνομα σύνδεσης `"members-db"`. Το όνομα είναι το συμβόλαιο με το AppHost (`connectionName` του ADR 0009) και γράφεται μόνο εκεί.
* **Το Api παραμένει composition root:** το `Program.cs` καλεί `AddServiceDefaults()` και μετά `AddMembersInfrastructure()`. Δεν αναφέρει πακέτα της βάσης.
* **Ο κανόνας 1 του ADR 0007 ισχύει χωρίς αλλαγή.** Το client integration δεν χρειάζεται το ServiceDefaults: καταχωρεί μόνο του health check, tracing και metrics, και αυτά προστίθενται στις ίδιες ρυθμίσεις OpenTelemetry και health checks που ορίζει το ServiceDefaults στο Api. Το Infrastructure δεν αναφέρει το ServiceDefaults.
* **Καταχώρηση και retry (προσθήκη 15 Δεκεμβρίου 2026, με το πρώτο `DbContext`):** `AddDbContext` με `UseNpgsql` και μετά `EnrichNpgsqlDbContext` με `DisableRetry = true`. Το `AddMembersInfrastructure` διαβάζει το `ConnectionStrings:members-db` και σταματά την εκκίνηση με σαφές μήνυμα αν λείπει. Το retry δεν γίνεται στον EF Core, για τρεις λόγους:
  * Με ενεργό retry ο EF Core δεν δέχεται transaction που ανοίγει ο κώδικας με `BeginTransaction`, εκτός αν όλη η εργασία τυλιχτεί σε execution strategy. Η pessimistic στρατηγική χρειάζεται τέτοιο transaction.
  * Ο Npgsql θεωρεί παροδικά και τα deadlocks. Κρυφές επαναλήψεις θα αλλοίωναν τη σύγκριση των δύο στρατηγικών ταυτοχρονισμού.
  * Το WolverineFx έχει δική του μέθοδο καταχώρησης (`AddDbContextWithWolverineIntegration`), που μπορεί να πάρει τη θέση του `AddDbContext`, και δικό του retry για ολόκληρο το μήνυμα.

## Εναλλακτικές που εξετάστηκαν

* **Client integration στο Api** (κλήση στο `Program.cs`, όπως στο eShop της Microsoft): απορρίφθηκε. Το eShop δεν έχει layers. Στο Evolve το Api θα όριζε provider και retry, ενώ ο κώδικας που εξαρτάται από αυτά (στρατηγικές ταυτοχρονισμού, transactions) ζει στο Infrastructure. Η ρύθμιση και οι καταναλωτές της θα βρίσκονταν σε διαφορετικά projects.
* **Μοιρασμένη ρύθμιση:** `AddDbContext` στο Infrastructure και `EnrichNpgsqlDbContext` στο Api. Απορρίφθηκε. Η ρύθμιση της ίδιας σύνδεσης χωρίζεται σε δύο layers, και το retry (σημείο 4) ορίζεται μακριά από τον κώδικα που επηρεάζει.
* **Reference του Infrastructure στο ServiceDefaults:** απορρίφθηκε. Δεν χρειάζεται, γιατί το client integration είναι αυτόνομο. Θα έφερνε στο Infrastructure όλες τις εξαρτήσεις του ServiceDefaults (service discovery, resilience των `HttpClient`) και θα καταργούσε τον κανόνα 1 χωρίς λόγο.
* **Χωρίς client integration, μόνο ο EF Core provider:** απορρίφθηκε. Health check, tracing και metrics του Npgsql θα γράφονταν με το χέρι, με τον ίδιο κώδικα που ήδη συντηρεί το Aspire.

* **`AddNpgsqlDbContext` (προσθήκη 15 Δεκεμβρίου 2026):** απορρίφθηκε. Είναι μία γραμμή, αλλά την καταχώρηση την κάνει το Aspire, άρα δεν συνδυάζεται με τη μέθοδο καταχώρησης του WolverineFx.
* **`AddDbContext` με `EnrichNpgsqlDbContext` και ενεργό retry (προσθήκη 15 Δεκεμβρίου 2026):** απορρίφθηκε για τους λόγους της απόφασης.

## Συνέπειες

* **Θετικές:**
  * Όλες οι ρυθμίσεις της βάσης ενός service βρίσκονται σε ένα project, δίπλα στις στρατηγικές ταυτοχρονισμού που εξαρτώνται από αυτές.
  * Το `Program.cs` του Api μένει μικρό: μία κλήση ανά layer.
  * Το ίδιο μοτίβο (μέθοδος του Infrastructure πάνω στο `IHostApplicationBuilder`) χρησιμοποιεί το Clean Architecture template του Jason Taylor, άρα είναι αναγνωρίσιμο.
  * Ο κανόνας 1 του ADR 0007 κλείνει χωρίς αλλαγή.
* **Αρνητικές:**
  * Το Infrastructure εξαρτάται από πακέτο `Aspire.*` και από το `IHostApplicationBuilder`. Ένα πρόγραμμα που θέλει το `DbContext` χωρίς host (π.χ. εργαλείο migrations) χρειάζεται είτε host είτε δική του καταχώρηση.
  * Το πακέτο φέρνει transitive εξαρτήσεις (`Microsoft.Extensions.*`, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Npgsql.OpenTelemetry`, `OpenTelemetry.Extensions.Hosting`) που με το transitive pinning του ADR 0005 αλληλεπιδρούν με τα υπάρχοντα `PackageVersion`.
  * Μέχρι να μπει το WolverineFx, μια παροδική διακοπή της σύνδεσης με τη βάση δίνει 500 αντί να ξαναδοκιμαστεί. Τα endpoints που δεν θα περνούν από το WolverineFx χρειάζονται ξανά απόφαση.
  * Κάθε νέο service επαναλαμβάνει τη μέθοδο `Add<Service>Infrastructure`. Η επανάληψη είναι σκόπιμη: κάθε service έχει δική του βάση και δικό του όνομα σύνδεσης.
* **Ανοιχτά σημεία:**
  * ~~**`AddNpgsqlDbContext` ή `AddDbContext` με `EnrichNpgsqlDbContext`, και retry**~~ **Κλείστηκε στις 15/12/2026** (βλ. Απόφαση).
  * ~~**Καταχώρηση με τη μέθοδο του WolverineFx**~~ **Έγινε στις 16/12/2026** ([ADR 0014](0014-wolverinefx-rabbitmq-and-outbox.md)): το `AddDbContextWithWolverineIntegration` πήρε τη θέση του `AddDbContext`, με το ίδιο `EnrichNpgsqlDbContext` και `DisableRetry = true`.
  * **Retry με το WolverineFx:** ρύθμιση και επαλήθευση μαζί με το πρώτο event.
  * **Έκθεση του health check της βάσης:** το client integration καταχωρεί το health check, αλλά η έκθεσή του γίνεται από το `MapDefaultEndpoints`, που δηλώνει τα `/health` και `/alive` μόνο σε Development (ADR 0007, ανοιχτό σημείο «Health endpoints»). Στις 11/12/2026 το `members-api` ξεκίνησε τοπικά με `Hosting environment: Production`, γιατί το project δεν έχει `Properties/launchSettings.json`. Τα endpoints επομένως δεν υπάρχουν ούτε τοπικά. **Κλείστηκε στις 16/12/2026** ([ADR 0014](0014-wolverinefx-rabbitmq-and-outbox.md)): το AppHost δίνει στο Api το δικό του περιβάλλον. Η έκθεση στην παραγωγή παραμένει ανοιχτή.
  * ~~**Επαλήθευση του restore**~~ **Κλείστηκε στις 11/12/2026** (βλ. Επαλήθευση 11/12/2026).
* **Επαλήθευση (11/12/2026), projects Application και Infrastructure:**
  * `Evolve.Members.Application` με `ProjectReference` στο Domain, `Evolve.Members.Infrastructure` με `ProjectReference` στο Application και `PackageReference` στο `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` χωρίς `Version`. Νέο `PackageVersion` με `$(AspireVersion)`. Και τα δύο projects στο folder `/services/Members/` του `Evolve.slnx`. Το Api δεν αναφέρει ακόμα κανένα από τα δύο.
  * `dotnet build` στη ρίζα: 8 projects, επιτυχές χωρίς warnings. Σειρά build Domain, Application, Infrastructure. Το `Evolve.Members.Domain.dll` αντιγράφεται στην έξοδο του Infrastructure μέσω της transitive αναφοράς, χωρίς `ProjectReference` στο Domain.
  * `project.assets.json` του Infrastructure: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` 17.0.1, `Npgsql` και `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, `Microsoft.EntityFrameworkCore` 10.0.15, `Microsoft.Extensions.Hosting.Abstractions` 10.0.15 (εκεί ζει το `IHostApplicationBuilder`), `OpenTelemetry` και `OpenTelemetry.Extensions.Hosting` 1.18.0, ίδια με το ServiceDefaults. 33 πακέτα, κανένα μήνυμα NU (ούτε NU1109 ούτε ευπάθειες).
  * Το AppHost μένει σε `Npgsql` 8.0.3 (health check του container). Δεν συγκρούεται με το 10.0.4 του Infrastructure: AppHost και `members-api` είναι χωριστές διεργασίες.
