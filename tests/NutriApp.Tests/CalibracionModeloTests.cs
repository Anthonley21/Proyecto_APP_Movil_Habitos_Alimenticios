using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Tests;

/// <summary>
/// ACT-12 - 08.1 · El modelo de la base para el agua (horas de las comidas) y la calibración. No necesita base de
/// datos: revisa el modelo de EF Core (el mismo que genera la migración). Las restricciones se prueban de verdad en
/// PostgreSQL con datos/bd/pruebas/act08_1_agua_peso_calibracion.sql (en una rama de Neon).
/// </summary>
public class CalibracionModeloTests
{
    private static IModel Modelo()
    {
        var db = new NutriAppDbContext(new DbContextOptionsBuilder<NutriAppDbContext>()
            .UseNpgsql("Host=localhost;Database=solo_modelo").Options);
        return db.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Tabla<T>() => Modelo().FindEntityType(typeof(T))!;

    private static List<string> Checks<T>() => Tabla<T>().GetCheckConstraints().Select(c => c.Name!).ToList();

    [Fact]
    public void La_tabla_de_calibraciones_tiene_sus_restricciones()
    {
        var t = Tabla<CalibracionEnergia>();
        Assert.Equal("CalibracionesEnergia", t.GetTableName());
        var checks = Checks<CalibracionEnergia>();
        foreach (var c in new[] { "Motivo", "Factor", "Adherencia", "Ventana", "PesosUsados", "CambioFactor" })
            Assert.Contains("CK_CalibracionesEnergia_" + c, checks);
        // Una evaluación por perfil y día
        Assert.Contains(t.GetIndexes(), i => i.IsUnique && string.Join(",", i.Properties.Select(p => p.Name)) == "PerfilId,Fecha");
    }

    [Fact]
    public void Borrar_el_perfil_borra_sus_calibraciones()
    {
        var fk = Tabla<CalibracionEnergia>().GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(PerfilUsuario));
        Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
    }

    [Fact]
    public void Los_numeros_tienen_la_precision_de_la_base()
    {
        var t = Tabla<CalibracionEnergia>();
        Assert.Equal("numeric(4,3)", t.FindProperty(nameof(CalibracionEnergia.Factor))!.GetColumnType());
        Assert.Equal("numeric(4,3)", t.FindProperty(nameof(CalibracionEnergia.Adherencia))!.GetColumnType());
        Assert.Equal("numeric(5,2)", t.FindProperty(nameof(CalibracionEnergia.CambioRealKg))!.GetColumnType());
        Assert.Equal(400, t.FindProperty(nameof(CalibracionEnergia.Explicacion))!.GetMaxLength());
    }

    [Fact]
    public void El_factor_del_perfil_empieza_en_1_y_tiene_tope()
    {
        var p = Tabla<PerfilUsuario>().FindProperty(nameof(PerfilUsuario.FactorCalibracion))!;
        Assert.Equal("numeric(4,3)", p.GetColumnType());
        Assert.Equal(1m, p.GetDefaultValue());   // los perfiles que ya existían quedan sin ajuste
        Assert.Contains("CK_PerfilesUsuario_FactorCalibracion", Checks<PerfilUsuario>());
    }

    [Fact]
    public void Las_horas_de_las_comidas_tienen_valor_inicial_y_van_en_orden()
    {
        var t = Tabla<RecordatorioAgua>();
        Assert.Equal(new TimeOnly(7, 0), t.FindProperty(nameof(RecordatorioAgua.HoraDesayuno))!.GetDefaultValue());
        Assert.Equal(new TimeOnly(12, 30), t.FindProperty(nameof(RecordatorioAgua.HoraAlmuerzo))!.GetDefaultValue());
        Assert.Equal(new TimeOnly(19, 0), t.FindProperty(nameof(RecordatorioAgua.HoraCena))!.GetDefaultValue());
        Assert.Contains("CK_RecordatoriosAgua_HorasComida", Checks<RecordatorioAgua>());
    }
}
