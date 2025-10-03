using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class AddSpreadFractionToHistoricalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "SpreadFraction",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                computedColumnSql: "CASE WHEN [BestBidPrice] > 0 AND [BestAskPrice] > 0 AND ([BestBidPrice]+[BestAskPrice]) > 0 THEN ROUND(([BestAskPrice]-[BestBidPrice]) / NULLIF(([BestBidPrice]+[BestBidPrice]) / 2.0, 0), 6) ELSE 0.0 END",
                stored: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SpreadFraction",
                table: "HistoricalData");
        }
    }
}
