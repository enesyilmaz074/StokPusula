using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StokPusula.Data.Migrations
{
    /// <inheritdoc />
    public partial class KararAraclari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Mevsim",
                table: "Urunler",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Kim",
                table: "Satislar",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Kim",
                table: "Hareketler",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Ad",
                table: "AspNetUsers",
                type: "TEXT",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PatronId",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Eslesmeler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KullaniciId = table.Column<string>(type: "TEXT", nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Imza = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Json = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Eslesmeler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Eslesmeler_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Kasa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KullaniciId = table.Column<string>(type: "TEXT", nullable: false),
                    Zaman = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Tur = table.Column<int>(type: "INTEGER", nullable: false),
                    KasaTutar = table.Column<decimal>(type: "TEXT", nullable: false),
                    BorcTutar = table.Column<decimal>(type: "TEXT", nullable: false),
                    Tedarikci = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Aciklama = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Kim = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SatisId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kasa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kasa_AspNetUsers_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Kasa_Satislar_SatisId",
                        column: x => x.SatisId,
                        principalTable: "Satislar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_PatronId",
                table: "AspNetUsers",
                column: "PatronId");

            migrationBuilder.CreateIndex(
                name: "IX_Eslesmeler_KullaniciId_Tur_Imza",
                table: "Eslesmeler",
                columns: new[] { "KullaniciId", "Tur", "Imza" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kasa_KullaniciId_Zaman",
                table: "Kasa",
                columns: new[] { "KullaniciId", "Zaman" });

            migrationBuilder.CreateIndex(
                name: "IX_Kasa_SatisId",
                table: "Kasa",
                column: "SatisId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Eslesmeler");

            migrationBuilder.DropTable(
                name: "Kasa");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_PatronId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "Mevsim",
                table: "Urunler");

            migrationBuilder.DropColumn(
                name: "Kim",
                table: "Satislar");

            migrationBuilder.DropColumn(
                name: "Kim",
                table: "Hareketler");

            migrationBuilder.DropColumn(
                name: "Ad",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PatronId",
                table: "AspNetUsers");
        }
    }
}
