var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres");

var membersDbPassword = builder.AddParameter(
    "members-db-password",
    new GenerateParameterDefault { MinLength = 32, Special = false },
    secret: true,
    persist: true);

var membersPassword = await membersDbPassword.Resource.GetValueAsync(CancellationToken.None);

var membersDb = postgres.AddDatabase("members-db", databaseName: "members")
    .WithCreationScript($"""
                         BEGIN;
                         CREATE ROLE members LOGIN PASSWORD '{membersPassword}';
                         COMMIT;
                         CREATE DATABASE members OWNER members;
                         REVOKE CONNECT, TEMPORARY ON DATABASE members FROM PUBLIC;
                         """);

var membersDbConnection = builder.AddConnectionString(
    "members-db-connection",
    ReferenceExpression.Create(
        $"Host={postgres.Resource.Host};Port={postgres.Resource.Port};" +
        $"Username=members;Password={membersDbPassword.Resource};Database=members;"));

builder.AddDotnetProject("members-api", "../../services/Members/Evolve.Members.Api/Evolve.Members.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(membersDbConnection, connectionName: "members-db")
    .WaitFor(membersDb);

builder.Build().Run();

// Κάνει public την κλάση Program που φτιάχνει ο compiler από τα top-level statements,
// ώστε το Evolve.Integration.Tests να ξεκινά το AppHost με CreateAsync<Program>()
public partial class Program;
