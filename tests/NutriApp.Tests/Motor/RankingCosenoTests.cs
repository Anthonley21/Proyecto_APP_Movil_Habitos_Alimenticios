using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-11 · Similitud coseno y elección de 3 a 5 alternativas sin repetir grupo.</summary>
public class RankingCosenoTests
{
    // Almuerzo de 500 kcal con el reparto 50/20/30: 25 g proteína, 62,5 g carbohidratos, 16,7 g grasa
    private static readonly RequerimientoComida Almuerzo =
        new(2, "almuerzo", 0.35, 500, new Macronutrientes(25, 62.5, 16.7));
    private static readonly PerfilFiltro Nadie = new(false, false, new HashSet<int>());
    private static readonly PerfilFiltro ConDiabetes = new(true, false, new HashSet<int>());

    /// <summary>Candidato ya filtrado, con los gramos de nutrientes que se le den.</summary>
    private static Candidato C(int id, string grupo, double p, double c, double g, double desvio = 0, bool igSinDato = false,
        TipoCandidato tipo = TipoCandidato.Alimento) =>
        new(tipo, id, $"Candidato {id}", grupo, 1, "1 porción", 100, 500 * (1 + desvio), p, c, g, 2, 100, 40,
            desvio, igSinDato, []);

    private static CandidatosComida Filtrado(params Candidato[] c) =>
        new(2, "almuerzo", 500, 0.10, 450, 550, c.Length, new Dictionary<string, int>(), c, c.Length >= 3, null);

    private static readonly CatalogoMotor Cat = new()
    {
        Alimentos = [], Platos = [], NombresAlergenos = new Dictionary<int, string>(),
        NombresGrupos = new Dictionary<string, string> { ["CAR"] = "Carnes y embutidos", ["PES"] = "Pescados y mariscos" },
    };

    private static AlternativasComida Ordenar(PerfilFiltro perfil, params Candidato[] c) =>
        RankingCoseno.Ordenar(Filtrado(c), Almuerzo, perfil, Cat);

    // ---------------- la fórmula

    [Fact]
    public void Misma_proporcion_da_similitud_1_aunque_cambie_el_tamano()
    {
        Assert.Equal(1.0, RankingCoseno.Similitud(25, 62.5, 16.7, 25, 62.5, 16.7), 10);
        Assert.Equal(1.0, RankingCoseno.Similitud(50, 125, 33.4, 25, 62.5, 16.7), 10);   // doble porción
    }

    [Fact]
    public void Vectores_sin_nada_en_comun_dan_0_y_el_vector_cero_tambien()
    {
        Assert.Equal(0.0, RankingCoseno.Similitud(10, 0, 0, 0, 10, 0), 10);   // solo proteína vs solo carbohidratos
        Assert.Equal(0.0, RankingCoseno.Similitud(0, 0, 0, 25, 62.5, 16.7), 10);
    }

    [Fact]
    public void Ejemplo_a_mano()
    {
        // producto = 20·25 + 60·62,5 + 20·16,7 = 4 584 · normas = √4 400 × √4 810,1 → similitud ≈ 0,996
        double esperado = (20 * 25 + 60 * 62.5 + 20 * 16.7) /
                          (Math.Sqrt(20 * 20 + 60 * 60 + 20 * 20) * Math.Sqrt(25 * 25 + 62.5 * 62.5 + 16.7 * 16.7));
        Assert.Equal(esperado, RankingCoseno.Similitud(20, 60, 20, 25, 62.5, 16.7), 10);
        Assert.InRange(esperado, 0.99, 1.0);
    }

    // ---------------- la elección

    [Fact]
    public void Ordena_de_mayor_a_menor_similitud()
    {
        var r = Ordenar(Nadie,
            C(1, "CAR", 40, 30, 30),        // mucha proteína y grasa
            C(2, "PES", 25, 62.5, 16.7),    // idéntica a la meta
            C(3, "CER", 15, 75, 10));       // más carbohidratos
        Assert.Equal(new[] { 2, 3, 1 }, r.Alternativas.Select(a => a.Candidato.Id));
        Assert.Equal(1.0, r.Alternativas[0].Similitud);
        Assert.Equal(new[] { 1, 2, 3 }, r.Alternativas.Select(a => a.Posicion));
    }

    [Fact]
    public void No_repite_grupo_y_toma_como_maximo_5()
    {
        var r = Ordenar(Nadie,
            C(1, "CAR", 25, 62.5, 16.7), C(2, "CAR", 25, 62, 17),     // el 2.º de CAR queda fuera
            C(3, "PES", 24, 63, 17), C(4, "CER", 23, 64, 16), C(5, "LEG", 26, 60, 17),
            C(6, "LAC", 25, 61, 18), C(7, "VEG", 22, 65, 15));
        Assert.Equal(5, r.Alternativas.Count);
        Assert.Equal(5, r.Alternativas.Select(a => a.Grupo).Distinct().Count());
        Assert.DoesNotContain(r.Alternativas, a => a.Candidato.Id == 2);
        Assert.All(r.Alternativas, a => Assert.False(a.GrupoRepetido));
        Assert.Null(r.Aviso);
    }

    [Fact]
    public void Si_no_hay_3_grupos_distintos_repite_grupo_y_avisa()
    {
        var r = Ordenar(Nadie, C(1, "CER", 25, 62.5, 16.7), C(2, "CER", 24, 63, 17), C(3, "FRU", 20, 70, 10));
        Assert.Equal(3, r.Alternativas.Count);
        Assert.True(r.Alternativas.Single(a => a.Candidato.Id == 2).GrupoRepetido);
        Assert.True(r.Suficiente);
        Assert.Contains("se repite grupo", r.Aviso);
    }

