using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-12 - 08.1 · Predicción del peso y calibración del gasto con el peso real. Perfil del plan: mujer, 30 años,
/// 160 cm, actividad ligera (1,375), objetivo bajar. Con 70 kg: TMB 1389, gasto 1910, meta 1410.
/// Calendario de la prueba (~1 mes): día 0 primer peso; la primera semana no cuenta; ajustes los días 14, 21 y 28.
/// </summary>
public class CalibracionTests
{
    private static readonly DateOnly Inicio = new(2026, 11, 1);
    private static DateOnly Dia(int n) => Inicio.AddDays(n);

    private static DatosRequerimiento Perfil(double peso, double factor = 1) =>
        new("F", 30, peso, 160, 1.375, "bajar", factor);

    private static List<PesoDia> Pesos(params (int Dia, double Kg)[] p) => p.Select(x => new PesoDia(Dia(x.Dia), x.Kg)).ToList();

    /// <summary>Días [desde, hasta) con las 4 comidas y <paramref name="kcal"/>; los de <paramref name="incompletos"/> sin la cena.</summary>
    private static Dictionary<DateOnly, ComidasDia> Comidas(int desde, int hasta, double kcal, params int[] incompletos) =>
        Enumerable.Range(desde, hasta - desde).ToDictionary(d => Dia(d), d => new ComidasDia(Dia(d), kcal, !incompletos.Contains(d)));

    // ---------- Factor en el cálculo de la ACT-08 ----------

    [Fact]
    public void Sin_calibracion_el_requerimiento_no_cambia()
    {
        var r = CalculadoraRequerimiento.Calcular(Perfil(70));
        Assert.Equal(1910, r.GastoTotalKcal);
        Assert.Equal(1410, r.KcalDia);
        Assert.Equal(1, r.FactorCalibracion);
    }

    [Fact]
    public void El_factor_corrige_el_gasto_y_el_minimo_sigue_mandando()
    {
        // 1389 × 1,375 × 0,95 = 1814,4 → meta 1314
        var r = CalculadoraRequerimiento.Calcular(Perfil(70, 0.95));
        Assert.Equal(1814, r.GastoTotalKcal);
        Assert.Equal(1314, r.KcalDia);
        Assert.Equal(0.95, r.FactorCalibracion);

        // 1389 × 1,2 × 0,85 = 1416,8 − 500 = 917 → mínimo de 1200 para mujeres
        var minimo = CalculadoraRequerimiento.Calcular(new DatosRequerimiento("F", 30, 70, 160, 1.2, "bajar", 0.85));
        Assert.True(minimo.SeAplicoMinimo);
        Assert.Equal(1200, minimo.KcalDia);
    }

