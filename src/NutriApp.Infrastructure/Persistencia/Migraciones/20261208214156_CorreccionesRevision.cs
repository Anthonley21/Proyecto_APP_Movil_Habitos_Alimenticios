using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NutriApp.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CorreccionesRevision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AlimentoAlergeno_Alergenos_AlergenoId",
                table: "AlimentoAlergeno");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentoAlergeno_Alimentos_AlimentoId",
                table: "AlimentoAlergeno");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentoTipoComida_Alimentos_AlimentoId",
                table: "AlimentoTipoComida");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentoTipoComida_TiposComida_TipoComidaId",
                table: "AlimentoTipoComida");

            migrationBuilder.DropForeignKey(
                name: "FK_HistorialPeso_PerfilesUsuario_PerfilId",
                table: "HistorialPeso");

            migrationBuilder.DropForeignKey(
                name: "FK_PerfilAlergeno_Alergenos_AlergenoId",
                table: "PerfilAlergeno");

            migrationBuilder.DropForeignKey(
                name: "FK_PerfilAlergeno_PerfilesUsuario_PerfilId",
                table: "PerfilAlergeno");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatoTipoComida_Platos_PlatoId",
                table: "PlatoTipoComida");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatoTipoComida_TiposComida_TipoComidaId",
                table: "PlatoTipoComida");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatoTipoComida",
                table: "PlatoTipoComida");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PerfilAlergeno",
                table: "PerfilAlergeno");

            migrationBuilder.DropPrimaryKey(
                name: "PK_HistorialPeso",
                table: "HistorialPeso");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AlimentoTipoComida",
                table: "AlimentoTipoComida");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AlimentoAlergeno",
                table: "AlimentoAlergeno");

            migrationBuilder.DropColumn(
                name: "Categoria",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "EsEcuatoriana",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "IngredientesSinEquivalente",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "PaisOrigen",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "Tiempo",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "CarbDisponibleG",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "CargaGlucemica100g",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "CategoriaIG",
                table: "Alimentos");

            migrationBuilder.DropColumn(
                name: "Fuente",
                table: "Alimentos");

            migrationBuilder.RenameTable(
                name: "PlatoTipoComida",
                newName: "PlatosTiposComida");

            migrationBuilder.RenameTable(
                name: "PerfilAlergeno",
                newName: "PerfilesAlergenos");

            migrationBuilder.RenameTable(
                name: "HistorialPeso",
                newName: "HistorialesPeso");

            migrationBuilder.RenameTable(
                name: "AlimentoTipoComida",
                newName: "AlimentosTiposComida");

            migrationBuilder.RenameTable(
                name: "AlimentoAlergeno",
                newName: "AlimentosAlergenos");

            migrationBuilder.RenameIndex(
                name: "IX_PlatoTipoComida_TipoComidaId",
                table: "PlatosTiposComida",
                newName: "IX_PlatosTiposComida_TipoComidaId");

            migrationBuilder.RenameIndex(
                name: "IX_PerfilAlergeno_AlergenoId",
                table: "PerfilesAlergenos",
                newName: "IX_PerfilesAlergenos_AlergenoId");

            migrationBuilder.RenameIndex(
                name: "IX_HistorialPeso_PerfilId_Fecha",
                table: "HistorialesPeso",
                newName: "IX_HistorialesPeso_PerfilId_Fecha");

            migrationBuilder.RenameIndex(
                name: "IX_AlimentoTipoComida_TipoComidaId",
                table: "AlimentosTiposComida",
                newName: "IX_AlimentosTiposComida_TipoComidaId");

            migrationBuilder.RenameIndex(
                name: "IX_AlimentoAlergeno_AlergenoId",
                table: "AlimentosAlergenos",
                newName: "IX_AlimentosAlergenos_AlergenoId");

            migrationBuilder.AddColumn<string>(
                name: "NotaOrigen",
                table: "Platos",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Subtipo",
                table: "Platos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TiempoMin",
                table: "Platos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FactorCalibracion",
                table: "PerfilesUsuario",
                type: "numeric(4,3)",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<int>(
                name: "MetaAguaMl",
                table: "PerfilesUsuario",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FuenteId",
                table: "Alimentos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatosTiposComida",
                table: "PlatosTiposComida",
                columns: new[] { "PlatoId", "TipoComidaId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_PerfilesAlergenos",
                table: "PerfilesAlergenos",
                columns: new[] { "PerfilId", "AlergenoId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_HistorialesPeso",
                table: "HistorialesPeso",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AlimentosTiposComida",
                table: "AlimentosTiposComida",
                columns: new[] { "AlimentoId", "TipoComidaId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AlimentosAlergenos",
                table: "AlimentosAlergenos",
                columns: new[] { "AlimentoId", "AlergenoId" });

            migrationBuilder.CreateTable(
                name: "CalibracionesEnergia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PerfilId = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Desde = table.Column<DateOnly>(type: "date", nullable: false),
                    PesosUsados = table.Column<int>(type: "integer", nullable: false),
                    Adherencia = table.Column<decimal>(type: "numeric(4,3)", nullable: false),
                    KcalConsumidasPromedio = table.Column<decimal>(type: "numeric(6,1)", nullable: true),
                    GastoEstimadoKcal = table.Column<decimal>(type: "numeric(6,1)", nullable: false),
                    GastoRealKcal = table.Column<decimal>(type: "numeric(6,1)", nullable: true),
                    CambioRealKg = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    CambioPredichoKg = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    CambioPredichoSinCalibrarKg = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    FactorAnterior = table.Column<decimal>(type: "numeric(4,3)", nullable: false),
                    Factor = table.Column<decimal>(type: "numeric(4,3)", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Explicacion = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalibracionesEnergia", x => x.Id);
                    table.CheckConstraint("CK_CalibracionesEnergia_Adherencia", "\"Adherencia\" BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_CalibracionesEnergia_CambioFactor", "\"Motivo\" IN ('ajustado','bajada_rapida') OR \"Factor\" = \"FactorAnterior\"");
                    table.CheckConstraint("CK_CalibracionesEnergia_Factor", "\"Factor\" BETWEEN 0.5 AND 1.5 AND \"FactorAnterior\" BETWEEN 0.5 AND 1.5");
                    table.CheckConstraint("CK_CalibracionesEnergia_Motivo", "\"Motivo\" IN ('ajustado','sin_cambio','en_limite','poca_adherencia','bajada_rapida')");
                    table.CheckConstraint("CK_CalibracionesEnergia_PesosUsados", "\"PesosUsados\" >= 2");
                    table.CheckConstraint("CK_CalibracionesEnergia_Ventana", "\"Desde\" < \"Fecha\"");
                    table.ForeignKey(
                        name: "FK_CalibracionesEnergia_PerfilesUsuario_PerfilId",
                        column: x => x.PerfilId,
                        principalTable: "PerfilesUsuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CategoriasPlato",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriasPlato", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CondicionesSalud",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Clave = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CondicionesSalud", x => x.Id);
                    table.CheckConstraint("CK_CondicionesSalud_Clave", "\"Clave\" ~ '^[a-z_]+$'");
                });

            migrationBuilder.CreateTable(
                name: "FuentesDatos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuentesDatos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Origenes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Origenes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecordatoriosAgua",
                columns: table => new
                {
                    PerfilId = table.Column<int>(type: "integer", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false),
                    HoraInicio = table.Column<TimeOnly>(type: "time", nullable: false),
                    HoraFin = table.Column<TimeOnly>(type: "time", nullable: false),
                    IntervaloMin = table.Column<int>(type: "integer", nullable: false),
                    HoraDesayuno = table.Column<TimeOnly>(type: "time", nullable: false, defaultValue: new TimeOnly(7, 0, 0)),
                    HoraAlmuerzo = table.Column<TimeOnly>(type: "time", nullable: false, defaultValue: new TimeOnly(12, 30, 0)),
                    HoraCena = table.Column<TimeOnly>(type: "time", nullable: false, defaultValue: new TimeOnly(19, 0, 0)),
                    ActualizadoEn = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecordatoriosAgua", x => x.PerfilId);
                    table.CheckConstraint("CK_RecordatoriosAgua_Horas", "\"HoraFin\" > \"HoraInicio\"");
                    table.CheckConstraint("CK_RecordatoriosAgua_HorasComida", "\"HoraDesayuno\" < \"HoraAlmuerzo\" AND \"HoraAlmuerzo\" < \"HoraCena\"");
                    table.CheckConstraint("CK_RecordatoriosAgua_IntervaloMin", "\"IntervaloMin\" BETWEEN 30 AND 240");
                    table.ForeignKey(
                        name: "FK_RecordatoriosAgua_PerfilesUsuario_PerfilId",
                        column: x => x.PerfilId,
                        principalTable: "PerfilesUsuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosAgua",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PerfilId = table.Column<int>(type: "integer", nullable: false),
                    FechaHoraConsumo = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    CantidadMl = table.Column<int>(type: "integer", nullable: true),
                    Origen = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Estado = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosAgua", x => x.Id);
                    table.UniqueConstraint("AK_RegistrosAgua_Id_PerfilId", x => new { x.Id, x.PerfilId });
                    table.CheckConstraint("CK_RegistrosAgua_CantidadMl", "\"CantidadMl\" IS NULL OR \"CantidadMl\" BETWEEN 1 AND 2000");
                    table.CheckConstraint("CK_RegistrosAgua_ConfirmadoConCantidad", "\"Estado\" <> 'confirmado' OR \"CantidadMl\" IS NOT NULL");
                    table.CheckConstraint("CK_RegistrosAgua_Estado", "\"Estado\" IN ('por_confirmar','confirmado','rechazado')");
                    table.CheckConstraint("CK_RegistrosAgua_Origen", "\"Origen\" IN ('foto','manual')");
                    table.ForeignKey(
                        name: "FK_RegistrosAgua_PerfilesUsuario_PerfilId",
                        column: x => x.PerfilId,
                        principalTable: "PerfilesUsuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TiposRecipiente",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    VolumenTipicoMl = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TiposRecipiente", x => x.Id);
                    table.CheckConstraint("CK_TiposRecipiente_VolumenTipicoMl", "\"VolumenTipicoMl\" BETWEEN 50 AND 2000");
                });

            migrationBuilder.CreateTable(
                name: "PlatosCategorias",
                columns: table => new
                {
                    PlatoId = table.Column<int>(type: "integer", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatosCategorias", x => new { x.PlatoId, x.CategoriaId });
                    table.CheckConstraint("CK_PlatosCategorias_Orden", "\"Orden\" >= 1");
                    table.ForeignKey(
                        name: "FK_PlatosCategorias_CategoriasPlato_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "CategoriasPlato",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlatosCategorias_Platos_PlatoId",
                        column: x => x.PlatoId,
                        principalTable: "Platos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PerfilesCondiciones",
                columns: table => new
                {
                    PerfilId = table.Column<int>(type: "integer", nullable: false),
                    CondicionId = table.Column<int>(type: "integer", nullable: false),
                    IndicacionMedica = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RegistradaEn = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerfilesCondiciones", x => new { x.PerfilId, x.CondicionId });
                    table.CheckConstraint("CK_PerfilesCondiciones_IndicacionMedica", "\"IndicacionMedica\" IS NULL OR length(btrim(\"IndicacionMedica\")) > 0");
                    table.ForeignKey(
                        name: "FK_PerfilesCondiciones_CondicionesSalud_CondicionId",
                        column: x => x.CondicionId,
                        principalTable: "CondicionesSalud",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PerfilesCondiciones_PerfilesUsuario_PerfilId",
                        column: x => x.PerfilId,
                        principalTable: "PerfilesUsuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PlatosOrigenes",
                columns: table => new
                {
                    PlatoId = table.Column<int>(type: "integer", nullable: false),
                    OrigenId = table.Column<int>(type: "integer", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatosOrigenes", x => new { x.PlatoId, x.OrigenId });
                    table.CheckConstraint("CK_PlatosOrigenes_Orden", "\"Orden\" >= 1");
                    table.ForeignKey(
                        name: "FK_PlatosOrigenes_Origenes_OrigenId",
                        column: x => x.OrigenId,
                        principalTable: "Origenes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlatosOrigenes_Platos_PlatoId",
                        column: x => x.PlatoId,
                        principalTable: "Platos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FotosAgua",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RegistroAguaId = table.Column<int>(type: "integer", nullable: false),
                    PerfilId = table.Column<int>(type: "integer", nullable: false),
                    HashSha256 = table.Column<byte[]>(type: "bytea", nullable: false),
                    HashPerceptual = table.Column<long>(type: "bigint", nullable: false),
                    FechaTomaExif = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    MarcaDispositivo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ModeloDispositivo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AnchoPx = table.Column<int>(type: "integer", nullable: false),
                    AltoPx = table.Column<int>(type: "integer", nullable: false),
                    TamanoBytes = table.Column<int>(type: "integer", nullable: false),
                    RecibidaEn = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    TipoRecipienteId = table.Column<int>(type: "integer", nullable: true),
                    VolumenEstimadoMl = table.Column<int>(type: "integer", nullable: true),
                    NivelLlenadoPct = table.Column<int>(type: "integer", nullable: true),
                    EsAgua = table.Column<bool>(type: "boolean", nullable: true),
                    Confianza = table.Column<decimal>(type: "numeric(3,2)", nullable: true),
                    ModeloAnalisis = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AnalizadaEn = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    ClaveArchivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotosAgua", x => x.Id);
                    table.CheckConstraint("CK_FotosAgua_Confianza", "\"Confianza\" IS NULL OR \"Confianza\" BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_FotosAgua_Dimensiones", "\"AnchoPx\" > 0 AND \"AltoPx\" > 0 AND \"TamanoBytes\" > 0");
                    table.CheckConstraint("CK_FotosAgua_HashSha256", "octet_length(\"HashSha256\") = 32");
                    table.CheckConstraint("CK_FotosAgua_NivelLlenadoPct", "\"NivelLlenadoPct\" IS NULL OR \"NivelLlenadoPct\" BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_FotosAgua_VolumenEstimadoMl", "\"VolumenEstimadoMl\" IS NULL OR \"VolumenEstimadoMl\" BETWEEN 0 AND 2000");
                    table.ForeignKey(
                        name: "FK_FotosAgua_RegistrosAgua_RegistroAguaId_PerfilId",
                        columns: x => new { x.RegistroAguaId, x.PerfilId },
                        principalTable: "RegistrosAgua",
                        principalColumns: new[] { "Id", "PerfilId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FotosAgua_TiposRecipiente_TipoRecipienteId",
                        column: x => x.TipoRecipienteId,
                        principalTable: "TiposRecipiente",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CondicionesSalud",
                columns: new[] { "Id", "Clave", "Descripcion", "Nombre" },
                values: new object[,]
                {
                    { 1, "hipoglucemia", "Azúcar en la sangre por debajo de lo normal. Se registra; el menú no cambia.", "Hipoglucemia" },
                    { 2, "hipotension", "Presión arterial baja. Se registra; el menú no cambia.", "Hipotensión" }
                });

            migrationBuilder.InsertData(
                table: "TiposRecipiente",
                columns: new[] { "Id", "Nombre", "VolumenTipicoMl" },
                values: new object[,]
                {
                    { 1, "Vaso", 250 },
                    { 2, "Taza", 240 },
                    { 3, "Botella pequeña", 500 },
                    { 4, "Tomatodo", 750 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Platos_CalidadNutricional",
                table: "Platos",
                sql: "\"CalidadNutricional\" IN ('confiable','aceptable','baja')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Platos_Clasificacion",
                table: "Platos",
                sql: "\"Clasificacion\" IN ('preparable en Ecuador','preparable con sustituto','excluida (ingredientes no disponibles)')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Platos_Dificultad",
                table: "Platos",
                sql: "\"Dificultad\" IS NULL OR \"Dificultad\" IN ('Fácil','Media','Difícil')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Platos_TiempoMin",
                table: "Platos",
                sql: "\"TiempoMin\" IS NULL OR \"TiempoMin\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlatoIngredientes_Estado",
                table: "PlatoIngredientes",
                sql: "\"Estado\" IN ('ok','condimento','sin cantidad','agua','cantidad asumida (1 cucharada)','adorno (sin cantidad)','disponible sin dato nutricional','sin equivalente','unidad sin peso conocido','convertido de cocido a seco')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PerfilesUsuario_FactorCalibracion",
                table: "PerfilesUsuario",
                sql: "\"FactorCalibracion\" BETWEEN 0.5 AND 1.5");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PerfilesUsuario_MetaAguaMl",
                table: "PerfilesUsuario",
                sql: "\"MetaAguaMl\" IS NULL OR \"MetaAguaMl\" BETWEEN 500 AND 5000");

            migrationBuilder.CreateIndex(
                name: "IX_Alimentos_FuenteId",
                table: "Alimentos",
                column: "FuenteId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alimentos_CalidadAzucar",
                table: "Alimentos",
                sql: "\"CalidadAzucar\" IN ('alta','media','estimada','sin dato')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Alimentos_CalidadIG",
                table: "Alimentos",
                sql: "\"CalidadIG\" IN ('alta','media','baja','no aplica','sin dato')");

            migrationBuilder.CreateIndex(
                name: "IX_CalibracionesEnergia_PerfilId_Fecha",
                table: "CalibracionesEnergia",
                columns: new[] { "PerfilId", "Fecha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CategoriasPlato_Nombre",
                table: "CategoriasPlato",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CondicionesSalud_Clave",
                table: "CondicionesSalud",
                column: "Clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CondicionesSalud_Nombre",
                table: "CondicionesSalud",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FotosAgua_RegistroAguaId",
                table: "FotosAgua",
                column: "RegistroAguaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FotosAgua_RegistroAguaId_PerfilId",
                table: "FotosAgua",
                columns: new[] { "RegistroAguaId", "PerfilId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FotosAgua_TipoRecipienteId",
                table: "FotosAgua",
                column: "TipoRecipienteId");

            migrationBuilder.CreateIndex(
                name: "UX_FotosAgua_Perfil_FechaExif",
                table: "FotosAgua",
                columns: new[] { "PerfilId", "FechaTomaExif" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FotosAgua_Perfil_Hash",
                table: "FotosAgua",
                columns: new[] { "PerfilId", "HashSha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FuentesDatos_Nombre",
                table: "FuentesDatos",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Origenes_Nombre",
                table: "Origenes",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PerfilesCondiciones_CondicionId",
                table: "PerfilesCondiciones",
                column: "CondicionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatosCategorias_CategoriaId",
                table: "PlatosCategorias",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatosOrigenes_OrigenId",
                table: "PlatosOrigenes",
                column: "OrigenId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAgua_PerfilId_Fecha",
                table: "RegistrosAgua",
                columns: new[] { "PerfilId", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_TiposRecipiente_Nombre",
                table: "TiposRecipiente",
                column: "Nombre",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Alimentos_FuentesDatos_FuenteId",
                table: "Alimentos",
                column: "FuenteId",
                principalTable: "FuentesDatos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentosAlergenos_Alergenos_AlergenoId",
                table: "AlimentosAlergenos",
                column: "AlergenoId",
                principalTable: "Alergenos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentosAlergenos_Alimentos_AlimentoId",
                table: "AlimentosAlergenos",
                column: "AlimentoId",
                principalTable: "Alimentos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentosTiposComida_Alimentos_AlimentoId",
                table: "AlimentosTiposComida",
                column: "AlimentoId",
                principalTable: "Alimentos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentosTiposComida_TiposComida_TipoComidaId",
                table: "AlimentosTiposComida",
                column: "TipoComidaId",
                principalTable: "TiposComida",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HistorialesPeso_PerfilesUsuario_PerfilId",
                table: "HistorialesPeso",
                column: "PerfilId",
                principalTable: "PerfilesUsuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PerfilesAlergenos_Alergenos_AlergenoId",
                table: "PerfilesAlergenos",
                column: "AlergenoId",
                principalTable: "Alergenos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PerfilesAlergenos_PerfilesUsuario_PerfilId",
                table: "PerfilesAlergenos",
                column: "PerfilId",
                principalTable: "PerfilesUsuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatosTiposComida_Platos_PlatoId",
                table: "PlatosTiposComida",
                column: "PlatoId",
                principalTable: "Platos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatosTiposComida_TiposComida_TipoComidaId",
                table: "PlatosTiposComida",
                column: "TipoComidaId",
                principalTable: "TiposComida",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Alimentos_FuentesDatos_FuenteId",
                table: "Alimentos");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentosAlergenos_Alergenos_AlergenoId",
                table: "AlimentosAlergenos");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentosAlergenos_Alimentos_AlimentoId",
                table: "AlimentosAlergenos");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentosTiposComida_Alimentos_AlimentoId",
                table: "AlimentosTiposComida");

            migrationBuilder.DropForeignKey(
                name: "FK_AlimentosTiposComida_TiposComida_TipoComidaId",
                table: "AlimentosTiposComida");

            migrationBuilder.DropForeignKey(
                name: "FK_HistorialesPeso_PerfilesUsuario_PerfilId",
                table: "HistorialesPeso");

            migrationBuilder.DropForeignKey(
                name: "FK_PerfilesAlergenos_Alergenos_AlergenoId",
                table: "PerfilesAlergenos");

            migrationBuilder.DropForeignKey(
                name: "FK_PerfilesAlergenos_PerfilesUsuario_PerfilId",
                table: "PerfilesAlergenos");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatosTiposComida_Platos_PlatoId",
                table: "PlatosTiposComida");

            migrationBuilder.DropForeignKey(
                name: "FK_PlatosTiposComida_TiposComida_TipoComidaId",
                table: "PlatosTiposComida");

            migrationBuilder.DropTable(
                name: "CalibracionesEnergia");

            migrationBuilder.DropTable(
                name: "FotosAgua");

            migrationBuilder.DropTable(
                name: "FuentesDatos");

            migrationBuilder.DropTable(
                name: "PerfilesCondiciones");

            migrationBuilder.DropTable(
                name: "PlatosCategorias");

            migrationBuilder.DropTable(
                name: "PlatosOrigenes");

            migrationBuilder.DropTable(
                name: "RecordatoriosAgua");

            migrationBuilder.DropTable(
                name: "RegistrosAgua");

            migrationBuilder.DropTable(
                name: "TiposRecipiente");

            migrationBuilder.DropTable(
                name: "CondicionesSalud");

            migrationBuilder.DropTable(
                name: "CategoriasPlato");

            migrationBuilder.DropTable(
                name: "Origenes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Platos_CalidadNutricional",
                table: "Platos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Platos_Clasificacion",
                table: "Platos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Platos_Dificultad",
                table: "Platos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Platos_TiempoMin",
                table: "Platos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PlatoIngredientes_Estado",
                table: "PlatoIngredientes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PerfilesUsuario_FactorCalibracion",
                table: "PerfilesUsuario");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PerfilesUsuario_MetaAguaMl",
                table: "PerfilesUsuario");

            migrationBuilder.DropIndex(
                name: "IX_Alimentos_FuenteId",
                table: "Alimentos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Alimentos_CalidadAzucar",
                table: "Alimentos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Alimentos_CalidadIG",
                table: "Alimentos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PlatosTiposComida",
                table: "PlatosTiposComida");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PerfilesAlergenos",
                table: "PerfilesAlergenos");

            migrationBuilder.DropPrimaryKey(
                name: "PK_HistorialesPeso",
                table: "HistorialesPeso");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AlimentosTiposComida",
                table: "AlimentosTiposComida");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AlimentosAlergenos",
                table: "AlimentosAlergenos");

            migrationBuilder.DropColumn(
                name: "NotaOrigen",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "Subtipo",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "TiempoMin",
                table: "Platos");

            migrationBuilder.DropColumn(
                name: "FactorCalibracion",
                table: "PerfilesUsuario");

            migrationBuilder.DropColumn(
                name: "MetaAguaMl",
                table: "PerfilesUsuario");

            migrationBuilder.DropColumn(
                name: "FuenteId",
                table: "Alimentos");

            migrationBuilder.RenameTable(
                name: "PlatosTiposComida",
                newName: "PlatoTipoComida");

            migrationBuilder.RenameTable(
                name: "PerfilesAlergenos",
                newName: "PerfilAlergeno");

            migrationBuilder.RenameTable(
                name: "HistorialesPeso",
                newName: "HistorialPeso");

            migrationBuilder.RenameTable(
                name: "AlimentosTiposComida",
                newName: "AlimentoTipoComida");

            migrationBuilder.RenameTable(
                name: "AlimentosAlergenos",
                newName: "AlimentoAlergeno");

            migrationBuilder.RenameIndex(
                name: "IX_PlatosTiposComida_TipoComidaId",
                table: "PlatoTipoComida",
                newName: "IX_PlatoTipoComida_TipoComidaId");

            migrationBuilder.RenameIndex(
                name: "IX_PerfilesAlergenos_AlergenoId",
                table: "PerfilAlergeno",
                newName: "IX_PerfilAlergeno_AlergenoId");

            migrationBuilder.RenameIndex(
                name: "IX_HistorialesPeso_PerfilId_Fecha",
                table: "HistorialPeso",
                newName: "IX_HistorialPeso_PerfilId_Fecha");

            migrationBuilder.RenameIndex(
                name: "IX_AlimentosTiposComida_TipoComidaId",
                table: "AlimentoTipoComida",
                newName: "IX_AlimentoTipoComida_TipoComidaId");

            migrationBuilder.RenameIndex(
                name: "IX_AlimentosAlergenos_AlergenoId",
                table: "AlimentoAlergeno",
                newName: "IX_AlimentoAlergeno_AlergenoId");

            migrationBuilder.AddColumn<string>(
                name: "Categoria",
                table: "Platos",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsEcuatoriana",
                table: "Platos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "IngredientesSinEquivalente",
                table: "Platos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaisOrigen",
                table: "Platos",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tiempo",
                table: "Platos",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CarbDisponibleG",
                table: "Alimentos",
                type: "numeric(7,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CargaGlucemica100g",
                table: "Alimentos",
                type: "numeric(6,1)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CategoriaIG",
                table: "Alimentos",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Fuente",
                table: "Alimentos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PlatoTipoComida",
                table: "PlatoTipoComida",
                columns: new[] { "PlatoId", "TipoComidaId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_PerfilAlergeno",
                table: "PerfilAlergeno",
                columns: new[] { "PerfilId", "AlergenoId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_HistorialPeso",
                table: "HistorialPeso",
                column: "Id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_AlimentoTipoComida",
                table: "AlimentoTipoComida",
                columns: new[] { "AlimentoId", "TipoComidaId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AlimentoAlergeno",
                table: "AlimentoAlergeno",
                columns: new[] { "AlimentoId", "AlergenoId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentoAlergeno_Alergenos_AlergenoId",
                table: "AlimentoAlergeno",
                column: "AlergenoId",
                principalTable: "Alergenos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentoAlergeno_Alimentos_AlimentoId",
                table: "AlimentoAlergeno",
                column: "AlimentoId",
                principalTable: "Alimentos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentoTipoComida_Alimentos_AlimentoId",
                table: "AlimentoTipoComida",
                column: "AlimentoId",
                principalTable: "Alimentos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AlimentoTipoComida_TiposComida_TipoComidaId",
                table: "AlimentoTipoComida",
                column: "TipoComidaId",
                principalTable: "TiposComida",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_HistorialPeso_PerfilesUsuario_PerfilId",
                table: "HistorialPeso",
                column: "PerfilId",
                principalTable: "PerfilesUsuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PerfilAlergeno_Alergenos_AlergenoId",
                table: "PerfilAlergeno",
                column: "AlergenoId",
                principalTable: "Alergenos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PerfilAlergeno_PerfilesUsuario_PerfilId",
                table: "PerfilAlergeno",
                column: "PerfilId",
                principalTable: "PerfilesUsuario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatoTipoComida_Platos_PlatoId",
                table: "PlatoTipoComida",
                column: "PlatoId",
                principalTable: "Platos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PlatoTipoComida_TiposComida_TipoComidaId",
                table: "PlatoTipoComida",
                column: "TipoComidaId",
                principalTable: "TiposComida",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
