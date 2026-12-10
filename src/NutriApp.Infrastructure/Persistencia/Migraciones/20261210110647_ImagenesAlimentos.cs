using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriApp.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ImagenesAlimentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImagenCredito",
                table: "Alimentos",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagenFuenteUrl",
                table: "Alimentos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImagenUrl",
                table: "Alimentos",
                type: "text",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alimentos_ImagenCredito",
                table: "Alimentos",
                sql: "(\"ImagenUrl\" IS NULL) = (\"ImagenCredito\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alimentos_ImagenUrl",
                table: "Alimentos",
                sql: "\"ImagenUrl\" IS NULL OR \"ImagenUrl\" LIKE 'https://%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Alimentos_ImagenCredito",
                table: "Alimentos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Alimentos_ImagenUrl",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "ImagenCredito",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "ImagenFuenteUrl",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "ImagenUrl",
                table: "Alimentos");
        }
    }
}
