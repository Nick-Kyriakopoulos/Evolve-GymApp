# Evolve-GymApp
Evolve: web platform for a gym with a basketball academy. Microservices on .NET Aspire, PostgreSQL and React. Unified court reservations with overlap detection, class capacity under concurrency (optimistic vs pessimistic locking), waitlist auto promotion, constraint based tournament scheduling and live updates via SignalR. MSc thesis.

## Running locally

### First run on a new machine: warm up the Aspire CLI cache

`dotnet run` on the AppHost launches the Aspire CLI through `dnx`, pinned to the `AspireVersion` property in `Directory.Packages.props`. The build first checks the CLI with a hard 120 second timeout. On a cold cache the download can take longer (about 3 minutes for 17.0.0), and the run fails with:

```text
DNX could not restore or run aspire.cli@17.0.1 (exit code -1)
```

Run this once to download the CLI with no timeout (Windows, PowerShell):

```powershell
dotnet exec "C:\Program Files\dotnet\sdk\10.0.203\dotnet.dll" dnx --yes aspire.cli@17.0.1 -- --version
```

The SDK folder must match `global.json` and the `aspire.cli` version must match `AspireVersion`. Update this command whenever either is upgraded. The CLI ships as a small `aspire.cli` package plus a platform specific one (for example `aspire.cli.win-x64`), so the warm up is needed once per machine and per platform, including CI runners. Background: [ADR 0007](docs/adr/0007-aspire-apphost-pinning-cli-servicedefaults.md), [ADR 0008](docs/adr/0008-aspire-17-apphost-as-package.md).

### Prerequisites

Docker must be running: the AppHost starts PostgreSQL and RabbitMQ as containers. Each service has two database roles instead of the `postgres` superuser: the API role only reads and writes data, the migrator role owns the tables. The role passwords are generated on the first run and stored in the AppHost user secrets, so nothing secret is committed. Background: [ADR 0009](docs/adr/0009-postgresql-database-role-per-service.md), [ADR 0013](docs/adr/0013-database-naming-and-migration-worker.md), [ADR 0014](docs/adr/0014-wolverinefx-rabbitmq-and-outbox.md).

### Start

```powershell
dotnet run --project platform\Evolve.AppHost
```

The API endpoints have no authentication yet (it arrives with Keycloak), so do not deploy this version.

## Tests

Unit tests need only the .NET SDK. The integration tests start the whole system through the AppHost once, so Docker must be running.

```powershell
dotnet test --project tests/Members/Evolve.Members.Domain.Tests
dotnet test --project tests/Members/Evolve.Members.Application.Tests
dotnet test --project tests/Integration/Evolve.Integration.Tests
```

Background: [ADR 0006](docs/adr/0006-xunit-v3-microsoft-testing-platform-v2.md).

## Database migrations

Each service has a `MigrationService` that applies pending migrations, creates the WolverineFx message tables and exits. The AppHost runs it before the API, so there is no manual `database update`.

To add a migration after a model change (Members as the example, from the repo root):

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project services/Members/Evolve.Members.Infrastructure --startup-project services/Members/Evolve.Members.MigrationService --output-dir Persistence/Migrations -- "--ConnectionStrings:members-db=Host=localhost"
```

The connection string is a placeholder: the tool needs a value to start, but `migrations add` does not connect to a database. Background: [ADR 0013](docs/adr/0013-database-naming-and-migration-worker.md).
