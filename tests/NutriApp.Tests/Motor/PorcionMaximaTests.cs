using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-18 · Issue #21 (E2E-21): «Judías verdes con tomate» salía como 1½ porciones = 966 g en un almuerzo. Una porción
/// ajustada de un plato o de un alimento no pasa del tope de gramos por comida (parametros_motor.json,
/// "maximo_gramos_por_comida": 700).
/// </summary>
public class PorcionMaximaTests
{
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    [Theory]
    [MemberData(nameof(Perfiles))]
    public void Ninguna_alternativa_de_plato_o_alimento_pasa_de_700_g(string perfil)
    {
        var p = PerfilesPrueba.Todos.Single(x => x.Nombre == perfil);
        var max = ParametrosFiltro.Predeterminados.MaximoGramosPorComida;
        var menu = RankingCoseno.Recomendar(CatalogoCsv.Real, p.Filtro, CalculadoraRequerimiento.Calcular(p.Datos));
        var grandes = menu.SelectMany(c => c.Alternativas.Select(a => (c.Comida, a.Candidato)))
            .Where(x => x.Candidato.Tipo != TipoCandidato.Combinacion && x.Candidato.Gramos > max)
            .Select(x => $"{x.Comida}: {x.Candidato.Nombre} {x.Candidato.Gramos} g")
            .ToList();
        Assert.True(grandes.Count == 0, string.Join("\n", grandes));
    }

    [Fact]
    public void Las_judias_verdes_del_issue_21_ya_no_salen_con_966_g()
    {
        // P5 de ACT-17: mujer, 35 años, 165 cm, 90 kg, sedentaria, bajar; sin gluten, lácteos ni huevo
        var datos = new DatosRequerimiento("F", 35, 90, 165, 1.2, "bajar");
        var filtro = new PerfilFiltro(false, false, new HashSet<int> { 1, 2, 3 });
        var menu = RankingCoseno.Recomendar(CatalogoCsv.Real, filtro, CalculadoraRequerimiento.Calcular(datos));
        var almuerzo = menu.Single(c => c.Comida == "almuerzo");
        Assert.InRange(almuerzo.Alternativas.Count, 3, 5);
        Assert.All(almuerzo.Alternativas, a => Assert.True(a.Candidato.Gramos <= 700, $"{a.Candidato.Nombre}: {a.Candidato.Gramos} g"));
    }

    [Fact]
    public void El_tope_se_lee_de_los_parametros()
    {
        Assert.Equal(700, ParametrosFiltro.Predeterminados.MaximoGramosPorComida);
    }
}
