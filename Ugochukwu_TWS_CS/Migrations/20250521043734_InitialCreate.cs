using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HistoricalData",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Symbol = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BarTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OpenPrice = table.Column<double>(type: "float", nullable: false),
                    HighPrice = table.Column<double>(type: "float", nullable: false),
                    LowPrice = table.Column<double>(type: "float", nullable: false),
                    ClosePrice = table.Column<double>(type: "float", nullable: false),
                    Volume = table.Column<double>(type: "float", nullable: false),
                    LowerVwap = table.Column<double>(type: "float", nullable: false),
                    UpperVwap = table.Column<double>(type: "float", nullable: false),
                    ATR = table.Column<double>(type: "float", nullable: false),
                    EmaMid = table.Column<double>(type: "float", nullable: false),
                    RSI = table.Column<double>(type: "float", nullable: false),
                    RVOL = table.Column<double>(type: "float", nullable: false),
                    BestBidSize = table.Column<double>(type: "float", nullable: false),
                    BestAskSize = table.Column<double>(type: "float", nullable: false),
                    BestAskPrice = table.Column<double>(type: "float", nullable: false),
                    BestBidPrice = table.Column<double>(type: "float", nullable: false),
                    ObiTotalBidVolume = table.Column<double>(type: "float", nullable: false),
                    ObiTotalAskVolume = table.Column<double>(type: "float", nullable: false),
                    ObiImbalance = table.Column<double>(type: "float", nullable: false),
                    AverageSpread = table.Column<double>(type: "float", nullable: false),
                    IsStale = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistoricalData", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HistoricalData");
        }
    }
}
