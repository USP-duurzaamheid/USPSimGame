using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class AddChargingPointLayerAndTeamLastFineMonth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // -1 = no month fined yet, like LastIncomePaidMonth.
            migrationBuilder.AddColumn<int>(
                name: "LastFineMonth",
                table: "Teams",
                type: "integer",
                nullable: false,
                defaultValue: -1);

            // A single charging point: 10 CC and 2 months to build (Game Journey design v5.1).
            migrationBuilder.InsertData(
                table: "PlannableLayerDefinitions",
                columns: new[] { "Id", "BaseConstructionTimeMonths", "BaseInvestmentPoints", "BaseMonthlyExpensePoints", "Category", "ConstructionTimeModifierPerUnit", "DefaultColor", "DefaultLineWidthPx", "Description", "GeometryType", "Icon", "InvestmentPointsPerUnit", "IsEnabledByDefault", "Key", "MonthlyExpensePointsPerUnit", "Name", "SimulatorTags", "TranslatorTags" },
                values: new object[] { 7, 2, 10.0, 0.0, "Infrastructure", 0.0, "#0f9d6b", 2.0, "A single charging point for electric cars placed on one grid dot.", "Point", "bi-ev-station-fill", 0.0, true, "charging-point", 0.0, "Charging Point", null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "PlannableLayerDefinitions",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DropColumn(
                name: "LastFineMonth",
                table: "Teams");
        }
    }
}
