using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-12 · Advertencias por perfil y buscador de alimentos y platos.</summary>
public class AdvertenciasYBuscadorTests
{
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    private static readonly PerfilFiltro SinRestricciones = new(false, false, new HashSet<int>());

    // ------------------------------------------------------------------ advertencias

    /// <summary>
    /// Las advertencias dicen lo mismo que el filtro (ACT-10): si el filtro descarta un alimento o plato por una regla
    /// de salud, de alérgenos o de calidad, hay advertencia; si no lo descarta, no hay ninguna.
    /// </summary>
    [Theory]
    [MemberData(nameof(Perfiles))]
    public void Las_advertencias_coinciden_con_el_filtro(string nombrePerfil)
    {
        var perfil = PerfilesPrueba.Todos.Single(p => p.Nombre == nombrePerfil);
        var cat = CatalogoCsv.Real;
        var p = ParametrosFiltro.Predeterminados;

        foreach (var a in cat.Alimentos.Where(a => a.TiposComida.Count > 0))
        {
            var falla = FiltroReglas.ReglaQueFalla(a, perfil.Filtro, a.TiposComida.First(), p);
            var adv = Advertencias.Para(a, perfil.Filtro, cat);
            Assert.True(falla is null == (adv.Count == 0), $"{a.Nombre}: filtro={falla}, advertencias={adv.Count}");
            if (falla is not null) Assert.Contains(adv, x => x.Codigo.StartsWith(falla));
        }
        foreach (var pl in cat.Platos.Where(x => x.TiposComida.Count > 0))
        {
            var falla = FiltroReglas.ReglaQueFalla(pl, perfil.Filtro, pl.TiposComida.First(), p);
            var adv = Advertencias.Para(pl, perfil.Filtro, cat);
            Assert.True(falla is null == (adv.Count == 0), $"{pl.Nombre}: filtro={falla}, advertencias={adv.Count}");
            if (falla is not null) Assert.Contains(adv, x => x.Codigo.StartsWith(falla));
        }
    }

    [Fact]
    public void La_leche_avisa_a_quien_no_puede_comer_lacteos()
    {
        var cat = CatalogoCsv.Real;
        var leche = cat.Alimento(581)!;   // Leche, de vaca, fluida, entera
        var adv = Assert.Single(Advertencias.Para(leche, PerfilesPrueba.Todos[0].Filtro, cat));
        Assert.Equal(FiltroReglas.Alergeno, adv.Codigo);
        Assert.Equal("Contiene lácteos, que marcaste en tu perfil.", adv.Texto);
        Assert.Empty(Advertencias.Para(leche, SinRestricciones, cat));
    }

    [Fact]
    public void El_platano_maduro_frito_avisa_a_quien_tiene_diabetes()
    {
        var cat = CatalogoCsv.Real;
        var diabetes = new PerfilFiltro(true, false, new HashSet<int>());
        var adv = Advertencias.Para(cat.Alimento(151)!, diabetes, cat);   // IG 77, 22,3 g de azúcares
        Assert.Equal(new[] { FiltroReglas.DiabetesIg, FiltroReglas.DiabetesAzucar }, adv.Select(a => a.Codigo));
        Assert.Equal("Índice glucémico alto (77): eleva rápido la glucosa.", adv[0].Texto);
        Assert.Equal("Tiene muchos azúcares: 22,3 g por 100 g.", adv[1].Texto);
    }

    // ------------------------------------------------------------------ buscador

    [Fact]
    public void Busca_sin_tildes_y_pone_primero_los_que_empiezan_asi()
    {
        var r = BuscadorCatalogo.Buscar(CatalogoCsv.Real, "platano");
        Assert.True(r.Total >= 5);
        Assert.All(r.Resultados, x => Assert.Contains("platano", ParametrosFiltro.Normalizar(x.Nombre)));
        Assert.StartsWith("Plátano", r.Resultados[0].Nombre);
    }

    [Fact]
    public void Todas_las_palabras_deben_estar_en_el_nombre()
    {
        var r = BuscadorCatalogo.Buscar(CatalogoCsv.Real, "LECHE  entera");
        Assert.True(r.Total > 0);
        Assert.All(r.Resultados, x =>
        {
            var n = ParametrosFiltro.Normalizar(x.Nombre);
            Assert.Contains("leche", n);
            Assert.Contains("entera", n);
        });
    }

    [Fact]
    public void Filtra_por_tipo_grupo_y_comida()
    {
        var cat = CatalogoCsv.Real;
        var platos = BuscadorCatalogo.Buscar(cat, "pollo", TipoCandidato.Plato);
        Assert.True(platos.Total > 0);
        Assert.All(platos.Resultados, x => Assert.Equal(TipoCandidato.Plato, x.Tipo));

        var frutas = BuscadorCatalogo.Buscar(cat, null, grupo: "fru", tamano: 50);
        Assert.True(frutas.Total > 10);
        Assert.All(frutas.Resultados, x => Assert.Equal("FRU", x.Grupo));

        var desayuno = BuscadorCatalogo.Buscar(cat, "arroz", tipoComidaId: 1, tamano: 50);
        Assert.All(desayuno.Resultados, x => Assert.Contains(1,
            x.Tipo == TipoCandidato.Plato ? cat.Plato(x.Id)!.TiposComida : cat.Alimento(x.Id)!.TiposComida));
    }

    [Fact]
    public void Pagina_los_resultados()
    {
        var cat = CatalogoCsv.Real;
        var p1 = BuscadorCatalogo.Buscar(cat, "arroz", pagina: 1, tamano: 5);
        var p2 = BuscadorCatalogo.Buscar(cat, "arroz", pagina: 2, tamano: 5);
        Assert.True(p1.Total > 10);
        Assert.Equal(5, p1.Resultados.Count);
        Assert.Equal(p1.Total, p2.Total);
        Assert.Empty(p1.Resultados.Select(x => (x.Tipo, x.Id)).Intersect(p2.Resultados.Select(x => (x.Tipo, x.Id))));
        Assert.Equal(50, BuscadorCatalogo.Buscar(cat, "a", tamano: 500).Tamano);   // máximo 50 por página
    }

    [Fact]
    public void Lo_que_no_existe_no_trae_resultados() =>
        Assert.Equal(0, BuscadorCatalogo.Buscar(CatalogoCsv.Real, "xyzzy").Total);

    [Fact]
    public void Lo_que_el_motor_no_recomienda_se_marca()
    {
        var r = BuscadorCatalogo.Buscar(CatalogoCsv.Real, "leche materna");
        var x = Assert.Single(r.Resultados);
        Assert.False(x.Recomendable);   // ACT-11: no es para adultos
    }
}
