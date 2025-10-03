using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class Sync_Rename_AvgSpreadFrac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Commission",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EntryAvgFillPrice",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntryFillQty",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntryOrderId",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntryPermId",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EntryTimeEst",
                table: "StockTradeEntryDetails",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExitAvgFillPrice",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExitFillQty",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExitOrderId",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ExitPermId",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExitReason",
                table: "StockTradeEntryDetails",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExitTimeEst",
                table: "StockTradeEntryDetails",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Fees",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HoldTimeSeconds",
                table: "StockTradeEntryDetails",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsClosed",
                table: "StockTradeEntryDetails",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLong",
                table: "StockTradeEntryDetails",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastUpdatedEst",
                table: "StockTradeEntryDetails",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MAE_Pct",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MFE_Pct",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RealizedPnL",
                table: "StockTradeEntryDetails",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Commission",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "EntryAvgFillPrice",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "EntryFillQty",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "EntryOrderId",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "EntryPermId",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "EntryTimeEst",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitAvgFillPrice",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitFillQty",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitOrderId",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitPermId",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitReason",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "ExitTimeEst",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "Fees",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "HoldTimeSeconds",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "IsClosed",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "IsLong",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "LastUpdatedEst",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "MAE_Pct",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "MFE_Pct",
                table: "StockTradeEntryDetails");

            migrationBuilder.DropColumn(
                name: "RealizedPnL",
                table: "StockTradeEntryDetails");
        }
    }
}
