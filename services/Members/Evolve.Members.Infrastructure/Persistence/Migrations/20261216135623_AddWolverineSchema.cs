using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Evolve.Members.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWolverineSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Οι πίνακες μέσα στο schema φτιάχνονται μετά, από το SetupResources (ADR 0013).
            // USAGE στα sequences: δύο πίνακες του WolverineFx παίρνουν αριθμό από μετρητή
            migrationBuilder.Sql(
                """
                CREATE SCHEMA IF NOT EXISTS wolverine;
                GRANT USAGE ON SCHEMA wolverine TO members;
                ALTER DEFAULT PRIVILEGES IN SCHEMA wolverine GRANT USAGE ON SEQUENCES TO members;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Το schema μένει: μπορεί να έχει μηνύματα που δεν στάλθηκαν ακόμα
            migrationBuilder.Sql(
                """
                ALTER DEFAULT PRIVILEGES IN SCHEMA wolverine REVOKE USAGE ON SEQUENCES FROM members;
                REVOKE USAGE ON SCHEMA wolverine FROM members;
                """);
        }
    }
}
