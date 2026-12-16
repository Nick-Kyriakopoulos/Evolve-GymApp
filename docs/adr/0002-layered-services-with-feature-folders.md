# ADR 0002: Layers ανά service με οργάνωση ανά λειτουργία

* **Κατάσταση:** Αποδεκτή
* **Ημερομηνία:** 2026-10-31

## Πλαίσιο

Κάθε domain service (Members, Classes, Court, Academy) χρειάζεται εσωτερική οργάνωση του κώδικα. Η αρχική επιλογή (5 Οκτωβρίου 2026) ήταν διάσπαση σε layers. Αναθεωρήθηκε στις 31 Οκτωβρίου 2026, όταν εξετάστηκε η σχέση της με το WolverineFx.

Δύο απαιτήσεις επηρεάζουν την απόφαση:

* Ο ερευνητικός πυρήνας ζητά δύο στρατηγικές ελέγχου ταυτοχρονισμού (optimistic και pessimistic) **πίσω από κοινό interface**, ώστε να συγκριθούν πειραματικά χωρίς αλλαγή στη λογική των εγγραφών.
* Οι επιχειρησιακοί κανόνες (χωρητικότητα, ηλικιακοί περιορισμοί, επικαλύψεις) πρέπει να ελέγχονται με unit tests χωρίς βάση δεδομένων.

Ταυτόχρονα, το WolverineFx σχεδιάστηκε με vertical slices κατά νου: τα handlers του δουλεύουν πιο φυσικά όταν δέχονται απευθείας τις εξαρτήσεις τους, και ο δημιουργός του τάσσεται κατά των πολλών layers.

## Απόφαση

Κάθε service αποτελείται από τέσσερα projects, με εξαρτήσεις μόνο προς τα μέσα:

* **Domain:** entities και επιχειρησιακοί κανόνες. Δεν εξαρτάται από κανένα άλλο project ή framework.
* **Application:** use cases. Εξαρτάται από το Domain και από το πακέτο του EF Core (όχι από τον PostgreSQL provider, βλ. «Πρόσβαση σε δεδομένα»). Από τις 17 Δεκεμβρίου 2026 και από τα `Contracts` των events που δημοσιεύει ή ακούει ([ADR 0015](0015-event-contracts-project-per-service.md)).
* **Infrastructure:** EF Core (Entity Framework Core), PostgreSQL, WolverineFx. Υλοποιεί τα interfaces του Application.
* **Api:** endpoints και σύνθεση των παραπάνω.

Μέσα στο Application ο κώδικας οργανώνεται **ανά λειτουργία** και όχι ανά τεχνικό ρόλο:

```
Evolve.Classes.Application/
  Enrollments/
    EnrollInClass/
    CancelEnrollment/
  Waitlist/
    PromoteFromWaitlist/
```

αντί για φακέλους όπως `Commands/`, `Handlers/`, `Validators/`.

Ο Domain κρατά πραγματικά τους κανόνες: για παράδειγμα, η entity του τμήματος αρνείται εγγραφή πάνω από τη χωρητικότητα. Τα handlers συντονίζουν, δεν αποφασίζουν.

**Μορφή των handlers** (προσθήκη 15 Δεκεμβρίου 2026, με τα πρώτα endpoints). Κάθε λειτουργία έχει ένα record με την είσοδο (`GetMemberQuery` όταν μόνο διαβάζει, `RegisterMemberCommand` όταν αλλάζει δεδομένα) και μία κλάση `<Λειτουργία>Handler` με μέθοδο `HandleAsync`, που παίρνει τις εξαρτήσεις της στον constructor. Το endpoint καλεί τον handler απευθείας. Τα ονόματα ακολουθούν τη σύμβαση του WolverineFx, ώστε αργότερα να αλλάξει μόνο ποιος καλεί τον handler. Η κατάληξη `Query` ή `Command` αποφεύγει τη σύγκρουση με το namespace του φακέλου (`GetMember`). Ο handler δεν γνωρίζει HTTP: επιστρέφει `null` όταν δεν βρει το μέλος, και το Api το κάνει 404. Απορρίφθηκαν:

* **Static μέθοδος με τις εξαρτήσεις ως παραμέτρους:** χωρίς WolverineFx, το endpoint θα έπρεπε να ζητά το ίδιο το `DbContext` και να το περνά στον handler. Γλιτώνει τη δημιουργία ενός αντικειμένου ανά κλήση, κέρδος αμελητέο δίπλα σε ένα query.
* **WolverineFx από το πρώτο endpoint:** η ανάγνωση δεν στέλνει event, άρα θα πρόσθετε framework χωρίς όφελος ακόμα.

