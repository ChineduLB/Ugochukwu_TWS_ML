using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class AddStockTradeEntryDetail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockTradeEntryDetails",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Symbol = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AlertTime = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ObiImbalance = table.Column<double>(type: "float", nullable: false),
                    ObiBaseThreshold = table.Column<double>(type: "float", nullable: false),
                    ObiAdjThreshold = table.Column<double>(type: "float", nullable: false),
                    TotalBidVolume = table.Column<double>(type: "float", nullable: false),
                    TotalAskVolume = table.Column<double>(type: "float", nullable: false),
                    OrderBookBias = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ObiMessage = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    BestBidSize = table.Column<double>(type: "float", nullable: false),
                    BestAskSize = table.Column<double>(type: "float", nullable: false),
                    BestBidPrice = table.Column<double>(type: "float", nullable: false),
                    BestAskPrice = table.Column<double>(type: "float", nullable: false),
                    Spread = table.Column<double>(type: "float", nullable: false),
                    MaxAllowedSpreadPct = table.Column<double>(type: "float", nullable: false),
                    GoodSpread = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    LiquidityTier = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BboMessage = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastTradePrice = table.Column<double>(type: "float", nullable: false),
                    HittingBid = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    LiftingAsk = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Close = table.Column<double>(type: "float", nullable: false),
                    Open = table.Column<double>(type: "float", nullable: false),
                    High = table.Column<double>(type: "float", nullable: false),
                    Low = table.Column<double>(type: "float", nullable: false),
                    Volume = table.Column<double>(type: "float", nullable: false),
                    VWAP = table.Column<double>(type: "float", nullable: false),
                    LowerVWAP = table.Column<double>(type: "float", nullable: false),
                    UpperVWAP = table.Column<double>(type: "float", nullable: false),
                    RSI = table.Column<double>(type: "float", nullable: false),
                    RVOL = table.Column<double>(type: "float", nullable: false),
                    ATR = table.Column<double>(type: "float", nullable: false),
                    EmaShort = table.Column<double>(type: "float", nullable: false),
                    EmaMid = table.Column<double>(type: "float", nullable: false),
                    Bid = table.Column<double>(type: "float", nullable: false),
                    Ask = table.Column<double>(type: "float", nullable: false),
                    Tick = table.Column<double>(type: "float", nullable: false),
                    SpreadPct = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTradeEntryDetails", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeEntryDetails_AlertTime",
                table: "StockTradeEntryDetails",
                column: "AlertTime");

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeEntryDetails_Symbol",
                table: "StockTradeEntryDetails",
                column: "Symbol");

            migrationBuilder.CreateIndex(
                name: "IX_StockTradeEntryDetails_Symbol_AlertTime",
                table: "StockTradeEntryDetails",
                columns: new[] { "Symbol", "AlertTime" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockTradeEntryDetails");
        }
    }
}
