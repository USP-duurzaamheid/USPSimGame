using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamLastBudgetRefillYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LastBudgetRefillYear",
                table: "Teams",
                type: "integer",
                nullable: false,
                defaultValue: -1);

            // Sessions already past month 0 got this year's budget under the old rule (paid when January ended).
            migrationBuilder.Sql("""
                UPDATE "Teams" AS t
                SET "LastBudgetRefillYear" = (s."CurrentMonth" - 1) / 12
                FROM "GameSessions" AS s
                WHERE s."Id" = t."GameSessionId" AND s."CurrentMonth" > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastBudgetRefillYear",
                table: "Teams");
        }
    }
}
