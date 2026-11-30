using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class AddTeamMonthlyIncome : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                defaultValue: 10.0);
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
        }
    }
}
