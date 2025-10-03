using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class EmaShort : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            //migrationBuilder.RenameColumn(
            //    name: "LowerVwapBand",
            //    table: "HistoricalData",
            //    newName: "LowerVwap");

            migrationBuilder.AddColumn<double>(
                name: "EmaShort",
                table: "HistoricalData",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        //protected override void Down(MigrationBuilder migrationBuilder)
        //{
        //    migrationBuilder.DropColumn(
        //        name: "EmaMid",
        //        table: "HistoricalData");

        //    migrationBuilder.RenameColumn(
        //        name: "LowerVwap",
        //        table: "HistoricalData",
        //        newName: "LowerVwapBand");
        //}
    }
}
