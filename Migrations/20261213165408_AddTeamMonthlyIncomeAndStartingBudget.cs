using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamMonthlyIncomeAndStartingBudget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The yearly budget becomes a one-time starting budget; renaming keeps the configured amounts.
            migrationBuilder.RenameColumn(
                name: "AnnualBudgetAllowance",
                table: "Teams",
                newName: "StartingBudget");

            // -1 = no month paid yet, so existing teams also get income at their next month change.
            migrationBuilder.AddColumn<int>(
                name: "LastIncomePaidMonth",
                table: "Teams",
                type: "integer",
                nullable: false,
                defaultValue: -1);

            migrationBuilder.AddColumn<double>(
                name: "MonthlyIncome",
                table: "Teams",
                type: "double precision",
                nullable: false,
                defaultValue: 20.0);

            migrationBuilder.AddColumn<bool>(
                name: "StartingBudgetPaid",
                table: "Teams",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Games past their first month already got the yearly budget under the old rule,
            // so they must not get the starting budget on top of it.
            migrationBuilder.Sql("""
                UPDATE "Teams" AS t
                SET "StartingBudgetPaid" = TRUE
                FROM "GameSessions" AS s
                WHERE s."Id" = t."GameSessionId" AND s."CurrentMonth" > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastIncomePaidMonth",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "MonthlyIncome",
                table: "Teams");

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
