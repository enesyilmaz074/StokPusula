using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StokPusula.Data.Migrations
{
    /// <inheritdoc />
    public partial class IsletmeOzellikleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AlisFiyati",
                table: "Urunler",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KoliAdedi",
                table: "Urunler",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "MinSiparis",
                table: "Urunler",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SonSayim",
                table: "Urunler",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tedarikci",
                table: "Urunler",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "Hareketler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UrunId = table.Column<int>(type: "INTEGER", nullable: false),
                    Zaman = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Tur = table.Column<int>(type: "INTEGER", nullable: false),
                    Onceki = table.Column<int>(type: "INTEGER", nullable: false),
                    Yeni = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hareketler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hareketler_Urunler_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urunler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Hareketler_UrunId_Zaman",
                table: "Hareketler",
                columns: new[] { "UrunId", "Zaman" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Hareketler");

            migrationBuilder.DropColumn(
                name: "AlisFiyati",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "KoliAdedi",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "MinSiparis",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "SonSayim",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "Tedarikci",
                table: "Urunler");
        }
    }
}
