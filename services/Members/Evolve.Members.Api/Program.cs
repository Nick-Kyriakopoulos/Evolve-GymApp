using Evolve.Members.Api.Members;
using Evolve.Members.Application;
using Evolve.Members.Infrastructure;

namespace Evolve.Members.Api;

public class Program
{
    public static void Main(string[] args)
    {
        // Create a new web application builder
        var builder = WebApplication.CreateBuilder(args);

        builder.AddServiceDefaults();

        // Βάση και ό,τι άλλο εξωτερικό χρειάζεται το Members
        builder.AddMembersInfrastructure();

        // Τη δίνει το AppHost. Αν λείπει, σταματάμε στην εκκίνηση και όχι στο πρώτο request
        string gymTimeZoneId = builder.Configuration["Gym:TimeZone"]
                               ?? throw new InvalidOperationException("Setting 'Gym:TimeZone' is missing.");

        // Οι handlers του Members. Άγνωστη ζώνη ώρας (π.χ. Europe/Athina) σταματά κι αυτή την εκκίνηση
        builder.Services.AddMembersApplication(TimeZoneInfo.FindSystemTimeZoneById(gymTimeZoneId));

        // Λάθη του Domain γίνονται 400 με code, όλα τα άλλα 500 χωρίς εσωτερικές λεπτομέρειες
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<DomainExceptionHandler>();

        var app = builder.Build();

        // Πρώτο στη σειρά, ώστε να πιάνει λάθη από ό,τι τρέχει μετά
        app.UseExceptionHandler();

        app.MapDefaultEndpoints();
        app.MapGet("/", () => "Evolve Members API is running!");
        app.MapMemberEndpoints();

        app.Run();
    }
}
