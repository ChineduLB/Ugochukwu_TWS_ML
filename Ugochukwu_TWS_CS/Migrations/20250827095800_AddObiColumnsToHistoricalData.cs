using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class AddObiColumnsToHistoricalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "HistoricalData",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "IsStale",
                table: "HistoricalData",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<double>(
                name: "AdjustedObiThreshold",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "AvgSpreadFrac",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "BaseObiThreshold",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<string>(
                name: "LiquidityTier",
                table: "HistoricalData",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "MaxSpreadFrac",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ObiTimestampUtc",
                table: "HistoricalData",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OrderBookBias",
                table: "HistoricalData",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "TotalVolumeObi",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalData_BarTimeUtc",
                table: "HistoricalData",
                column: "BarTimeUtc");

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalData_Symbol",
                table: "HistoricalData",
                column: "Symbol");

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalData_Symbol_BarTimeUtc",
                table: "HistoricalData",
                columns: new[] { "Symbol", "BarTimeUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_HistoricalData_BarTimeUtc",
                table: "HistoricalData");

            migrationBuilder.DropIndex(
                name: "IX_HistoricalData_Symbol",
                table: "HistoricalData");

            migrationBuilder.DropIndex(
                name: "IX_HistoricalData_Symbol_BarTimeUtc",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "AdjustedObiThreshold",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "AvgSpreadFrac",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "BaseObiThreshold",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "LiquidityTier",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "MaxSpreadFrac",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "ObiTimestampUtc",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "OrderBookBias",
                table: "HistoricalData");

            migrationBuilder.DropColumn(
                name: "TotalVolumeObi",
                table: "HistoricalData");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "HistoricalData",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(16)",
                oldMaxLength: 16);

            migrationBuilder.AlterColumn<string>(
                name: "IsStale",
                table: "HistoricalData",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(8)",
                oldMaxLength: 8);
        }
    }
}