    [Theory]
    [InlineData(0.4)]
    [InlineData(1.6)]
    public void Un_factor_absurdo_se_rechaza(double factor) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CalculadoraRequerimiento.Calcular(Perfil(70, factor)));

    // ---------- Calendario ----------

    [Fact]
    public void Los_ajustes_son_los_dias_14_21_y_28()
    {
        Assert.Null(Calibracion.UltimoPuntoDeAjuste(Inicio, Dia(13)));
        Assert.Equal(Dia(14), Calibracion.UltimoPuntoDeAjuste(Inicio, Dia(14)));
        Assert.Equal(Dia(14), Calibracion.UltimoPuntoDeAjuste(Inicio, Dia(20)));
        Assert.Equal(Dia(21), Calibracion.UltimoPuntoDeAjuste(Inicio, Dia(21)));
        Assert.Equal(Dia(28), Calibracion.UltimoPuntoDeAjuste(Inicio, Dia(30)));
    }

    [Fact]
    public void Toca_evaluar_una_sola_vez_por_semana()
    {
        Assert.False(Calibracion.TocaEvaluar(Inicio, Dia(7), null));            // la primera semana no cuenta
        Assert.True(Calibracion.TocaEvaluar(Inicio, Dia(14), null));
        Assert.True(Calibracion.TocaEvaluar(Inicio, Dia(16), null));            // se pesó 2 días después: igual toca
        Assert.False(Calibracion.TocaEvaluar(Inicio, Dia(17), Dia(16)));        // ya se evaluó esta semana
        Assert.True(Calibracion.TocaEvaluar(Inicio, Dia(21), Dia(16)));

        Assert.Equal(Dia(14), Calibracion.SiguienteAjuste(Inicio, Dia(3), null));
        Assert.Equal(Dia(16), Calibracion.SiguienteAjuste(Inicio, Dia(16), null));   // hoy, con el siguiente peso
        Assert.Equal(Dia(21), Calibracion.SiguienteAjuste(Inicio, Dia(17), Dia(16)));
    }

    [Fact]
    public void La_tendencia_es_la_pendiente_de_minimos_cuadrados()
    {
        Assert.Null(Calibracion.Tendencia(Pesos((0, 70))));
        Assert.Equal(-0.1, Calibracion.Tendencia(Pesos((0, 70), (10, 69)))!.Value, 6);
        // Un pesaje alto suelto (día 2) no domina: -0,05 kg/día
        Assert.Equal(-0.05, Calibracion.Tendencia(Pesos((0, 70), (2, 70.1), (4, 69.7), (6, 69.8)))!.Value, 6);
    }

    // ---------- Evaluación ----------

    [Fact]
    public void Si_baja_menos_de_lo_esperado_se_baja_la_meta_como_maximo_5_por_ciento()
    {
        // Día 7 a 14: comió 1450 kcal (registró todo), se esperaba ~−0,4 kg y bajó ~−0,1 kg
        var r = Calibracion.Evaluar(Perfil(68.9), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (10, 68.95), (14, 68.9)),
            Comidas(0, 14, 1450));

        Assert.Equal(MotivoCalibracion.Ajustado, r.Motivo);
        Assert.Equal(Dia(7), r.Desde);                       // la primera semana se descarta (agua y glucógeno)
        Assert.Equal(3, r.PesosUsados);
        Assert.Equal(1, r.Adherencia);
        Assert.Equal(1450, r.KcalConsumidasPromedio);
        Assert.Equal(-0.1, r.CambioRealKg!.Value, 1);
        Assert.Equal(-0.4, r.CambioPredichoKg!.Value, 1);
        Assert.Equal(r.CambioPredichoKg, r.CambioPredichoSinCalibrarKg);   // aún no había calibración
        Assert.True(r.GastoRealKcal < r.GastoEstimadoKcal);
        Assert.Equal(1, r.FactorAnterior);
        Assert.Equal(0.95, r.Factor);                        // el gasto real daría ~0,82: se limita a −5 %
        Assert.True(r.KcalDespues < r.KcalAntes);
        Assert.True(r.SeGuarda);
        Assert.Contains($"de {r.KcalAntes} a {r.KcalDespues} kcal", r.Explicacion);
        Assert.Contains("del 08/11 al 15/11", r.Explicacion);
    }

    [Fact]
    public void Ajustes_seguidos_no_pasan_de_0_85_y_luego_se_avisa()
    {
        // Día 7 a 21 (14 días): registró 1300 kcal diarias y el peso no se movió
        var pesos = Pesos((0, 70), (7, 69.0), (10, 69.0), (14, 69.0), (17, 69.0), (21, 69.0));
        var comidas = Comidas(0, 21, 1300);
        Assert.Equal(0.90, Calibracion.Evaluar(Perfil(69, 0.95), Inicio, Dia(21), pesos, comidas).Factor);
        // Desde 0,86 el paso llevaría a 0,81: se queda en 0,85 y se dice que llegó al límite
        var enMinimo = Calibracion.Evaluar(Perfil(69, 0.86), Inicio, Dia(21), pesos, comidas);
        Assert.Equal(MotivoCalibracion.Ajustado, enMinimo.Motivo);
        Assert.Equal(0.85, enMinimo.Factor);
        Assert.Contains("límite del ajuste (85 %", enMinimo.Explicacion);

        var tope = Calibracion.Evaluar(Perfil(69, 0.85), Inicio, Dia(21), pesos, comidas);
        Assert.Equal(MotivoCalibracion.EnLimite, tope.Motivo);
        Assert.Equal(0.85, tope.Factor);
        Assert.Equal(tope.KcalAntes, tope.KcalDespues);
        Assert.Contains("nutricionista", tope.Explicacion);
    }

    [Fact]
    public void Con_un_factor_mas_cercano_a_la_realidad_la_diferencia_entra_en_la_zona_sin_cambio()
    {
        // Mismos datos que el primer ajuste, pero ya con 0,95: se esperaba −0,32 kg y bajó −0,1 (diferencia < 0,3)
        var r = Calibracion.Evaluar(Perfil(68.9, 0.95), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (10, 68.95), (14, 68.9)),
            Comidas(0, 14, 1450));
        Assert.Equal(MotivoCalibracion.SinCambio, r.Motivo);
        Assert.Equal(0.95, r.Factor);
    }

    [Fact]
    public void Si_va_segun_lo_previsto_no_se_cambia_nada()
    {
        // Comió 1450 y bajó ~0,4 kg en la semana, lo mismo que se esperaba
        var r = Calibracion.Evaluar(Perfil(68.6), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (10, 68.83), (14, 68.6)),
            Comidas(0, 14, 1450));
        Assert.Equal(MotivoCalibracion.SinCambio, r.Motivo);
        Assert.Equal(1, r.Factor);
        Assert.Equal(r.KcalAntes, r.KcalDespues);
        Assert.StartsWith("Vas según lo previsto", r.Explicacion);
    }

    [Fact]
    public void Si_no_registra_sus_comidas_no_se_toca_la_meta()
    {
        // 5 de 7 días completos = 71 % (se necesita 80 %)
        var r = Calibracion.Evaluar(Perfil(68.9), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (10, 68.95), (14, 68.9)),
            Comidas(0, 14, 1450, 9, 12));
        Assert.Equal(MotivoCalibracion.PocaAdherencia, r.Motivo);
        Assert.Equal(0.714, r.Adherencia);
        Assert.Equal(1, r.Factor);
        Assert.Null(r.GastoRealKcal);
        Assert.NotNull(r.CambioRealKg);       // igual se guarda lo que pasó, para la evaluación
        Assert.Contains("71 %", r.Explicacion);
        Assert.Contains("80 %", r.Explicacion);
    }

    [Fact]
    public void Con_menos_de_3_pesos_se_espera_al_siguiente_y_no_se_guarda()
    {
        var r = Calibracion.Evaluar(Perfil(68.9), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (14, 68.9)),
            Comidas(0, 14, 1450));
        Assert.Equal(MotivoCalibracion.PocosPesos, r.Motivo);
        Assert.False(r.SeGuarda);
        Assert.Equal(1, r.Factor);
        Assert.Contains("tienes 2", r.Explicacion);
    }

    [Fact]
    public void Si_baja_demasiado_rapido_se_suben_las_calorias_aunque_no_registre()
    {
        // −0,8 kg en 7 días… y luego más: ~−1,6 kg por semana
        var r = Calibracion.Evaluar(Perfil(67.4), Inicio, Dia(14), Pesos((0, 70), (7, 69.0), (10, 68.2), (14, 67.4)),
            new Dictionary<DateOnly, ComidasDia>());
        Assert.Equal(MotivoCalibracion.BajadaRapida, r.Motivo);
        Assert.Equal(1.05, r.Factor);
        Assert.True(r.KcalDespues > r.KcalAntes);
        Assert.Contains("más de lo recomendado (1 kg)", r.Explicacion);
    }

    [Fact]
    public void La_ventana_es_de_14_dias_desde_el_dia_21()
    {
        var pesos = Pesos((0, 70), (7, 69), (10, 68.9), (14, 68.8), (17, 68.7), (21, 68.6), (24, 68.5), (28, 68.4));
        var comidas = Comidas(0, 28, 1450);
        Assert.Equal(Dia(7), Calibracion.Evaluar(Perfil(68.6), Inicio, Dia(21), pesos, comidas).Desde);
        var r28 = Calibracion.Evaluar(Perfil(68.4), Inicio, Dia(28), pesos, comidas);
        Assert.Equal(Dia(14), r28.Desde);
        Assert.Equal(5, r28.PesosUsados);
    }

    [Fact]
    public void Con_factor_vigente_se_guardan_las_dos_predicciones()
    {
        var r = Calibracion.Evaluar(Perfil(68.9, 0.95), Inicio, Dia(21),
            Pesos((0, 70), (7, 69.0), (10, 68.95), (14, 68.9), (17, 68.85), (21, 68.8)), Comidas(0, 21, 1450));
        // La calibrada predice menos bajada que la fórmula original → menos error frente al peso real
        Assert.True(r.CambioPredichoKg > r.CambioPredichoSinCalibrarKg);
        Assert.True(Math.Abs(r.CambioRealKg!.Value - r.CambioPredichoKg!.Value)
                    < Math.Abs(r.CambioRealKg.Value - r.CambioPredichoSinCalibrarKg!.Value));
    }

    // ---------- Serie para el gráfico ----------

    [Fact]
    public void La_serie_empieza_en_el_primer_peso_y_muestra_los_reales()
    {
        var pesos = Pesos((0, 70), (7, 69.2));
        var serie = Calibracion.Serie(Perfil(69.2), Dia(10), pesos, [], new Dictionary<DateOnly, ComidasDia>());
        Assert.Equal(11, serie.Count);
        Assert.Equal(70, serie[0].PredichoSinCalibrarKg);
        Assert.Equal(70, serie[0].PesoRealKg);
        Assert.Null(serie[1].PesoRealKg);
        Assert.Equal(69.2, serie[7].PesoRealKg);
        // Comiendo su meta (déficit de 500 kcal), baja ~0,065 kg por día; sin factores, las dos series coinciden
        Assert.Equal(70 - 500.0 * 10 / 7700, serie[10].PredichoSinCalibrarKg, 1);
        Assert.All(serie, x => Assert.Equal(x.PredichoSinCalibrarKg, x.PredichoCalibradoKg));
    }

    [Fact]
    public void Desde_la_calibracion_la_serie_calibrada_se_separa()
    {
        var pesos = Pesos((0, 70), (7, 69.0), (10, 68.95), (14, 68.9));
        var serie = Calibracion.Serie(Perfil(68.9, 0.95), Dia(28), pesos, [new FactorVigente(Dia(14), 0.95)],
            Comidas(0, 28, 1450));
        Assert.Equal(serie[14].PredichoSinCalibrarKg, serie[14].PredichoCalibradoKg);
        Assert.Equal(0.95, serie[14].Factor);
        Assert.Equal(1, serie[13].Factor);
        Assert.True(serie[28].PredichoCalibradoKg > serie[28].PredichoSinCalibrarKg);
    }

    [Fact]
    public void Los_parametros_salen_de_parametros_motor()
    {
        var p = ParametrosCalibracion.Predeterminados;
        Assert.Equal(7700, p.KcalPorKg);
        Assert.Equal((7, 14, 7, 14), (p.DiasExcluidosInicio, p.PrimerAjusteDia, p.CadaDias, p.VentanaDias));
        Assert.Equal((3, 0.8, 0.3), (p.MinPesosVentana, p.AdherenciaMin, p.ZonaSinCambioKg));
        Assert.Equal((0.05, 0.85, 1.15, 1.0), (p.PasoMax, p.FactorMin, p.FactorMax, p.BajadaMaxKgSemana));
    }
}
