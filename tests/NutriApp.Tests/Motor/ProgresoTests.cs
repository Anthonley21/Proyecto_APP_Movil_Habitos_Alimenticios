using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-12 · Cálculo de lo consumido y del progreso frente a la meta.</summary>
public class ProgresoTests
{
    private static Requerimiento Plan() => CalculadoraRequerimiento.Calcular(PerfilesPrueba.Todos[0].Datos);   // 1410 kcal

    private static Consumo C(int comida, double kcal, double? sodio = 100) =>
        new(comida, new Nutrientes(kcal, kcal * 0.2 / 4, kcal * 0.5 / 4, kcal * 0.3 / 9, 5, sodio));

    // ------------------------------------------------------------------ consumo

    [Fact]
    public void Una_taza_de_arroz_aporta_lo_de_158_g()
    {
        var arroz = CatalogoCsv.Real.Alimento(1)!;   // 125,96 kcal por 100 g; 1 taza = 158 g
        var n = CalculoConsumo.DeAlimento(arroz, 158);
        Assert.Equal(199.0, n.Kcal);
        Assert.Equal(4.3, n.ProteinaG);
        Assert.Equal(44.5, n.CarbohidratosG);
        Assert.Equal(604, n.SodioMg);
    }

    [Fact]
    public void Un_plato_es_proporcional_a_su_porcion()
    {
        var sancocho = CatalogoCsv.Real.Plato(1)!;   // 343 g, 458,2 kcal
        Assert.Equal(458.2, CalculoConsumo.DePlato(sancocho, 343)!.Kcal);
        Assert.Equal(229.1, CalculoConsumo.DePlato(sancocho, 171.5)!.Kcal);
    }

    [Theory]
    [InlineData(158, "1 taza")]
    [InlineData(237, "1½ × 1 taza")]
    [InlineData(79, "½ × 1 taza")]
    [InlineData(100, "100 g")]
    public void Cantidad_en_palabras_de_un_alimento(double gramos, string texto) =>
        Assert.Equal(texto, CalculoConsumo.Cantidad(TipoCandidato.Alimento, gramos, "1 taza", 158, "g"));

    [Theory]
    [InlineData(343, "1 porción (343 g)")]
    [InlineData(514.5, "1½ porciones (515 g)")]
    [InlineData(200, "200 g")]
    public void Cantidad_en_palabras_de_un_plato(double gramos, string texto) =>
        Assert.Equal(texto, CalculoConsumo.Cantidad(TipoCandidato.Plato, gramos, "1 porción", 343, "g"));

    // ------------------------------------------------------------------ estado frente a la meta

    [Theory]
    [InlineData(0, false, EstadoMeta.SinRegistros)]
    [InlineData(899, true, EstadoMeta.PorDebajo)]
    [InlineData(900, true, EstadoMeta.Dentro)]     // −10 %
    [InlineData(1100, true, EstadoMeta.Dentro)]    // +10 %
    [InlineData(1101, true, EstadoMeta.PorEncima)]
    public void Estado_con_margen_de_10_por_ciento(double consumido, bool hay, string estado) =>
        Assert.Equal(estado, EstadoMeta.De(consumido, 1000, 0.10, hay));

    // ------------------------------------------------------------------ día

    [Fact]
    public void Dia_suma_lo_registrado_y_compara_cada_comida()
    {
        var req = Plan();
        var consumos = new[] { C(1, 350), C(2, 300), C(2, 200), C(3, 50, sodio: null) };
        var d = CalculadoraProgreso.Dia(new DateOnly(2026, 12, 1), req, consumos);

        Assert.Equal(1410, d.KcalObjetivo);
        Assert.Equal(900, d.KcalConsumidas);
        Assert.Equal(63.8, d.Porcentaje);
        Assert.Equal(510, d.KcalRestantes);
        Assert.Equal(EstadoMeta.PorDebajo, d.Estado);
        Assert.Equal(300, d.SodioMg);
        Assert.False(d.SodioCompleto);     // la merienda no tenía dato de sodio
        Assert.Equal(2000, d.SodioMaxMg);
        Assert.Equal(20, d.AzucaresG);

        Assert.Equal(new[] { "desayuno", "almuerzo", "merienda", "cena" }, d.Comidas.Select(c => c.Comida));
        Assert.Equal(EstadoMeta.Dentro, d.Comidas[0].Estado);       // 350 de 352,5
        Assert.Equal(2, d.Comidas[1].Registros);
        Assert.Equal(500, d.Comidas[1].KcalConsumidas);
        Assert.Equal(EstadoMeta.Dentro, d.Comidas[1].Estado);       // 500 de 493,5
        Assert.Equal(EstadoMeta.PorDebajo, d.Comidas[2].Estado);    // 50 de 141
        Assert.Equal(EstadoMeta.SinRegistros, d.Comidas[3].Estado);
    }

    [Fact]
    public void Un_dia_sin_registros_no_cuenta_como_por_debajo()
    {
        var d = CalculadoraProgreso.Dia(new DateOnly(2026, 12, 1), Plan(), []);
        Assert.Equal(EstadoMeta.SinRegistros, d.Estado);
        Assert.Equal(1410, d.KcalRestantes);
        Assert.True(d.SodioCompleto);
    }

    // ------------------------------------------------------------------ periodo

    [Fact]
    public void Periodo_cuenta_el_cumplimiento_solo_en_dias_con_registros()
    {
        var desde = new DateOnly(2026, 11, 24);
        var hasta = new DateOnly(2026, 11, 30);
        var kcal = new Dictionary<DateOnly, double>
        {
            [new DateOnly(2026, 11, 25)] = 1400,   // dentro
            [new DateOnly(2026, 11, 27)] = 1500,   // dentro (+6 %)
            [new DateOnly(2026, 11, 29)] = 900,    // por debajo
        };
        var p = CalculadoraProgreso.Periodo(desde, hasta, 1410, kcal);

        Assert.Equal(7, p.Dias.Count);
        Assert.Equal(3, p.DiasConRegistros);
        Assert.Equal(2, p.DiasDentroMeta);
        Assert.Equal(66.7, p.PorcentajeCumplimiento);
        Assert.Equal(1266.7, p.PromedioKcal);
        Assert.Equal(EstadoMeta.SinRegistros, p.Dias[0].Estado);
        Assert.Equal(EstadoMeta.PorDebajo, p.Dias[5].Estado);
    }

    [Fact]
    public void Periodo_sin_registros_no_tiene_porcentaje()
    {
        var p = CalculadoraProgreso.Periodo(new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30), 1410, new Dictionary<DateOnly, double>());
        Assert.Null(p.PorcentajeCumplimiento);
        Assert.Null(p.PromedioKcal);
        Assert.Single(p.Dias);
    }
}
