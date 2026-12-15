# ADR 0009: PostgreSQL στο AppHost με χρήστη βάσης ανά service

* **Κατάσταση:** Αποδεκτή
* **Ημερομηνία:** 2026-12-11
* **Σχετικά:** απόφαση 4.5 του `Apofaseis_Diplomatikis.md` (ένας server, ξεχωριστή βάση και ξεχωριστός χρήστης ανά service), [ADR 0008](0008-aspire-17-apphost-as-package.md) (Aspire 17.0.0)

## Πλαίσιο

Το Members είναι το πρώτο service με βάση. Η απόφαση 4.5 ορίζει έναν server PostgreSQL με ξεχωριστή βάση **και ξεχωριστό χρήστη** ανά service, ώστε κανένα service να μη βλέπει τη βάση άλλου. Ο χρήστης εδώ είναι λογαριασμός της PostgreSQL (role) με τον οποίο συνδέεται ένα **πρόγραμμα**. Δεν έχει σχέση με τους χρήστες της εφαρμογής και τους ρόλους τους (γονέας, προπονητής, διαχειριστής), που ανήκουν στο Keycloak. Τα δύο είναι ανεξάρτητα στρώματα: το Keycloak ελέγχει ποιος **άνθρωπος** καλεί ένα service, ο χρήστης βάσης ελέγχει ποιο **service** μπαίνει σε ποια βάση (defense in depth).

Τέσσερα δεδομένα του Aspire 17.0.0 και της PostgreSQL καθόρισαν τη λύση:

1. Το `AddPostgres` φτιάχνει container με τον superuser `postgres` και password που παράγεται αυτόματα.
2. Το connection string ενός `AddDatabase` χτίζεται από τα στοιχεία του **server**, με προσθήκη μόνο του `Database`. Άρα το `WithReference(database)` δίνει στο service τον superuser, όποιοι ρόλοι κι αν υπάρχουν στη βάση.
3. Το Aspire δεν έχει API για χρήστη ανά βάση. Δίνει το `WithCreationScript`, που τρέχει δικό μας SQL **αντί** για το προεπιλεγμένο `CREATE DATABASE` και δέχεται μόνο `string`, και το `AddConnectionString` με `ReferenceExpression`.
4. Στην PostgreSQL ο ψευδορόλος `PUBLIC` έχει από προεπιλογή `CONNECT` και `TEMPORARY` σε κάθε νέα βάση. Χωρίς `REVOKE`, κάθε χρήστης συνδέεται σε κάθε βάση και βλέπει τον κατάλογό της, ακόμη κι αν δεν διαβάζει τους πίνακές της.

## Απόφαση

### 1. PostgreSQL ως resource του AppHost

* Πακέτο `Aspire.Hosting.PostgreSQL` με `$(AspireVersion)` (ADR 0008), **μόνο** στο AppHost. Είναι hosting integration. Το client integration (`Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`) μπαίνει στο service, σε επόμενο ADR.
* Server `postgres`, βάση με όνομα resource `members-db` και πραγματικό όνομα `members` (`databaseName: "members"`). Το `-db` ξεχωρίζει τη βάση από το service στο dashboard (`members-api`, `members-db`).
* **Χωρίς** `WithDataVolume` και με την προεπιλεγμένη διάρκεια ζωής `Session`: το container σβήνει με το `aspire run` και κάθε εκκίνηση ξεκινά με καθαρή βάση. Το αν χρειάζεται διατήρηση δεδομένων αποφασίζεται μαζί με τις migrations.

### 2. Ένας ρόλος ανά service, ιδιοκτήτης της βάσης του

**Αναθεωρήθηκε στις 15/12/2026 από το [ADR 0013](0013-database-naming-and-migration-worker.md):** δύο ρόλοι ανά service. Ιδιοκτήτης της βάσης είναι ο `members_migrator`, που τρέχει τις migrations. Ο `members` του Api διαβάζει και γράφει μόνο δεδομένα. Το κείμενο που ακολουθεί περιγράφει την αρχική απόφαση.

