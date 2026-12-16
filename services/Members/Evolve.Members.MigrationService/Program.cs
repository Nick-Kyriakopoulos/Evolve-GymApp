using Evolve.Members.Infrastructure;
using Evolve.Members.Infrastructure.Persistence;

using JasperFx.Resources;

using Microsoft.EntityFrameworkCore;

using OpenTelemetry.Trace;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

// Ίδια βάση και ίδιοι πίνακες μηνυμάτων με το Api
builder.AddMembersMigrations();

using var host = builder.Build();

// Χωρίς StartAsync: θα ξεκινούσε το WolverineFx πριν υπάρξουν οι πίνακές του.
// Το tracing ενεργοποιείται μόλις ζητηθεί, και στέλνει ό,τι περιμένει όταν κλείσει ο host
_ = host.Services.GetRequiredService<TracerProvider>();

// Χωρίς try/catch: αν αποτύχει, το πρόγραμμα τερματίζει με σφάλμα και το Api δεν ξεκινά
await using (var scope = host.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<MembersDbContext>();

    await dbContext.Database.MigrateAsync();
}

// Δεύτερο, γιατί οι migrations ορίζουν πρώτα τα δικαιώματα που θα πάρουν οι νέοι πίνακες
await host.SetupResources();
