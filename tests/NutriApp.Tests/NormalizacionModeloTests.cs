using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Datos;
using NutriApp.Infrastructure.Persistencia;
using NutriApp.Tests.Motor;

namespace NutriApp.Tests;

/// <summary>
/// ACT-07.3 · El modelo de EF Core quedó normalizado: tablas en plural, sin columnas derivadas ni con varios valores,
/// y catálogos con su tabla. No necesita base de datos.
/// </summary>
public class NormalizacionModeloTests
{
    private static IModel Modelo()
    {
        var db = new NutriAppDbContext(new DbContextOptionsBuilder<NutriAppDbContext>()
            .UseNpgsql("Host=localhost;Database=solo_modelo").Options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Tabla<T>() => Modelo().FindEntityType(typeof(T))!;

    [Fact]
    public void Las_tablas_estan_en_plural()
    {
        Assert.Equal("AlimentosAlergenos", Tabla<AlimentoAlergeno>().GetTableName());
        Assert.Equal("AlimentosTiposComida", Tabla<AlimentoTipoComida>().GetTableName());
        Assert.Equal("PlatosTiposComida", Tabla<PlatoTipoComida>().GetTableName());
        Assert.Equal("PerfilesAlergenos", Tabla<PerfilAlergeno>().GetTableName());
        Assert.Equal("HistorialesPeso", Tabla<HistorialPeso>().GetTableName());
    }

    [Fact]
    public void No_quedan_columnas_derivadas_ni_con_varios_valores()
    {
        var alimentos = Tabla<Alimento>().GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(alimentos, c => c is "CarbDisponibleG" or "CategoriaIG" or "CargaGlucemica100g" or "Fuente");
        var platos = Tabla<Plato>().GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(platos, c => c is "Categoria" or "PaisOrigen" or "EsEcuatoriana" or "IngredientesSinEquivalente" or "Tiempo");
        Assert.Contains("TiempoMin", platos);
    }

    [Fact]
    public void Tipos_y_origenes_de_plato_son_varios_a_varios_con_cascada_desde_el_plato()
    {
        foreach (var t in new[] { typeof(PlatoCategoria), typeof(PlatoOrigen) })
        {
            var e = Modelo().FindEntityType(t)!;
            Assert.Equal(2, e.FindPrimaryKey()!.Properties.Count);   // (PlatoId, CategoriaId|OrigenId): sin repetidos
            var fks = e.GetForeignKeys().ToList();
            Assert.Equal(DeleteBehavior.Cascade, fks.Single(f => f.PrincipalEntityType.ClrType == typeof(Plato)).DeleteBehavior);
            Assert.Equal(DeleteBehavior.Restrict, fks.Single(f => f.PrincipalEntityType.ClrType != typeof(Plato)).DeleteBehavior);
        }
    }

    [Fact]
    public void La_fuente_de_un_alimento_es_un_catalogo()
    {
        var fk = Tabla<Alimento>().GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(Fuente));
        Assert.Equal("FuenteId", fk.Properties.Single().Name);
        Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior);
        Assert.Contains(Tabla<Fuente>().GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == "Nombre");
    }

    [Fact]
    public void Los_textos_de_catalogo_tienen_lista_cerrada()
    {
        var checks = Modelo().GetEntityTypes().SelectMany(e => e.GetCheckConstraints()).Select(c => c.Name).ToHashSet();
        foreach (var c in new[] { "CK_Alimentos_CalidadAzucar", "CK_Alimentos_CalidadIG", "CK_Platos_Clasificacion",
                     "CK_Platos_CalidadNutricional", "CK_Platos_Dificultad", "CK_Platos_TiempoMin", "CK_PlatoIngredientes_Estado" })
            Assert.Contains(c, checks);
    }

    [Fact]
    public void El_cargador_tiene_un_CSV_por_cada_tabla_del_catalogo_y_en_orden()
    {
        var carpeta = CatalogoCsv.BuscarCarpeta();
        foreach (var t in CargadorCatalogo.Tablas)
            Assert.True(File.Exists(Path.Combine(carpeta, t + ".csv")), $"Falta {t}.csv");
        // Los catálogos se cargan antes que las tablas que los usan
        var orden = CargadorCatalogo.Tablas.ToList();
        Assert.True(orden.IndexOf("FuentesDatos") < orden.IndexOf("Alimentos"));
        Assert.True(orden.IndexOf("Platos") < orden.IndexOf("PlatosCategorias"));
        Assert.True(orden.IndexOf("Origenes") < orden.IndexOf("PlatosOrigenes"));
        // Y no queda ninguna tabla del modelo que tenga CSV sin cargar
        var tablasModelo = Modelo().GetEntityTypes().Select(e => e.GetTableName()).ToHashSet();
        foreach (var csv in Directory.GetFiles(carpeta, "*.csv").Select(Path.GetFileNameWithoutExtension))
        {
            Assert.Contains(csv!, tablasModelo);
            Assert.Contains(csv!, orden);
        }
    }
}
