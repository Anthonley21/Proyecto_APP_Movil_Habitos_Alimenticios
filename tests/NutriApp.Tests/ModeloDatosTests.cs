using Microsoft.EntityFrameworkCore;
using NutriApp.Infrastructure.Datos;
using NutriApp.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace NutriApp.Tests;

/// <summary>ACT-07: el modelo de EF Core coincide con el modelo de ACT-03. No necesita base de datos.</summary>
public class ModeloDatosTests
{
    private static readonly string[] TablasPropias =
    [
        // ACT-07.3: las tablas varios a varios y el historial de peso, en plural
        "GruposAlimento", "Alimentos", "Porciones", "Alergenos", "AlimentosAlergenos", "TiposComida", "AlimentosTiposComida",
        "Platos", "PlatoIngredientes", "PlatosTiposComida",
        "PerfilesUsuario", "PerfilesAlergenos", "HistorialesPeso", "Recomendaciones", "RegistrosComida",
        "TiposRecipiente", "RegistrosAgua", "FotosAgua", "RecordatoriosAgua",   // ACT-07.2
        "CondicionesSalud", "PerfilesCondiciones",                               // ACT-09.2
        "FuentesDatos", "CategoriasPlato", "PlatosCategorias", "Origenes", "PlatosOrigenes",   // ACT-07.3
        "CalibracionesEnergia",                                                                // ACT-12 - 08.1
        "Avisos", "AvisosRespuestas",                                                          // ACT-23
    ];

    private static NutriAppDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<NutriAppDbContext>()
            .UseNpgsql("Host=localhost;Database=solo_modelo")   // no se conecta: solo construye el modelo
            .Options);

    [Fact]
    public void Tiene_las_29_tablas_propias_del_modelo()   // ACT-07.2: + 4 del agua; ACT-09.2: + 2 de condiciones; ACT-07.3: + 5 de la normalización; ACT-12 - 08.1: + 1 (calibraciones); ACT-23: + 2 (avisos)
    {
        using var db = CrearContexto();
        var tablas = db.Model.GetEntityTypes().Select(e => e.GetTableName()).ToHashSet();
        foreach (var t in TablasPropias)
            Assert.Contains(t, tablas);
        Assert.Equal(29, TablasPropias.Length);
    }

    [Fact]
    public void Tiene_las_37_claves_foraneas_del_modelo()   // ACT-07.2: + 4 (agua); ACT-09.2: + 2 (condiciones); ACT-07.3: + 5 (fuente, tipos y orígenes de plato); ACT-12 - 08.1: + 1; ACT-23: + 2 (aviso y usuario)
    {
        using var db = CrearContexto();
        var fks = db.Model.GetEntityTypes()
            .Where(e => TablasPropias.Contains(e.GetTableName()))
            .SelectMany(e => e.GetForeignKeys())
            .Count();
        Assert.Equal(37, fks);
    }

    [Fact]
    public void Tiene_las_56_restricciones_CHECK_del_modelo()   // ACT-09.1: + Edad; ACT-07.2: + 13 del agua; ACT-09.2: + 2; ACT-07.3: + 9 (listas cerradas y orden); ACT-12 - 08.1: + 8; ACT-16: + 2 (foto del alimento); ACT-23: + 3 (avisos); ACT-23.1: + 1 (tipo de aviso)
    {
        using var db = CrearContexto();
        // Las restricciones CHECK solo se guardan en el modelo de diseño (el de las migraciones)
        var modelo = db.GetService<IDesignTimeModel>().Model;
        var checks = modelo.GetEntityTypes().SelectMany(e => e.GetCheckConstraints()).Count();
        Assert.Equal(56, checks);
    }

    [Fact]
    public void Cuenta_registros_de_CSV_con_comillas_y_saltos_de_linea()
    {
        var csv = "Id,Nombre\n1,\"Arroz, cocido\"\n2,\"Texto\ncon salto\"\r\n3,Pan\n";
        Assert.Equal(3, CargadorCatalogo.ContarRegistros(csv));
    }
}
