using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests;

/// <summary>
/// ACT-07.2 · El modelo de la base para el registro de agua con foto. No necesita base de datos: revisa el modelo de
/// EF Core (el mismo que genera la migración). Las restricciones se prueban de verdad en PostgreSQL con
/// datos/bd/pruebas/act07_2_restricciones_agua.sql (en una rama de Neon).
/// </summary>
public class AguaModeloTests
{
    private static IModel Modelo()
    {
        var db = new NutriAppDbContext(new DbContextOptionsBuilder<NutriAppDbContext>()
            .UseNpgsql("Host=localhost;Database=solo_modelo").Options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Tabla<T>() => Modelo().FindEntityType(typeof(T))!;

    [Fact]
    public void La_misma_persona_no_puede_subir_dos_veces_la_misma_foto()
    {
        var foto = Tabla<FotoAgua>();
        var indices = foto.GetIndexes().Where(i => i.IsUnique)
            .Select(i => (i.GetDatabaseName(), string.Join(",", i.Properties.Select(p => p.Name))))
            .ToList();
        Assert.Contains(("UX_FotosAgua_Perfil_Hash", "PerfilId,HashSha256"), indices);
        Assert.Contains(("UX_FotosAgua_Perfil_FechaExif", "PerfilId,FechaTomaExif"), indices);
        Assert.Contains(indices, i => i.Item2 == "RegistroAguaId");   // una foto por registro
    }

    [Fact]
    public void El_perfil_de_la_foto_es_siempre_el_del_registro()
    {
        // FK compuesta (RegistroAguaId, PerfilId) → RegistrosAgua (Id, PerfilId), con borrado en cascada
        var fk = Tabla<FotoAgua>().GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(RegistroAgua));
        Assert.Equal(new[] { "RegistroAguaId", "PerfilId" }, fk.Properties.Select(p => p.Name));
        Assert.Equal(new[] { "Id", "PerfilId" }, fk.PrincipalKey.Properties.Select(p => p.Name));
        Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
    }

    [Fact]
    public void Borrar_el_perfil_borra_el_agua_y_los_recordatorios()
    {
        foreach (var t in new[] { typeof(RegistroAgua), typeof(RecordatorioAgua) })
        {
            var fk = Modelo().FindEntityType(t)!.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(PerfilUsuario));
            Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
        }
    }

    [Fact]
    public void No_se_guarda_la_imagen_ni_el_gps()
    {
        var columnas = Tabla<FotoAgua>().GetProperties().Select(p => p.Name.ToLowerInvariant()).ToList();
        string[] prohibidas = ["imagen", "bytes", "contenido", "gps", "latitud", "longitud", "ubicacion"];
        Assert.DoesNotContain(columnas, c => prohibidas.Any(x => c.Contains(x) && c != "tamanobytes"));
        // Los únicos bytes son el hash de 32 bytes
        Assert.Equal(new[] { "HashSha256" }, Tabla<FotoAgua>().GetProperties().Where(p => p.ClrType == typeof(byte[])).Select(p => p.Name));
    }

    [Fact]
    public void Los_estados_y_origenes_estan_restringidos_en_la_base()
    {
        var checks = Tabla<RegistroAgua>().GetCheckConstraints().ToDictionary(c => c.ModelName, c => c.Sql);
        Assert.Contains("'por_confirmar','confirmado','rechazado'", checks["CK_RegistrosAgua_Estado"]);
        Assert.Contains("'foto','manual'", checks["CK_RegistrosAgua_Origen"]);
        Assert.Contains("BETWEEN 1 AND 2000", checks["CK_RegistrosAgua_CantidadMl"]);
        Assert.True(checks.ContainsKey("CK_RegistrosAgua_ConfirmadoConCantidad"));
        // Las constantes del dominio coinciden con el CHECK
        foreach (var e in new[] { EstadoRegistroAgua.PorConfirmar, EstadoRegistroAgua.Confirmado, EstadoRegistroAgua.Rechazado })
            Assert.Contains($"'{e}'", checks["CK_RegistrosAgua_Estado"]);
    }

    [Fact]
    public void La_migracion_carga_los_4_recipientes()
    {
        var datos = Tabla<TipoRecipiente>().GetSeedData()
            .Select(d => ((string)d["Nombre"]!, (int)d["VolumenTipicoMl"]!)).ToList();
        Assert.Equal(new[] { ("Vaso", 250), ("Taza", 240), ("Botella pequeña", 500), ("Tomatodo", 750) }, datos);
    }

    [Fact]
    public void Los_limites_de_la_base_coinciden_con_parametros_motor()
    {
        var p = ParametrosHidratacion.Predeterminados;
        var cantidad = Tabla<RegistroAgua>().GetCheckConstraints().Single(c => c.ModelName == "CK_RegistrosAgua_CantidadMl").Sql;
        Assert.Contains($"BETWEEN {p.CantidadMinMl} AND {p.CantidadMaxMl}", cantidad);
        var meta = Tabla<PerfilUsuario>().GetCheckConstraints().Single(c => c.ModelName == "CK_PerfilesUsuario_MetaAguaMl").Sql;
        Assert.Contains($"BETWEEN {p.MetaPersonalizadaMinMl} AND {p.MetaPersonalizadaMaxMl}", meta);
    }
}
