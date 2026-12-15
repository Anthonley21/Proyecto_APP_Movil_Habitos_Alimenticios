using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NutriApp.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Avisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Avisos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Titulo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Mensaje = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    BotonesJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Desde = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    Hasta = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    DiasMinimosUso = table.Column<int>(type: "integer", nullable: false),
                    UnaSolaVez = table.Column<bool>(type: "boolean", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    ActualizadoEn = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Avisos", x => x.Id);
                    table.CheckConstraint("CK_Avisos_DiasMinimosUso", "\"DiasMinimosUso\" BETWEEN 0 AND 365");
                    table.CheckConstraint("CK_Avisos_Fechas", "\"Desde\" IS NULL OR \"Hasta\" IS NULL OR \"Desde\" < \"Hasta\"");
                });

            migrationBuilder.CreateTable(
                name: "AvisosRespuestas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AvisoId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<string>(type: "text", nullable: false),
                    Boton = table.Column<int>(type: "integer", nullable: true),
                    Accion = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    RespondidoEn = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisosRespuestas", x => x.Id);
                    table.CheckConstraint("CK_AvisosRespuestas_Boton", "\"Boton\" IS NULL OR \"Boton\" BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_AvisosRespuestas_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AvisosRespuestas_Avisos_AvisoId",
                        column: x => x.AvisoId,
                        principalTable: "Avisos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AvisosRespuestas_AvisoId_UsuarioId",
                table: "AvisosRespuestas",
                columns: new[] { "AvisoId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AvisosRespuestas_UsuarioId",
                table: "AvisosRespuestas",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AvisosRespuestas");

            migrationBuilder.DropTable(
                name: "Avisos");
        }
    }
}
