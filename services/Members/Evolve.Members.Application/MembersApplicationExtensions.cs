using Evolve.Members.Application.Members.GetMember;
using Evolve.Members.Application.Members.RegisterMember;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Evolve.Members.Application;

public static class MembersApplicationExtensions
{
    // Η ζώνη ώρας είναι υποχρεωτική παράμετρος: το Application δεν διαβάζει ρυθμίσεις,
    // και ο compiler δεν αφήνει κανέναν να την ξεχάσει
    public static IServiceCollection AddMembersApplication(
        this IServiceCollection services,
        TimeZoneInfo gymTimeZone)
    {
        // TryAdd: αν κάποιος έχει ήδη δηλώσει άλλο ρολόι, δεν το αντικαθιστούμε
        services.TryAddSingleton(TimeProvider.System);

        // Singleton: δεν κρατά δεδομένα από κανένα request
        services.AddSingleton(provider =>
            new GymClock(provider.GetRequiredService<TimeProvider>(), gymTimeZone));

        // Scoped, όπως το DbContext που χρησιμοποιεί: ένας ανά request
        services.AddScoped<GetMemberHandler>();
        services.AddScoped<RegisterMemberHandler>();

        return services;
    }
}
