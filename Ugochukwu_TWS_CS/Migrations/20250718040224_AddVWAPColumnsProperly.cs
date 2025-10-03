using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class AddVWAPColumnsProperly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "VWAP",
                table: "HistoricalData",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "VWAPBandPercent",
                table: "HistoricalData",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "VWAPBandWidth",
                table: "HistoricalData",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VWAP",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "VWAPBandPercent",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "VWAPBandWidth",
                table: "HistoricalData");
        }
    }
}
