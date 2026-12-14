using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Proyecto.Migrations
{
    /// <inheritdoc />
    public partial class CorregirFkBajaPorMerma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BajasPorMerma_Lotes_LoteIdLote",
                table: "BajasPorMerma");

            migrationBuilder.DropIndex(
                name: "IX_BajasPorMerma_LoteIdLote",
                table: "BajasPorMerma");

            migrationBuilder.DropColumn(
                name: "LoteIdLote",
                table: "BajasPorMerma");

            migrationBuilder.CreateIndex(
                name: "IX_BajasPorMerma_IdLote",
                table: "BajasPorMerma",
                column: "IdLote");

            migrationBuilder.AddForeignKey(
                name: "FK_BajasPorMerma_Lotes_IdLote",
                table: "BajasPorMerma",
                column: "IdLote",
                principalTable: "Lotes",
                principalColumn: "IdLote",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BajasPorMerma_Lotes_IdLote",
                table: "BajasPorMerma");

            migrationBuilder.DropIndex(
                name: "IX_BajasPorMerma_IdLote",
                table: "BajasPorMerma");

            migrationBuilder.AddColumn<int>(
                name: "LoteIdLote",
                table: "BajasPorMerma",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BajasPorMerma_LoteIdLote",
                table: "BajasPorMerma",
                column: "LoteIdLote");

            migrationBuilder.AddForeignKey(
                name: "FK_BajasPorMerma_Lotes_LoteIdLote",
                table: "BajasPorMerma",
                column: "LoteIdLote",
                principalTable: "Lotes",
                principalColumn: "IdLote");
        }
    }
}
