using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class Add_TrailOrderAdjustment_Audit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrailOrderAdjustment",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Symbol = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimestampEst = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PrevTrailPctg = table.Column<double>(type: "float", nullable: false),
                    NewTrailPctg = table.Column<double>(type: "float", nullable: false),
                    IsProfitable = table.Column<bool>(type: "bit", nullable: false),
                    UnrealizedPnL = table.Column<double>(type: "float", nullable: false),
                    PositionQty = table.Column<double>(type: "float", nullable: false),
                    PositionType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EntryPrice = table.Column<double>(type: "float", nullable: false),
                    CurrentPrice = table.Column<double>(type: "float", nullable: false),
                    TakeProfitPrice = table.Column<double>(type: "float", nullable: true),
                    TimeOpen = table.Column<TimeSpan>(type: "time", nullable: false),
                    ATR = table.Column<double>(type: "float", nullable: false),
                    RVOL = table.Column<double>(type: "float", nullable: false),
                    RSI = table.Column<double>(type: "float", nullable: false),
                    EmaShort = table.Column<double>(type: "float", nullable: false),
                    EmaMid = table.Column<double>(type: "float", nullable: false),
                    VWAP = table.Column<double>(type: "float", nullable: false),
                    UpperVwap = table.Column<double>(type: "float", nullable: false),
                    LowerVwap = table.Column<double>(type: "float", nullable: false),
                    Open = table.Column<double>(type: "float", nullable: false),
                    High = table.Column<double>(type: "float", nullable: false),
                    Low = table.Column<double>(type: "float", nullable: false),
                    Close = table.Column<double>(type: "float", nullable: false),
                    ReplacementOrderType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrailOrderAdjustment", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrailOrderAdjustment_Symbol_TimestampEst",
                table: "TrailOrderAdjustment",
                columns: new[] { "Symbol", "TimestampEst" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrailOrderAdjustment");
        }
    }
}
