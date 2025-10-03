using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ugochukwu_TWS_CS.Migrations
{
    /// <inheritdoc />
    public partial class AddTickSizeRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TickSizeRecords",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Symbol = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Field = table.Column<int>(type: "int", nullable: false),
                    Size = table.Column<int>(type: "int", nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimestampEst = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TickSizeRecords", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TickSizeRecords_Symbol_TimestampUtc",
                table: "TickSizeRecords",
                columns: new[] { "Symbol", "TimestampUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TickSizeRecords");
        }
    }
}
