using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-11 · El ranking con el catálogo real y los 20 perfiles de prueba.</summary>
public class RankingCatalogoRealTests
{
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    [Theory]
    [MemberData(nameof(Perfiles))]
    public void Cada_comida_tiene_de_3_a_5_alternativas_bien_elegidas(string nombrePerfil)
    {
        var perfil = PerfilesPrueba.Todos.Single(p => p.Nombre == nombrePerfil);
        var req = CalculadoraRequerimiento.Calcular(perfil.Datos);
        var cat = CatalogoCsv.Real;

        foreach (var comida in req.Comidas)
        {
            var filtrado = FiltroReglas.FiltrarComida(cat, perfil.Filtro, comida);
            var r = RankingCoseno.Ordenar(filtrado, comida, perfil.Filtro, cat);

            Assert.InRange(r.Alternativas.Count, 3, 5);
            Assert.True(r.Suficiente, comida.Nombre);

            // Todas salen de los candidatos del filtro: cumplen las reglas de salud y alérgenos (ACT-10)
            Assert.All(r.Alternativas, a => Assert.Contains(filtrado.Candidatos, c => c.Tipo == a.Candidato.Tipo && c.Id == a.Candidato.Id));

            // Posiciones 1..n y puntaje de mayor a menor
            Assert.Equal(Enumerable.Range(1, r.Alternativas.Count), r.Alternativas.Select(a => a.Posicion));
            Assert.Equal(r.Alternativas.Select(a => a.Puntaje).OrderByDescending(x => x), r.Alternativas.Select(a => a.Puntaje));

            // Sin repetir grupo, salvo las marcadas; parecidas (≥ 0,85), salvo las marcadas
            var noRepetidas = r.Alternativas.Where(a => !a.GrupoRepetido).Select(a => a.Grupo).ToList();
            Assert.Equal(noRepetidas.Count, noRepetidas.Distinct().Count());
            Assert.All(r.Alternativas.Where(a => !a.PocoParecida), a => Assert.True(a.Puntaje >= 0.85, $"{comida.Nombre}: {a.Candidato.Nombre}"));

            // La primera es la mejor de todos los candidatos
            var mejor = filtrado.Candidatos.Max(c => RankingCoseno.Similitud(c, comida.Macros)
                                                  - (perfil.Filtro.TieneDiabetes && c.IgSinDato ? 0.05 : 0));
            Assert.True(Math.Abs(mejor - r.Alternativas[0].Puntaje) < 0.0001, $"{comida.Nombre}: {mejor} vs {r.Alternativas[0].Puntaje}");
        }
    }

    [Theory]
    [InlineData("Seco de Carne", "CAR")]
    [InlineData("Encebollado", "PES")]                  // más yuca que pescado, pero la proteína es del pescado
    [InlineData("Menestra de Lentejas", "LEG")]         // 90 g de aceite en la receta: no cuenta como grupo
    [InlineData("Pan SIN AMASAR con corteza CRUJIENTE", "CER")]
    [InlineData("Tarta de manzana fácil – Receta rápida", "FRU")]   // postre: decide la energía
    [InlineData("Huevos Benedict caseros", "HUE")]      // el huevo ya no cuenta como carne
    [InlineData("Bizcocho genovés perfecto", "HUE")]    // bizcocho de mucho huevo
    public void Grupo_principal_de_platos_conocidos(string plato, string grupo) =>
        Assert.Equal(grupo, CatalogoCsv.Real.Platos.Single(p => p.Nombre == plato).GrupoPrincipal);

    [Fact]
    public void Los_grupos_tienen_nombre()
    {
        Assert.Equal("Pescados y mariscos", CatalogoCsv.Real.NombreGrupo("PES"));
        Assert.Equal(13, CatalogoCsv.Real.NombresGrupos.Count);   // 11 de la tabla + Huevos + Salsas y condimentos (ACT-11)
    }
}
