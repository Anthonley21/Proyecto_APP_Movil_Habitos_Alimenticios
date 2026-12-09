using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-15 · Rotación del menú: lo elegido en los 7 días anteriores baja de puesto para variar el menú, sin relajar
/// las reglas de salud ni de alérgenos. Con el catálogo real.
/// </summary>
public class RotacionMenuTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 9);
    private static readonly CatalogoMotor Cat = CatalogoCsv.Real;

    private static PerfilPrueba Perfil(string inicio) => PerfilesPrueba.Todos.First(p => p.Nombre.StartsWith(inicio));

    private static AlternativasComida Menu(PerfilPrueba p, string comida, EleccionesRecientes? recientes = null)
    {
        var req = CalculadoraRequerimiento.Calcular(p.Datos);
        var c = req.Comidas.Single(x => x.Nombre == comida);
        return RankingCoseno.Ordenar(FiltroReglas.FiltrarComida(Cat, p.Filtro, c), c, p.Filtro, Cat, recientes: recientes);
    }

    private static ClaveOpcion Clave(Alternativa a) => new(a.Candidato.Tipo, a.Candidato.Id);

    private static EleccionesRecientes Elegidas(params (Alternativa A, int HaceDias)[] e) =>
        EleccionesRecientes.Desde(e.Select(x => (Clave(x.A), Hoy.AddDays(-x.HaceDias))), Hoy, 7);

    private static string Tipo(TipoCandidato t) => t switch
    {
        TipoCandidato.Plato => "plato",
        TipoCandidato.Combinacion => "combinacion",
        _ => "alimento",
    };

    private static void SinViolaciones(PerfilPrueba p, AlternativasComida comida)
    {
        foreach (var a in comida.Alternativas)
        {
            var c = a.Candidato;
            var o = new OpcionRevisada(comida.TipoComidaId, comida.Comida, comida.MetaKcal, Tipo(c.Tipo), c.Id, c.Nombre,
                c.Kcal, c.Componentes?.Select(x => x.Id).ToList() ?? []);
            Assert.Empty(VerificadorMenu.Violaciones(o, p.Filtro, Cat));
        }
    }

    // ------------------------------------------------------------------ ventana de 7 días

    [Fact]
    public void Solo_cuentan_los_7_dias_anteriores_y_la_vez_mas_reciente()
    {
        var a = new ClaveOpcion(TipoCandidato.Plato, 1);
        var b = new ClaveOpcion(TipoCandidato.Alimento, 2);
        var c = new ClaveOpcion(TipoCandidato.Combinacion, 30_004);
        var d = new ClaveOpcion(TipoCandidato.Alimento, 5);
        var r = EleccionesRecientes.Desde(
        [
            (a, Hoy.AddDays(-5)), (a, Hoy.AddDays(-2)),   // la más reciente: hace 2 días
            (b, Hoy),                                     // el mismo día: no rota (es la elegida de hoy)
            (c, Hoy.AddDays(-7)),                         // hace 7: todavía cuenta
            (d, Hoy.AddDays(-8)),                         // hace 8: ya no
        ], Hoy, 7);

        Assert.Equal(2, r.Cantidad);
        Candidato Cand(ClaveOpcion k) => new(k.Tipo, k.Id, "x", "OTR", 1, "1", 1, 1, 0, 0, 0, null, null, null, 0, false, []);
        Assert.Equal(2, r.HaceDias(Cand(a)));
        Assert.Null(r.HaceDias(Cand(b)));
        Assert.Equal(7, r.HaceDias(Cand(c)));
        Assert.Null(r.HaceDias(Cand(d)));
    }

    [Fact]
    public void El_parametro_de_dias_sale_del_json()
    {
        Assert.Equal(7, ParametrosFiltro.Predeterminados.RotacionDias);
    }

    // ------------------------------------------------------------------ ranking

    [Fact]
    public void Sin_elecciones_el_menu_es_el_mismo_de_ACT_11()
    {
        var p = Perfil("01");
        foreach (var comida in new[] { "desayuno", "almuerzo", "merienda", "cena" })
        {
            var antes = Menu(p, comida);
            var ahora = Menu(p, comida, EleccionesRecientes.Ninguna);
            Assert.Equal(antes.Alternativas.Select(Clave), ahora.Alternativas.Select(Clave));
            Assert.All(ahora.Alternativas, a => Assert.Null(a.ElegidaHaceDias));
        }
    }

    [Fact]
    public void Lo_elegido_ayer_sale_del_menu_si_hay_otras_opciones()
    {
        var p = Perfil("01");
        var antes = Menu(p, "almuerzo");
        var primera = antes.Alternativas[0];

        var ahora = Menu(p, "almuerzo", Elegidas((primera, 1)));

        Assert.DoesNotContain(Clave(primera), ahora.Alternativas.Select(Clave));
        Assert.InRange(ahora.Alternativas.Count, 3, 5);
        Assert.True(ahora.Suficiente);
        Assert.All(ahora.Alternativas, a => Assert.Null(a.ElegidaHaceDias));
        // la que era segunda sigue (al quedar libre el grupo de la elegida, puede entrar otra de ese grupo)
        Assert.Contains(Clave(antes.Alternativas[1]), ahora.Alternativas.Select(Clave));
        SinViolaciones(p, ahora);
    }

    [Fact]
    public void Si_no_alcanza_lo_elegido_vuelve_al_final_con_aviso_y_explicacion()
    {
        // Todas las candidatas menos 2 se marcan como elegidas: hay que completar las 3 con lo ya elegido
        var p = Perfil("05");   // diabetes + hipertensión, sin gluten ni lácteos: pocas opciones
        var req = CalculadoraRequerimiento.Calcular(p.Datos);
        var c = req.Comidas.Single(x => x.Nombre == "almuerzo");
        var filtrado = FiltroReglas.FiltrarComida(Cat, p.Filtro, c);
        var libres = filtrado.Candidatos.Take(2).Select(x => new ClaveOpcion(x.Tipo, x.Id)).ToHashSet();
        var elegidas = filtrado.Candidatos.Select(x => new ClaveOpcion(x.Tipo, x.Id)).Where(k => !libres.Contains(k))
            .Select((k, i) => (k, Hoy.AddDays(-(1 + i % 7))));
        var rec = EleccionesRecientes.Desde(elegidas, Hoy, 7);

        var ahora = RankingCoseno.Ordenar(filtrado, c, p.Filtro, Cat, recientes: rec);

        Assert.Equal(3, ahora.Alternativas.Count);
        Assert.True(ahora.Suficiente);
        Assert.All(ahora.Alternativas.Take(2), a => Assert.Null(a.ElegidaHaceDias));
        var repetida = ahora.Alternativas[2];
        Assert.NotNull(repetida.ElegidaHaceDias);
        Assert.Contains("elegiste en los últimos 7 días", ahora.Aviso);

        var e = Explicador.Explicar(repetida, ahora, p.Filtro, Cat);
        Assert.Contains(e.Puntos, x => x.StartsWith("La elegiste hace " + (repetida.ElegidaHaceDias == 1 ? "1 día" : $"{repetida.ElegidaHaceDias} días")));
        SinViolaciones(p, ahora);
    }

    [Fact]
    public void Para_completar_se_usa_primero_lo_elegido_hace_mas_tiempo()
    {
        var p = Perfil("01");
        var req = CalculadoraRequerimiento.Calcular(p.Datos);
        var c = req.Comidas.Single(x => x.Nombre == "cena");
        var filtrado = FiltroReglas.FiltrarComida(Cat, p.Filtro, c);
        var claves = filtrado.Candidatos.Select(x => new ClaveOpcion(x.Tipo, x.Id)).ToList();
        // todas elegidas: la primera hace 1 día, la segunda hace 6, el resto hace 3
        var rec = EleccionesRecientes.Desde(claves.Select((k, i) => (k, Hoy.AddDays(i switch { 0 => -1, 1 => -6, _ => -3 }))), Hoy, 7);

        var ahora = RankingCoseno.Ordenar(filtrado, c, p.Filtro, Cat, recientes: rec);

        Assert.Equal(3, ahora.Alternativas.Count);
        Assert.Contains(ahora.Alternativas, a => a.ElegidaHaceDias == 6);
        Assert.DoesNotContain(ahora.Alternativas, a => a.ElegidaHaceDias == 1);
        SinViolaciones(p, ahora);
    }

    /// <summary>
    /// Criterio de ACT-15: «el menú cambia según lo elegido en los días anteriores». Una persona elige siempre la
    /// primera opción del almuerzo durante 7 días seguidos: nunca le toca repetir y nunca se rompe una regla.
    /// </summary>
    [Theory]
    [InlineData("01")]
    [InlineData("05")]
    [InlineData("13")]
    [InlineData("16")]
    public void Una_semana_eligiendo_siempre_la_primera_no_repite(string perfil)
    {
        var p = Perfil(perfil);
        foreach (var comida in new[] { "desayuno", "almuerzo", "merienda", "cena" })
        {
            var historial = new List<(ClaveOpcion, DateOnly)>();
            var primeras = new List<ClaveOpcion>();
            for (int d = 0; d < 7; d++)
            {
                var dia = Hoy.AddDays(d);
                var req = CalculadoraRequerimiento.Calcular(p.Datos);
                var c = req.Comidas.Single(x => x.Nombre == comida);
                var menu = RankingCoseno.Ordenar(FiltroReglas.FiltrarComida(Cat, p.Filtro, c), c, p.Filtro, Cat,
                    recientes: EleccionesRecientes.Desde(historial, dia, 7));

                Assert.True(menu.Suficiente);
                SinViolaciones(p, menu);
                var primera = Clave(menu.Alternativas[0]);
                primeras.Add(primera);
                historial.Add((primera, dia));
            }
            Assert.Equal(7, primeras.Distinct().Count());
        }
    }
}