Η βάση δημιουργείται με `WithCreationScript`:

```sql
BEGIN;
CREATE ROLE members LOGIN PASSWORD '<password>';
COMMIT;
CREATE DATABASE members OWNER members;
REVOKE CONNECT, TEMPORARY ON DATABASE members FROM PUBLIC;
```

* `LOGIN` χωρίς άλλο attribute: ο ρόλος **δεν** είναι superuser, δεν φτιάχνει βάσεις ούτε ρόλους.
* `OWNER members`: ο ρόλος φτιάχνει πίνακες, άρα τρέχει και τις migrations. Στην PostgreSQL 18 το schema `public` ανήκει στον `pg_database_owner`, οπότε δεν χρειάζεται επιπλέον `GRANT`.
* `REVOKE ... FROM PUBLIC`: στη βάση συνδέονται μόνο ο ιδιοκτήτης και ο superuser.
* `BEGIN; ... COMMIT;` γύρω από το `CREATE ROLE`: το `CREATE DATABASE` δεν επιτρέπεται μέσα σε transaction. Το ρητό `COMMIT` κλείνει το transaction πριν από αυτό. Το μοτίβο επαληθεύτηκε με την 17.0.0 (βλ. Επαλήθευση).

### 3. Password ως secret παράμετρος με αυτόματη τιμή

```csharp
builder.AddParameter(
    "members-db-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);
```

* Ίδιος μηχανισμός με το password του `postgres`: τυχαία τιμή την πρώτη φορά, αποθήκευση στα user secrets του AppHost (`persist`, μόνο σε run mode), κρυμμένη τιμή στο dashboard (`secret`). Κανένα password στο git.
* `Special = false`: μόνο γράμματα και αριθμοί. Το password μπαίνει μέσα σε SQL literal (`'...'`) και σε connection string (`...;Password=...;`). Ένα `'` ή ένα `;` θα τα έσπαγε. Με 32 αλφαριθμητικούς χαρακτήρες η εντροπία μένει υπεραρκετή και δεν χρειάζεται escaping.
* Το script θέλει `string`, άρα η τιμή διαβάζεται με `await ...Resource.GetValueAsync(...)`. Το property `Value` είναι `Obsolete` και με warnings ως errors (ADR 0004) δεν χτίζει. Η `GetValueAsync` περιμένει τιμή αν η παράμετρος δεν έχει. Με αυτόματη τιμή επιστρέφει αμέσως.

### 4. Δικό μας connection string, με το συμβόλαιο `members-db`

```csharp
var membersDbConnection = builder.AddConnectionString(
    "members-db-connection",
    ReferenceExpression.Create(
        $"Host={postgres.Resource.Host};Port={postgres.Resource.Port};" +
        $"Username=members;Password={membersDbPassword.Resource};Database=members"));

// στο members-api
.WithReference(membersDbConnection, connectionName: "members-db")
.WaitFor(membersDb);
```

* Ίδια μορφή με το connection string που χτίζει το ίδιο το Aspire για τον server, με άλλον χρήστη και password.
* `ReferenceExpression`: host και port λύνονται όταν ξεκινά το service. Το port το διαλέγει το Docker σε κάθε εκκίνηση.
* `Password={membersDbPassword.Resource}` και όχι το `string` του τμήματος 3: η τιμή μένει γνωστή στο Aspire ως secret.
* `connectionName: "members-db"`: το service διαβάζει `ConnectionStrings:members-db`. Αυτό είναι το συμβόλαιο ανάμεσα σε AppHost και service, ανεξάρτητο από το όνομα του resource.
* `WaitFor(membersDb)` και όχι στο connection string: το health check της **βάσης** εγγυάται ότι το script έτρεξε. Το connection string resource δεν έχει health check.

### 5. Πρότυπο για τα επόμενα services

Classes, Court και Academy ακολουθούν το ίδιο σχήμα (`<service>-db-password`, ρόλος και βάση `<service>`, `<service>-db-connection`, `connectionName: "<service>-db"`). Αν η επανάληψη στο `AppHost.cs` γίνει ενοχλητική με το δεύτερο service, εξετάζεται βοηθητική μέθοδος.

