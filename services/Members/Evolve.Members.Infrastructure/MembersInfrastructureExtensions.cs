using Evolve.Members.Application;
using Evolve.Members.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Evolve.Members.Infrastructure;

public static class MembersInfrastructureExtensions
{
    // Συμβόλαιο με το AppHost: ίδιο με το connectionName του WithReference (ADR 0009)
    private const string ConnectionName = "members-db";

    public static IHostApplicationBuilder AddMembersInfrastructure(this IHostApplicationBuilder builder)
    {
        // Αν λείπει το connection string, σταματάμε στην εκκίνηση και όχι στο πρώτο request
        string connectionString = builder.Configuration.GetConnectionString(ConnectionName)
                                  ?? throw new InvalidOperationException($"Connection string '{ConnectionName}' is missing.");

        // snake_case (first_name): η SQL με το χέρι γράφεται χωρίς εισαγωγικά στην PostgreSQL
        builder.Services.AddDbContext<MembersDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        // Health check, tracing και metrics από το Aspire. Χωρίς retry στον EF Core (ADR 0010)
        builder.EnrichNpgsqlDbContext<MembersDbContext>(settings => settings.DisableRetry = true);

        // Το interface δίνει το ίδιο αντικείμενο με το MembersDbContext μέσα στο request.
        // Με AddScoped<IMembersDbContext, MembersDbContext>() θα υπήρχαν δύο, με χωριστές αλλαγές
        builder.Services.AddScoped<IMembersDbContext>(provider => provider.GetRequiredService<MembersDbContext>());

        return builder;
    }
}
