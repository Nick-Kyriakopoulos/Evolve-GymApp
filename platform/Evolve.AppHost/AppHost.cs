var builder = DistributedApplication.CreateBuilder(args);

// Ζώνη ώρας του γυμναστηρίου: μία φορά εδώ, για όποιο service υπολογίζει το «σήμερα» (ADR 0011)
const string gymTimeZone = "Europe/Athens";

var postgres = builder.AddPostgres("postgres");

// Ο broker που μεταφέρει τα events ανάμεσα στα services.
// Ένας για όλα, σε αντίθεση με τις βάσεις: η δουλειά του είναι να τα συνδέει
var rabbitmq = builder.AddRabbitMQ("rabbitmq")
    // Σελίδα διαχείρισης στον browser: βλέπουμε ουρές και μηνύματα όσο αναπτύσσουμε
    .WithManagementPlugin();

// Χρήστης του Api: μόνο δεδομένα (ADR 0013)
var membersDbPassword = builder.AddParameter(
    "members-db-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// Χρήστης του MigrationService: ιδιοκτήτης της βάσης και των πινάκων (ADR 0013)
var membersMigratorPassword = builder.AddParameter(
    "members-migrator-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

// Το creation script δέχεται μόνο string, γι' αυτό διαβάζουμε εδώ τις τιμές (ADR 0009)
var membersPasswordValue = await membersDbPassword.Resource.GetValueAsync(CancellationToken.None);
var migratorPasswordValue = await membersMigratorPassword.Resource.GetValueAsync(CancellationToken.None);

var membersDb = postgres.AddDatabase("members-db", databaseName: "members")
    .WithCreationScript($"""
                         BEGIN;
                         CREATE ROLE members_migrator LOGIN PASSWORD '{migratorPasswordValue}';
                         CREATE ROLE members LOGIN PASSWORD '{membersPasswordValue}';
                         COMMIT;
                         CREATE DATABASE members OWNER members_migrator;
                         REVOKE CONNECT, TEMPORARY ON DATABASE members FROM PUBLIC;
                         GRANT CONNECT ON DATABASE members TO members;
                         """);

var membersDbConnection = builder.AddConnectionString(
    "members-db-connection",
    ReferenceExpression.Create(
        $"Host={postgres.Resource.Host};Port={postgres.Resource.Port};" +
        $"Username=members;Password={membersDbPassword.Resource};Database=members;"));

var membersMigratorConnection = builder.AddConnectionString(
    "members-migrator-connection",
    ReferenceExpression.Create(
        $"Host={postgres.Resource.Host};Port={postgres.Resource.Port};" +
        $"Username=members_migrator;Password={membersMigratorPassword.Resource};Database=members;"));

// Ίδιο connectionName με το Api: ο κώδικας δεν ξέρει με ποιον χρήστη συνδέεται
var membersMigrations = builder.AddDotnetProject(
        "members-migrations",
        "../../services/Members/Evolve.Members.MigrationService/Evolve.Members.MigrationService.csproj")
    .WithReference(membersMigratorConnection, connectionName: "members-db")
    .WaitFor(membersDb);

// WaitForCompletion: το Api ξεκινά μόνο αφού ο worker τερματίσει με επιτυχία
builder.AddDotnetProject("members-api", "../../services/Members/Evolve.Members.Api/Evolve.Members.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(membersDbConnection, connectionName: "members-db")
    .WithEnvironment("Gym__TimeZone", gymTimeZone)
    // Ίδιο περιβάλλον με το AppHost: Development τοπικά και στα tests.
    // Χωρίς αυτό το Api τρέχει σε Production, γιατί δεν έχει launchSettings.json
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    // Healthy σημαίνει πλέον «απαντά και βλέπει τη βάση», όχι απλώς «ξεκίνησε η διεργασία»
    .WithHttpHealthCheck("/health")
    // Δίνει στο Api το ConnectionStrings:rabbitmq, με διεύθυνση, χρήστη και password
    .WithReference(rabbitmq)
    // Για ομαλή τοπική εκκίνηση. Στην παραγωγή ο broker μπορεί να πέσει οποιαδήποτε στιγμή:
    // εκεί μας προστατεύει το outbox, όχι η σειρά εκκίνησης
    .WaitFor(rabbitmq)
    .WaitForCompletion(membersMigrations);

builder.Build().Run();

// Κάνει public την κλάση Program που φτιάχνει ο compiler από τα top-level statements,
// ώστε το Evolve.Integration.Tests να ξεκινά το AppHost με CreateAsync<Program>()
public partial class Program;
