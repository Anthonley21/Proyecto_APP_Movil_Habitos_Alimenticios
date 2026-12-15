using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NutriApp.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AvisosTipo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Tipo",
                table: "Avisos",
                type: "character varying(15)",
                maxLength: 15,
                nullable: false,
                defaultValue: "normal");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Avisos_Tipo",
                table: "Avisos",
                sql: "\"Tipo\" IN ('normal', 'mantenimiento', 'fin')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Avisos_Tipo",
                table: "Avisos");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Avisos");
        }
    }
}
