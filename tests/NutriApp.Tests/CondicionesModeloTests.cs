using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests;

/// <summary>
/// ACT-09.2 · El modelo de la base para las condiciones de salud sin regla. No necesita base de datos: revisa el
/// modelo de EF Core (el mismo que genera la migración). Las restricciones se prueban de verdad en PostgreSQL con
/// datos/bd/pruebas/act09_2_condiciones.sql (en una rama de Neon).
/// </summary>
public class CondicionesModeloTests
{
    private static IModel Modelo()
    {
        var db = new NutriAppDbContext(new DbContextOptionsBuilder<NutriAppDbContext>()
            .UseNpgsql("Host=localhost;Database=solo_modelo").Options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Tabla<T>() => Modelo().FindEntityType(typeof(T))!;

    [Fact]
    public void El_catalogo_trae_hipoglucemia_e_hipotension()
    {
        var datos = Tabla<CondicionSalud>().GetSeedData()
            .Select(d => ((int)d["Id"]!, (string)d["Clave"]!))
            .OrderBy(x => x.Item1)
            .ToList();
        Assert.Equal([(1, "hipoglucemia"), (2, "hipotension")], datos);
        Assert.Contains(Tabla<CondicionSalud>().GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == "Clave");
    }

    [Fact]
    public void Una_persona_tiene_cada_condicion_una_sola_vez()
    {
        var pk = Tabla<PerfilCondicion>().FindPrimaryKey()!;
        Assert.Equal(new[] { "PerfilId", "CondicionId" }, pk.Properties.Select(p => p.Name));
    }

    [Fact]
    public void Borrar_el_perfil_borra_sus_condiciones_pero_no_se_puede_borrar_una_condicion_en_uso()
    {
        var fks = Tabla<PerfilCondicion>().GetForeignKeys().ToList();
        Assert.Equal(DeleteBehavior.Cascade, fks.Single(f => f.PrincipalEntityType.ClrType == typeof(PerfilUsuario)).DeleteBehavior);
        Assert.Equal(DeleteBehavior.Restrict, fks.Single(f => f.PrincipalEntityType.ClrType == typeof(CondicionSalud)).DeleteBehavior);
    }

    [Fact]
    public void La_indicacion_es_opcional_con_maximo_300_caracteres_y_sin_textos_vacios()
    {
        var ind = Tabla<PerfilCondicion>().FindProperty(nameof(PerfilCondicion.IndicacionMedica))!;
        Assert.True(ind.IsNullable);
        Assert.Equal(300, ind.GetMaxLength());
        Assert.Contains(Tabla<PerfilCondicion>().GetCheckConstraints(), c => c.Name == "CK_PerfilesCondiciones_IndicacionMedica");
    }

    [Fact]
    public void Las_condiciones_no_se_mezclan_con_las_que_tienen_regla()
    {
        // Diabetes e hipertensión siguen siendo columnas del perfil (activan reglas); el catálogo es solo de las sin regla
        var claves = Tabla<CondicionSalud>().GetSeedData().Select(d => (string)d["Clave"]!).ToList();
        Assert.DoesNotContain("diabetes", claves);
        Assert.DoesNotContain("hipertension", claves);
        Assert.NotNull(Tabla<PerfilUsuario>().FindProperty(nameof(PerfilUsuario.TieneHipertension)));
    }
}
