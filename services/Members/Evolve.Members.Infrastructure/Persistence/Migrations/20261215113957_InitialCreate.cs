using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Evolve.Members.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Ο χρήστης του Api διαβάζει και γράφει δεδομένα, δεν αλλάζει πίνακες (ADR 0013).
            // Μπαίνει πριν από το CreateTable, γιατί ισχύει μόνο για πίνακες που δημιουργούνται μετά
            migrationBuilder.Sql(
                "ALTER DEFAULT PRIVILEGES GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO members;");
            migrationBuilder.CreateTable(
                name: "members",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    guardian_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_members", x => x.id);
                    table.ForeignKey(
                        name: "fk_members_members_guardian_id",
                        column: x => x.guardian_id,
                        principalTable: "members",
                        principalColumn: "id");
                });
            migrationBuilder.CreateIndex(
                name: "ix_members_guardian_id",
                table: "members",
                column: "guardian_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "members");
        }
    }
}
