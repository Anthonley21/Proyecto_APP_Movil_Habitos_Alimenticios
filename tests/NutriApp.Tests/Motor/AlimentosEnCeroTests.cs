using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-06.2 · Alimentos con energía, proteína, carbohidratos y grasa en 0. La validación de energía de ACT-04
/// (4P + 4C + 9G ± 15 %) no los detecta porque 0 = 0; estas pruebas sí.
/// </summary>
public class AlimentosEnCeroTests
{
    private static readonly List<Dictionary<string, string>> Filas =
        CatalogoCsv.Leer(Path.Combine(CatalogoCsv.BuscarCarpeta(), "Alimentos.csv"));

    private static double N(string s) => string.IsNullOrEmpty(s) ? 0 : double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    private static List<Dictionary<string, string>> EnCero() => Filas
        .Where(f => N(f["KcalPor100g"]) == 0 && N(f["ProteinaG"]) == 0 && N(f["CarbohidratosG"]) == 0 && N(f["GrasaG"]) == 0)
        .ToList();

    [Fact]
    public void Ningun_alimento_queda_en_cero_sin_revisar()
    {
        // Regla nueva: un alimento con los 4 valores en 0 debe estar revisado en ACT-06.2 (verificado o pendiente)
        var sinRevisar = EnCero().Where(f => !f["NotaLimpieza"].Contains("ACT-06.2:")).Select(f => f["Nombre"]).ToList();
        Assert.Empty(sinRevisar);
        Assert.Equal(24, EnCero().Count);   // 27 − 3 corregidos
    }

    [Theory]
    [InlineData(736, 360, 90)]    // Splenda Original: por sobre declara 0, por 100 g no
    [InlineData(935, 25, 5.8)]    // Powerade (Ecuador, con azúcar)
    [InlineData(936, 42, 10.5)]   // Inca Kola original
    public void Los_corregidos_tienen_la_energia_y_el_azucar_de_la_etiqueta(int id, double kcal, double azucares)
    {
        var a = CatalogoCsv.Real.Alimento(id)!;
        Assert.Equal(kcal, a.KcalPor100);
        Assert.Equal(azucares, a.AzucaresPor100);
        Assert.Equal(azucares, a.CarbohidratosPor100);
        // La energía cuadra con 4P + 4C + 9G (la validación de ACT-04)
        Assert.InRange(4 * a.ProteinaPor100 + 4 * a.CarbohidratosPor100 + 9 * a.GrasaPor100, kcal * 0.85, kcal * 1.15);
    }

    [Fact]
    public void Los_que_no_se_pudieron_confirmar_quedan_sin_dato_de_azucar_y_para_revision()
    {
        var pendientes = EnCero().Where(f => f["Revisar"] == "true").ToList();
        Assert.Equal(8, pendientes.Count);
        Assert.All(pendientes, f =>
        {
            Assert.Equal("", f["AzucaresG"]);
            Assert.Equal("sin dato", f["CalidadAzucar"]);
        });
    }

    [Fact]
    public void Con_diabetes_la_inca_kola_avisa_por_el_azucar_y_un_pendiente_por_no_tener_dato()
    {
        var cat = CatalogoCsv.Real;
        var diabetes = new PerfilFiltro(true, false, new HashSet<int>());

        var inca = Advertencias.Para(cat.Alimento(936)!, diabetes, cat);
        Assert.Contains(inca, a => a.Codigo == FiltroReglas.DiabetesAzucar);   // 10,5 g ≥ 7,5 g por 100 ml

        var tropical = Advertencias.Para(cat.Alimento(924)!, diabetes, cat);
        Assert.Contains(tropical, a => a.Codigo == FiltroReglas.DiabetesAzucar + "_sin_dato");
    }

    [Fact]
    public void Lo_que_sigue_en_cero_el_motor_no_lo_recomienda_pero_se_puede_registrar()
    {
        var cat = CatalogoCsv.Real;
        var coca = cat.Alimento(907)!;   // Coca-Cola Zero: 0 kcal verificado
        Assert.Equal(FiltroReglas.Catalogo, FiltroReglas.ReglaQueFalla(coca, new PerfilFiltro(false, false, new HashSet<int>()), 3, ParametrosFiltro.Predeterminados));
        Assert.Equal(0, CalculoConsumo.DeAlimento(coca, 300).Kcal);
    }
}