## Εναλλακτικές που εξετάστηκαν

* **Superuser στο dev, ρόλοι μόνο στην παραγωγή:** απορρίφθηκε. Η απόφαση 4.5 δεν θα ελεγχόταν πουθενά, και κάθε query ή migration που χρειάζεται δικαίωμα που ο κανονικός ρόλος δεν έχει θα αποτύγχανε πρώτη φορά στην παραγωγή (dev/prod parity).
* **SQL αρχεία στο `/docker-entrypoint-initdb.d` του container:** απορρίφθηκε. Η ρύθμιση μοιράζεται σε αρχεία και AppHost, τα αρχεία τρέχουν μόνο σε άδειο data directory (πρόβλημα μόλις μπει volume) και το connection string χρειάζεται ούτως ή άλλως.
* **Password γραμμένο στον κώδικα:** απορρίφθηκε. Secret στο git, που το επισημαίνουν τα εργαλεία secret scanning, και αντίθετο με το πώς έρχεται το password στην παραγωγή.
* **Password με ειδικούς χαρακτήρες και escaping:** απορρίφθηκε. Δύο διαφορετικοί κανόνες escaping (SQL, connection string) για μηδενικό όφελος ασφάλειας σε 32 χαρακτήρες.
* **Μετονομασία της βάσης (π.χ. `members-database`) ώστε το connection string να λέγεται `members-db` χωρίς `connectionName`:** απορρίφθηκε. Δύο σχεδόν ίδια ονόματα για διαφορετικά πράγματα, και το συμβόλαιο δεν δηλώνεται ρητά.
* **Δύο ρόλοι ανά service (owner για migrations, ρόλος runtime με μόνο `SELECT/INSERT/UPDATE/DELETE`):** αναβάλλεται. Εξαρτάται από το πότε τρέχουν οι migrations (εκκίνηση του Api ή worker), που αποφασίζεται με την πρώτη migration.
* **Test απομόνωσης τώρα, με ψεύτικη δεύτερη βάση:** απορρίφθηκε. Σκαλωσιά μόνο για το test, που θα πεταχτεί με το Classes. Η απομόνωση επαληθεύτηκε χειροκίνητα με `psql` και αποκτά integration test με τη βάση του Classes.

## Συνέπειες

* **Θετικές:**
  * Η απόφαση 4.5 επιβάλλεται από την ίδια την PostgreSQL και όχι από σύμβαση. Ένα bug ή ένα διαρρεύσαν password επηρεάζει μία βάση.
  * Το service βλέπει ό,τι θα βλέπει στην παραγωγή: ένα connection string με χρήστη χωρίς δικαιώματα έξω από τη βάση του. Ο κώδικάς του δεν ξέρει ποιος έφτιαξε τον χρήστη.
  * Κανένα secret στο repo. Το SQL του script είναι το ίδιο που θα έτρεχε η υποδομή σε server παραγωγής.
* **Αρνητικές:**
  * Η λύση στήνεται με το χέρι από δύο μηχανισμούς του Aspire, όχι με έτοιμο API.
  * Ο χρήστης και η βάση γράφονται δύο φορές (script και connection string). Αλλαγή στο ένα απαιτεί αλλαγή και στο άλλο.
  * **Το resource `members-db` κρατά το δικό του connection string με τον superuser.** Ένα `WithReference(membersDb)` κατά λάθος δίνει ξανά τον `postgres` στο service, και ο compiler δεν το πιάνει.
  * Η βάση συντήρησης `postgres` του server κρατά το προεπιλεγμένο `CONNECT` για τον `PUBLIC`: ο ρόλος `members` συνδέεται εκεί και βλέπει ονόματα βάσεων και ρόλων, όχι δεδομένα.
  * Το password υπάρχει ως απλό `string` στη μνήμη του AppHost για να χτιστεί το script. Αφορά μόνο το τοπικό περιβάλλον.
  * Στο console του `postgres` εμφανίζεται σε κάθε εκκίνηση `FATAL: database "members" does not exist`: το health check προλαβαίνει τη δημιουργία της βάσης. Ακίνδυνο.
  * Τα `WithCreationScript` και η αυτόματη παράμετρος αφορούν μόνο το τοπικό περιβάλλον. Στο deployment οι ρόλοι φτιάχνονται από την υποδομή και το connection string έρχεται απ' έξω.
