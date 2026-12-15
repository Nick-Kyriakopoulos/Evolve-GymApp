using Aspire.Hosting;
using Aspire.Hosting.Testing;

using Evolve.Integration.Tests;

using Xunit;

// Ένα fixture για όλο το project: το σύστημα ξεκινά μία φορά, όσα tests κι αν προστεθούν
[assembly: AssemblyFixture(typeof(EvolveAppFixture))]

namespace Evolve.Integration.Tests;

public sealed class EvolveAppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(2);

    private IDistributedApplicationTestingBuilder? _builder;
    private DistributedApplication? _app;

    // Τρέχει μία φορά, πριν από το πρώτο test
    public async ValueTask InitializeAsync()
    {
        // Αν κάτι κολλήσει στην εκκίνηση, αποτυγχάνει σε 2 λεπτά αντί να περιμένει για πάντα
        using CancellationTokenSource cts = new(StartupTimeout);

        _builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(cts.Token);
        _app = await _builder.BuildAsync(cts.Token);

        await _app.StartAsync(cts.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("members-api", cts.Token);
    }

    public HttpClient CreateMembersClient()
    {
        return _app?.CreateHttpClient("members-api")
               ?? throw new InvalidOperationException("The application has not started.");
    }

    // Τρέχει μία φορά, μετά το τελευταίο test, και σταματά τα containers
    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        if (_builder is not null)
        {
            await _builder.DisposeAsync();
        }
    }
}
