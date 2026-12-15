using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LightPOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class LegacyImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LegacyImports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SourceSha256 = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceFileName = table.Column<string>(type: "TEXT", nullable: false),
                    ImportedAtUtcMs = table.Column<long>(type: "INTEGER", nullable: false),
                    Report = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacyImports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LegacySales",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LegacySaleId = table.Column<int>(type: "INTEGER", nullable: false),
                    CashierId = table.Column<int>(type: "INTEGER", nullable: true),
                    TotalPrice = table.Column<string>(type: "TEXT", nullable: false),
                    PaidPrice = table.Column<string>(type: "TEXT", nullable: false),
                    ChangePrice = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LegacySales", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LegacySales_Users_CashierId",
                        column: x => x.CashierId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LegacyImports_SourceSha256",
                table: "LegacyImports",
                column: "SourceSha256",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LegacySales_CashierId",
                table: "LegacySales",
                column: "CashierId");

            migrationBuilder.CreateIndex(
                name: "IX_LegacySales_LegacySaleId",
                table: "LegacySales",
                column: "LegacySaleId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LegacyImports");

            migrationBuilder.DropTable(
                name: "LegacySales");
        }
    }
}
