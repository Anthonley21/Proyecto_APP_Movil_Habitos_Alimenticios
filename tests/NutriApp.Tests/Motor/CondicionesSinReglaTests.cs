using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-09.2 · Condiciones de salud sin regla (hipoglucemia, hipotensión): se registran y generan avisos, pero no
/// cambian el menú.
/// </summary>
public class CondicionesSinReglaTests
{
    private static readonly CondicionPerfil Hipoglucemia = new("hipoglucemia", "Hipoglucemia", null);
    private static readonly CondicionPerfil Hipotension = new("hipotension", "Hipotensión", null);

    [Fact]
    public void Los_parametros_se_leen_del_json()
    {
        var p = ParametrosCondiciones.Predeterminados;
        Assert.Equal(300, p.IndicacionMaxCaracteres);
        Assert.Contains("hipoglucemia", p.Condiciones.Keys);
        Assert.Contains("hipotension", p.Condiciones.Keys);
        Assert.Contains("{indicacion}", p.TextoIndicacion);
    }

    [Fact]
    public void Hipotension_con_hipertension_es_una_contradiccion()
    {
        Assert.NotNull(CondicionesSinRegla.Incompatibilidad(true, ["hipotension"]));
        Assert.Null(CondicionesSinRegla.Incompatibilidad(false, ["hipotension"]));
        Assert.Null(CondicionesSinRegla.Incompatibilidad(true, ["hipoglucemia"]));   // puede convivir con hipertensión
        Assert.Null(CondicionesSinRegla.Incompatibilidad(true, []));
    }

    [Fact]
    public void Sin_condiciones_no_hay_avisos()
    {
        Assert.Empty(CondicionesSinRegla.AvisosMenu([]));
        Assert.Empty(CondicionesSinRegla.AvisosProgreso([], ["desayuno", "cena"]));
    }

    [Fact]
    public void El_menu_avisa_que_no_se_adapta_y_muestra_la_indicacion_del_medico()
    {
        var avisos = CondicionesSinRegla.AvisosMenu([Hipotension with { IndicacionMedica = "  Tomar  más líquidos " }]);
        Assert.Equal(["hipotension", "hipotension_indicacion"], avisos.Select(a => a.Codigo));
        Assert.Contains("no adapta el menú", avisos[0].Texto);
        Assert.Equal("Tu médico indicó: «Tomar más líquidos»", avisos[1].Texto);
    }

    [Fact]
    public void Sin_indicacion_no_sale_el_aviso_del_medico()
    {
        var avisos = CondicionesSinRegla.AvisosMenu([Hipoglucemia with { IndicacionMedica = "   " }]);
        Assert.Single(avisos);
        Assert.Contains("no saltarte", avisos[0].Texto);
    }

    [Fact]
    public void Una_condicion_nueva_del_catalogo_usa_el_texto_generico()
    {
        var avisos = CondicionesSinRegla.AvisosMenu([new CondicionPerfil("anemia", "Anemia", null)]);
        Assert.Equal("Registraste anemia. NutriApp no adapta el menú por esta condición: sigue la indicación de tu médico.",
            avisos.Single().Texto);
    }

    [Fact]
    public void Con_hipoglucemia_el_progreso_recuerda_las_comidas_sin_registro()
    {
        var avisos = CondicionesSinRegla.AvisosProgreso([Hipoglucemia, Hipotension], ["merienda", "cena"]);
        var aviso = Assert.Single(avisos);   // la hipotensión no tiene aviso en el progreso
        Assert.Equal("hipoglucemia_comidas", aviso.Codigo);
        Assert.EndsWith("Aún no registras: merienda y cena.", aviso.Texto);
    }

    [Fact]
    public void Con_todas_las_comidas_registradas_no_hay_aviso_de_progreso()
    {
        Assert.Empty(CondicionesSinRegla.AvisosProgreso([Hipoglucemia], []));
    }

    [Theory]
    [InlineData(new string[0], "")]
    [InlineData(new[] { "cena" }, "cena")]
    [InlineData(new[] { "desayuno", "cena" }, "desayuno y cena")]
    [InlineData(new[] { "desayuno", "merienda", "cena" }, "desayuno, merienda y cena")]
    public void Unir_lista_en_espanol(string[] partes, string esperado)
    {
        Assert.Equal(esperado, CondicionesSinRegla.Unir(partes));
    }

    [Fact]
    public void Las_condiciones_no_cambian_las_reglas_del_motor()
    {
        // El filtro solo conoce diabetes, hipertensión y alérgenos: no hay regla para estas condiciones
        Assert.DoesNotContain(FiltroReglas.OrdenReglas, r => r.Contains("hipoglucemia") || r.Contains("hipotension"));
    }
}
