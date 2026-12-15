using Evolve.Members.Infrastructure;
using Evolve.Members.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// Ίδια καταχώρηση με το Api, άρα ίδιος provider και ίδια ονόματα snake_case
builder.AddMembersInfrastructure();

using var host = builder.Build();

// Ξεκινά το telemetry, ώστε οι εντολές της migration να φαίνονται στο dashboard
await host.StartAsync();

await using (var scope = host.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<MembersDbContext>();

    // Χωρίς try/catch: αν αποτύχει, το πρόγραμμα τερματίζει με σφάλμα και το Api δεν ξεκινά
    await dbContext.Database.MigrateAsync();
}

// Στέλνει όσο telemetry περιμένει και τερματίζει κανονικά
await host.StopAsync();