**Αλλαγή στις 16 Δεκεμβρίου 2026 ([ADR 0014](0014-wolverinefx-rabbitmq-and-outbox.md)):** οι handlers των commands καλούνται πλέον μέσω του WolverineFx και δεν δηλώνονται στο DI. Δεν καλούν `SaveChangesAsync`, άρα όσοι δεν περιμένουν τίποτα άλλο είναι σύγχρονοι, με μέθοδο `Handle`. Για τους handlers των queries ισχύουν τα παραπάνω χωρίς αλλαγή.

Κόστος: κάθε handler δηλώνεται στο DI (Dependency Injection) με μία γραμμή στο `Add<Service>Application`. Αν ξεχαστεί, το λάθος φαίνεται στην εκτέλεση και όχι στο build.

Μέσα στο Domain ο κώδικας οργανώνεται **ανά aggregate** (προσθήκη 12 Δεκεμβρίου 2026, με το πρώτο αρχείο κώδικα): κάθε aggregate έχει δικό του φάκελο, με την κύρια entity και τα δικά του value objects ή enums. Ό,τι χρησιμοποιούν όλα τα aggregates του service (π.χ. το `DomainException` του [ADR 0011](0011-domain-model-identity-validation-time.md)) μένει στη ρίζα. Το namespace ακολουθεί τον φάκελο:

```
Evolve.Members.Domain/
  DomainException.cs        (namespace Evolve.Members.Domain)
  Members/
    Member.cs               (namespace Evolve.Members.Domain.Members)
```

Το όνομα του φακέλου ταιριάζει με τον φάκελο λειτουργίας στο Application (`Members/RegisterMember/`), για εύκολη πλοήγηση ανάμεσα στα layers. Απορρίφθηκαν: όλα στη ρίζα του project (η μετακίνηση όταν προστεθούν entities αλλάζει namespaces) και φάκελοι ανά τεχνικό ρόλο (`Entities/`, `ValueObjects/`), για τον ίδιο λόγο που απορρίφθηκαν στο Application.

Μέσα στο Infrastructure ο κώδικας οργανώνεται **ανά εξωτερικό σύστημα** (προσθήκη 15 Δεκεμβρίου 2026, με το πρώτο `DbContext`). Ο φάκελος `Persistence/` κρατά ό,τι αφορά τη βάση: το `DbContext`, τις διαμορφώσεις των entities και τις migrations. Στη ρίζα μένει μόνο η μέθοδος `Add<Service>Infrastructure` του [ADR 0010](0010-aspire-client-integrations-in-infrastructure.md). Το κριτήριο είναι το ίδιο με το Application, μαζί ό,τι αλλάζει μαζί: μια νέα στήλη αλλάζει τη διαμόρφωση και προσθέτει migration. Απορρίφθηκε η τοποθέτηση όλων στη ρίζα, γιατί η μετακίνηση όταν προστεθούν WolverineFx και Keycloak θα άλλαζε namespaces που οι migrations έχουν ήδη γραμμένα.

### Πρόσβαση σε δεδομένα

Το Application ορίζει ένα interface για το DbContext κάθε service (π.χ. `IClassesDbContext`) με τα `DbSet` και το `SaveChangesAsync`. Το Infrastructure το υλοποιεί με το πραγματικό DbContext. Τα handlers χρησιμοποιούν απευθείας LINQ πάνω στα `DbSet`, χωρίς repositories. Το Application εξαρτάται από το πακέτο του EF Core, όχι από τον PostgreSQL provider. Το Domain μένει χωρίς καμία εξάρτηση από το EF Core.

Αιτιολόγηση: το `DbSet` υλοποιεί ήδη το Repository pattern και το `DbContext` το Unit of Work. Ένα repository από πάνω θα ήταν αφαίρεση πάνω σε αφαίρεση. Τα handlers ελέγχονται ούτως ή άλλως με πραγματική PostgreSQL, αφού ο ερευνητικός πυρήνας βασίζεται σε μηχανισμούς της βάσης (exclusion constraint, `SELECT FOR UPDATE`).

**Προϋπόθεση:** η απόφαση ισχύει υπό την επιφύλαξη επαλήθευσης στο walking skeleton. Η πολιτική `AutoApplyTransactions` του WolverineFx ενεργοποιεί τη transactional middleware (και μαζί την εγγραφή στο outbox μέσα στο ίδιο transaction) μόνο όταν το handler έχει εξάρτηση από `DbContext`. Ένα handler που δέχεται `IClassesDbContext` ενδέχεται να μην αναγνωρίζεται. Η επαλήθευση: ένα handler του Members με `IMembersDbContext`, έλεγχος του κώδικα που παράγει το WolverineFx για το handler. Αν δεν εφαρμόζεται transaction, δοκιμάζεται ρητή δήλωση (π.χ. `[Transactional]`). Μόνο αν αποτύχει και αυτό, η απόφαση επανεξετάζεται.

