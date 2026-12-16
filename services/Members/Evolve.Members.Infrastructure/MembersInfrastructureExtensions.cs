using Evolve.Members.Application;
using Evolve.Members.Contracts;
using Evolve.Members.Infrastructure.Persistence;

using JasperFx;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace Evolve.Members.Infrastructure;

public static class MembersInfrastructureExtensions
{
    // Συμβόλαια με το AppHost: ίδια ονόματα με τα WithReference (ADR 0009)
    private const string DatabaseConnectionName = "members-db";
    private const string BrokerConnectionName = "rabbitmq";

    // Χωριστό schema: οι πίνακες του WolverineFx δεν ανήκουν στον EF Core (ADR 0013)
    private const string MessageStorageSchema = "wolverine";

    // Για το Api: βάση, outbox και broker
    public static IHostApplicationBuilder AddMembersInfrastructure(this IHostApplicationBuilder builder)
    {
        string connectionString = AddMembersDatabase(builder);

        // Το interface δίνει το ίδιο αντικείμενο με το MembersDbContext μέσα στο request.
        // Με AddScoped<IMembersDbContext, MembersDbContext>() θα υπήρχαν δύο, με χωριστές αλλαγές
        builder.Services.AddScoped<IMembersDbContext>(provider => provider.GetRequiredService<MembersDbContext>());

        builder.UseWolverine(options =>
        {
            ConfigureMessageStorage(options, connectionString);

            // Οι handlers ζητούν IMembersDbContext. Εδώ μαθαίνει ποιο DbContext κρύβεται από πίσω (ADR 0002)
            options.UseEntityFrameworkCoreTransactions()
                .WithDbContextAbstraction<IMembersDbContext, MembersDbContext>();

            // Κάθε handler με DbContext τυλίγεται σε transaction: δεδομένα και μηνύματα μαζί ή τίποτα
            options.Policies.AutoApplyTransactions();

            // Οι handlers είναι στο Application, όχι στο project που ξεκινά
            options.Discovery.IncludeAssembly(typeof(IMembersDbContext).Assembly);

            options.UseRabbitMqUsingNamedConnection(BrokerConnectionName)
                // Δημιουργεί στο RabbitMQ όποιο exchange λείπει
                .AutoProvision()
                // Το μήνυμα φεύγει από το outbox μόνο αφού το RabbitMQ επιβεβαιώσει ότι το παρέλαβε.
                // Χρειάζονται και τα δύο: το πρώτο ζητά επιβεβαίωση, το δεύτερο την περιμένει
                .ConfigureChannelCreation(channel =>
                {
                    channel.PublisherConfirmationsEnabled = true;
                    channel.PublisherConfirmationTrackingEnabled = true;
                });

            // Ένα exchange ανά event. Το όνομα βγαίνει από τον τύπο, ώστε αποστολέας
            // και παραλήπτες να μη γράφουν το ίδιο κείμενο με το χέρι
            options.PublishMessage<MemberRegistered>()
                .ToRabbitExchange(typeof(MemberRegistered).FullName!);

            // Κάθε μήνυμα που φεύγει γράφεται πρώτα στη βάση, στο ίδιο transaction με τα δεδομένα.
            // Ισχύει για όλα, ώστε να μην ξεχαστεί σε επόμενο event
            options.Policies.UseDurableOutboxOnAllSendingEndpoints();
            
            // Εσωτερικός έλεγχος του WolverineFx κάθε 10 δευτερόλεπτα: θα γέμιζε το dashboard με άσχετα traces
            options.Durability.NodeAssignmentHealthCheckTracingEnabled = false;
        });

        return builder;
    }

    // Για τον worker: ίδια βάση και ίδιοι πίνακες μηνυμάτων, χωρίς broker και handlers
    public static IHostApplicationBuilder AddMembersMigrations(this IHostApplicationBuilder builder)
    {
        string connectionString = AddMembersDatabase(builder);

        builder.UseWolverine(options => ConfigureMessageStorage(options, connectionString));

        return builder;
    }

    private static string AddMembersDatabase(IHostApplicationBuilder builder)
    {
        // Αν λείπει το connection string, σταματάμε στην εκκίνηση και όχι στο πρώτο request
        string connectionString = builder.Configuration.GetConnectionString(DatabaseConnectionName)
                                  ?? throw new InvalidOperationException(
                                      $"Connection string '{DatabaseConnectionName}' is missing.");

        // Όπως το AddDbContext, και επιπλέον το outbox γράφει μέσα από το ίδιο DbContext.
        // snake_case (first_name): η SQL με το χέρι γράφεται χωρίς εισαγωγικά στην PostgreSQL
        builder.Services.AddDbContextWithWolverineIntegration<MembersDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        // Health check, tracing και metrics από το Aspire. Χωρίς retry στον EF Core (ADR 0010)
        builder.EnrichNpgsqlDbContext<MembersDbContext>(settings => settings.DisableRetry = true);

        return connectionString;
    }

    private static void ConfigureMessageStorage(WolverineOptions options, string connectionString)
    {
        options.PersistMessagesWithPostgresql(connectionString, MessageStorageSchema);

        // Χωρίς αυτό παίρνει το όνομα του project Infrastructure, σε logs και metrics
        options.ServiceName = "members";

        // Κανείς δεν αλλάζει πίνακες στην εκκίνηση. Το κάνει μόνο ο worker, ρητά (ADR 0013)
        options.AutoBuildMessageStorageOnStartup = AutoCreate.None;
    }
}
