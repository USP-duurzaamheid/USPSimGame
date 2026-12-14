using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace USPSimGame.Migrations
{
    /// <inheritdoc />
    public partial class AddSolarPanelLayer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "PlannableLayerDefinitions",
                columns: new[] { "Id", "BaseConstructionTimeMonths", "BaseInvestmentPoints", "BaseMonthlyExpensePoints", "Category", "ConstructionTimeModifierPerUnit", "DefaultColor", "DefaultLineWidthPx", "Description", "GeometryType", "Icon", "InvestmentPointsPerUnit", "IsEnabledByDefault", "Key", "MonthlyExpensePointsPerUnit", "Name", "SimulatorTags", "TranslatorTags" },
                values: new object[] { 6, 1, 30.0, 0.0, "Infrastructure", 0.0, "#1d4ed8", 2.0, "A single solar panel placed on one grid dot.", "Point", "bi-sun-fill", 0.0, true, "solar-panel", 0.0, "Solar Panel", null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "PlannableLayerDefinitions",
                keyColumn: "Id",
                keyValue: 6);
        }
    }
}