* **Ανοιχτά σημεία:**
  * **Test σύνδεσης:** στο πρώτο endpoint που διαβάζει από τη βάση. Σήμερα το integration test αποδεικνύει ότι το σύστημα ξεκινά με τη βάση, **όχι** ότι ο ρόλος `members` συνδέεται.
  * **Test απομόνωσης:** με τη βάση του Classes (ο `members` δεν συνδέεται στη `classes`).
  * ~~**Δύο ρόλοι ανά service**~~ **Κλείστηκε στις 15/12/2026** (ADR 0013).
  * **`REVOKE CONNECT ON DATABASE postgres FROM PUBLIC`:** να εξεταστεί μαζί με το Classes.
  * **Deployment:** πώς φτάνει το connection string κάθε service εκτός run mode. Ξεχωριστό ADR.
* **Επαλήθευση (21/11/2026), PostgreSQL με τον superuser (ενδιάμεση κατάσταση, commit `717d6b5`):**
  * `dotnet build`: 0 warnings, 0 errors. Το restore έλυσε `Aspire.Hosting.PostgreSQL` 17.0.0 και transitive `Npgsql` 8.0.3 (για το health check του AppHost), χωρίς NU1109 ή audit warning.
  * `aspire run`: `postgres` Running και Healthy (`postgres:18.6`, lifetime `Session`), βάση `members` δημιουργήθηκε, `members-api` ξεκίνησε μετά το `Finished waiting for resource 'members-db'`.
  * Μεταβλητές του `members-api`: `ConnectionStrings__members-db`, `ConnectionStrings__members_db` και `MEMBERS_DB_*` (host, port, username, password, JDBC κ.ά.), με χρήστη τον `postgres`.
* **Επαλήθευση (11/12/2026), ρόλος ανά service (commit `a7f0b28`):**
  * `dotnet build`: 0 warnings, 0 errors. Τα `GenerateParameterDefault`, `MinLength`, `Special`, `GetValueAsync` και `AddConnectionString` με `ReferenceExpression` υπάρχουν στην 17.0.0 χωρίς experimental attribute.
  * Console του `postgres`: `Executing custom creation script for database 'members'`, `Completed custom creation script`, `Database 'members' created successfully`.
  * `psql` μέσα στο container (με `PGPASSWORD="$POSTGRES_PASSWORD"`, γιατί το Aspire ορίζει `POSTGRES_HOST_AUTH_METHOD` και ζητά password και σε τοπική σύνδεση): `\du members` χωρίς attributes, `\l members` με Owner `members` και Access privileges μόνο `members=CTc/members`.
  * Dashboard: resource `members-db-connection` (τύπος `ConnectionString`), παράμετρος `members-db-password` στην ενότητα Parameters. Το `members-api` έχει `ConnectionStrings__members-db` με `Username=members` και `Database=members`, χωρίς τις μεταβλητές `MEMBERS_DB_*`.
  * `dotnet test`: 2 tests, και τα δύο πέρασαν. Το `Members_Api_Accepts_Requests_When_System_Starts` σε 25,4 δευτερόλεπτα, έναντι περίπου 23 χωρίς container. Το `Aspire.Hosting.Testing` τρέχει το `GetValueAsync`, σηκώνει το container και τηρεί το `WaitFor`.
  * Screenshots: `2026-11-21_aspire17-postgres-resources.png`, `2026-11-21_aspire17-members-api-connectionstring.png`, `2026-12-11_aspire17-members-db-user-connectionstring.png`.
