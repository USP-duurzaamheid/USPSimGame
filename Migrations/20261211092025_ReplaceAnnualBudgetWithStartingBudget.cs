using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceAnnualBudgetWithStartingBudget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The annual allowance becomes a one-time starting budget; renaming keeps the configured amounts.
            migrationBuilder.RenameColumn(
                name: "AnnualBudgetAllowance",
                table: "Teams",
                newName: "StartingBudget");

            migrationBuilder.AddColumn<bool>(
                name: "StartingBudgetPaid",
                table: "Teams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Teams that already received a yearly budget got their start money, so they must not be paid again.
            migrationBuilder.Sql("""
                UPDATE "Teams"
                SET "StartingBudgetPaid" = TRUE
                WHERE "LastBudgetRefillYear" >= 0;
                """);

            migrationBuilder.DropColumn(
                name: "LastBudgetRefillYear",
                table: "Teams");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LastBudgetRefillYear",
                table: "Teams",
                type: "integer",
                nullable: false,
                defaultValue: -1);

            // Paid teams count as paid for the session's current year, so rolling back does not pay them twice.
            migrationBuilder.Sql("""
                UPDATE "Teams" AS t
                SET "LastBudgetRefillYear" = s."CurrentMonth" / 12
                FROM "GameSessions" AS s
                WHERE s."Id" = t."GameSessionId" AND t."StartingBudgetPaid";
                """);

            migrationBuilder.DropColumn(
                name: "StartingBudgetPaid",
                table: "Teams");

            migrationBuilder.RenameColumn(
                name: "StartingBudget",
                table: "Teams",
                newName: "AnnualBudgetAllowance");
        }
    }
}