**Η προϋπόθεση επιβεβαιώθηκε στις 16 Δεκεμβρίου 2026.** Το WolverineFx δέχεται ρητή δήλωση του interface με `WithDbContextAbstraction<IMembersDbContext, MembersDbContext>()`, στο Infrastructure. Η επαλήθευση έγινε αφαιρώντας το `SaveChangesAsync` από τον `RegisterMemberHandler`: το integration test που γράφει ένα μέλος και το ξαναδιαβάζει πέρασε, άρα την αποθήκευση την έκανε η transactional middleware. Αυτό αντικαθιστά τον έλεγχο του παραγόμενου κώδικα. Λεπτομέρειες στο [ADR 0014](0014-wolverinefx-rabbitmq-and-outbox.md).

## Εναλλακτικές που εξετάστηκαν

* **Vertical slices σε ένα project ανά service:** απορρίφθηκε. Είναι το πιο φυσικό μοντέλο για το WolverineFx και έχει τον λιγότερο κώδικα. Όμως τα όρια ανάμεσα σε domain και υποδομή θα τα φύλαγε μόνο η πειθαρχία του developer, ενώ με ξεχωριστά projects τα φυλάει ο compiler: το Domain δεν έχει reference στο EF Core και δεν μπορεί να το χρησιμοποιήσει κατά λάθος. Επιπλέον, η καθαρή διάκριση των layers κάνει την αρχιτεκτονική άμεσα αναγνωρίσιμη.
* **Repository interfaces ανά aggregate στο Application:** απορρίφθηκε. Κρατά το Application εντελώς ανεξάρτητο από το EF Core, όμως απαιτεί ένα interface και μια υλοποίηση για κάθε aggregate που συνήθως απλώς προωθούν την κλήση στο EF Core. Προστατεύει από αλλαγή ORM (Object Relational Mapper), που δεν αναμένεται. Επιπλέον, έχει το ίδιο πρόβλημα με την επιλεγμένη λύση στην αυτόματη ανίχνευση transaction του WolverineFx, άρα δεν το λύνει.
* **Layers με οργάνωση ανά τεχνικό ρόλο** (`Commands/`, `Handlers/`): απορρίφθηκε. Μια αλλαγή σε μία λειτουργία απαιτεί άνοιγμα πολλών φακέλων μέσα στο ίδιο project, χωρίς κανένα όφελος.

## Συνέπειες

* **Θετικές:** τα όρια μεταξύ domain και υποδομής επιβάλλονται από τον compiler. Οι δύο στρατηγικές ταυτοχρονισμού έχουν φυσική θέση (interface στο Application, υλοποιήσεις στο Infrastructure). Το Domain ελέγχεται με unit tests χωρίς βάση. Η λογική κάθε λειτουργίας βρίσκεται σε έναν φάκελο.
* **Αρνητικές:** 16 projects για τα τέσσερα services και περισσότερος κώδικας σύνδεσης (interfaces, mappings). Η τοπικότητα είναι **μερική**: μια λειτουργία εξακολουθεί να αγγίζει τρία projects (endpoint στο Api, handler στο Application, ρυθμίσεις στο Infrastructure). Η απόφαση δεν δίνει τα πλήρη οφέλη των vertical slices, μόνο συγκεντρώνει τη λογική κάθε λειτουργίας. Τέλος, η χρήση του WolverineFx πηγαίνει εν μέρει κόντρα στο προτεινόμενο μοντέλο του.
* **Κίνδυνος:** τα layers δεν εγγυώνται καλό domain. Είναι δυνατόν να υπάρχει τέλειος διαχωρισμός projects με entities που είναι απλές συλλογές properties και όλους τους κανόνες στα handlers (anemic domain model). Ο κανόνας «ο Domain κρατά τους κανόνες» ελέγχεται στο code review και με unit tests στο Domain.
* **Επαλήθευση:** η προϋπόθεση της ενότητας «Πρόσβαση σε δεδομένα» ελέγχεται στο walking skeleton και το αποτέλεσμα καταγράφεται σε αυτό το ADR. Αν η απόφαση αλλάξει, γράφεται νέο ADR που αντικαθιστά το σχετικό τμήμα.