    [Fact]
    public void Una_opcion_poco_parecida_solo_entra_si_no_hay_otra_forma_de_llegar_a_3()
    {
        var pocoParecido = C(9, "GRA", 2, 5, 40);   // casi solo grasa
        var conOtras = Ordenar(Nadie, C(1, "CAR", 25, 62.5, 16.7), C(2, "PES", 24, 63, 17), C(3, "CER", 23, 64, 16), pocoParecido);
        Assert.DoesNotContain(conOtras.Alternativas, a => a.Candidato.Id == 9);   // habría sido un 4.º grupo distinto

        var sinOtras = Ordenar(Nadie, C(1, "CAR", 25, 62.5, 16.7), C(2, "PES", 24, 63, 17), pocoParecido);
        var a9 = Assert.Single(sinOtras.Alternativas, a => a.Candidato.Id == 9);
        Assert.True(a9.PocoParecida);
        Assert.Contains("menos parecida", sinOtras.Aviso);
    }

    [Fact]
    public void Con_diabetes_el_IG_sin_dato_resta_puntos_y_sin_diabetes_no()
    {
        var conIg = C(1, "CAR", 24, 63, 17);
        var sinIg = C(2, "PES", 25, 62.5, 16.7, igSinDato: true);   // más parecida, pero sin IG medido
        var tercero = C(3, "CER", 20, 66, 15);

        Assert.Equal(2, Ordenar(Nadie, conIg, sinIg, tercero).Alternativas[0].Candidato.Id);
        var dia = Ordenar(ConDiabetes, conIg, sinIg, tercero);
        Assert.Equal(1, dia.Alternativas[0].Candidato.Id);
        var a2 = dia.Alternativas.Single(a => a.Candidato.Id == 2);
        Assert.True(Math.Abs(a2.Similitud - 0.05 - a2.Puntaje) < 0.0002);   // ambos redondeados a 4 decimales
    }

    [Fact]
    public void A_igual_similitud_gana_el_mas_cercano_a_la_meta_de_energia()
    {
        var r = Ordenar(Nadie, C(1, "CAR", 25, 62.5, 16.7, desvio: 0.08), C(2, "PES", 25, 62.5, 16.7, desvio: 0.01),
            C(3, "CER", 25, 62.5, 16.7, desvio: -0.04));
        Assert.Equal(new[] { 2, 3, 1 }, r.Alternativas.Select(a => a.Candidato.Id));
    }

    [Fact]
    public void Usa_los_nombres_de_los_grupos()
    {
        var r = Ordenar(Nadie, C(1, "CAR", 25, 62.5, 16.7), C(2, "PES", 24, 63, 17), C(3, "XYZ", 23, 64, 16));
        Assert.Equal("Carnes y embutidos", r.Alternativas.Single(a => a.Grupo == "CAR").NombreGrupo);
        Assert.Equal("XYZ", r.Alternativas.Single(a => a.Grupo == "XYZ").NombreGrupo);   // sin nombre: el código
    }

    // ---------------- grupo principal de un plato

    private static string GrupoDe(params (string Grupo, decimal Proteina100, decimal Kcal100, decimal Gramos)[] ingredientes)
    {
        var alimentos = ingredientes.Select((x, i) => new Alimento
        {
            Id = i + 1, Nombre = $"Ingrediente {i + 1}", GrupoCodigo = x.Grupo, UnidadBase = "100 g", CategoriaIG = "sin dato",
            KcalPor100g = x.Kcal100, ProteinaG = x.Proteina100, AptoMotor = true,
        }).ToList();
        var ing = ingredientes.Select((x, i) => new PlatoIngrediente
        {
            Id = i + 1, PlatoId = 1, Orden = i, Texto = $"{x.Gramos} g", AlimentoId = i + 1, Gramos = x.Gramos, Estado = "ok",
        }).ToList();
        var plato = new Plato { Id = 1, Nombre = "Plato", Clasificacion = "preparable en Ecuador", CalidadNutricional = "confiable" };
        return CatalogoMotor.Construir(alimentos, [], [], [], [plato], ing, [], []).Platos.Single().GrupoPrincipal;
    }

    [Fact]
    public void El_grupo_de_un_plato_es_el_que_mas_proteina_aporta()
    {
        // Encebollado simplificado: más gramos y energía de yuca (CER), pero la proteína viene del pescado (PES)
        Assert.Equal("PES", GrupoDe(("CER", 1.4m, 160, 300), ("PES", 23, 110, 150), ("GRA", 0, 900, 10)));
    }

    [Fact]
    public void Si_casi_no_tiene_proteina_cuenta_la_energia_sin_la_grasa_de_cocina()
    {
        // Postre: la poca proteína que tiene viene del huevo (CAR), pero es menos del 10 % de la energía → decide la
        // energía, sin contar el aceite (GRA, que sería el primero) → la harina (CER)
        Assert.Equal("CER", GrupoDe(("CER", 5, 360, 200), ("AZU", 0, 400, 150), ("GRA", 0, 900, 100), ("CAR", 13, 150, 100)));
    }

    [Fact]
    public void Plato_sin_ingredientes_con_gramos_queda_en_otros() =>
        Assert.Equal(CatalogoMotor.GrupoOtros, CatalogoMotor.Construir([], [], [], [],
            [new Plato { Id = 1, Nombre = "X", Clasificacion = "", CalidadNutricional = "" }], [], [], []).Platos.Single().GrupoPrincipal);
}
