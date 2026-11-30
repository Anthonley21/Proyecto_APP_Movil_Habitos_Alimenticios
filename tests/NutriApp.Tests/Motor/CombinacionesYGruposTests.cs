using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-11 · Combinaciones de desayuno (base + acompañamiento), grupos del motor (huevos, aceites, bebidas, salsas)
/// y alimentos que no son para adultos.
/// </summary>
public class CombinacionesYGruposTests
{
    private const int Desayuno = 1, Almuerzo = 2;
    private static readonly RequerimientoComida DesayunoMeta350 = new(Desayuno, "desayuno", 0.25, 350, new Macronutrientes(17.5, 43.8, 11.7));
    private static readonly PerfilFiltro Nadie = new(false, false, new HashSet<int>());

    /// <summary>Alimento apto para desayuno y almuerzo con la porción típica en kcal que se indique (100 g).</summary>
    private static AlimentoMotor A(int id, string grupo, double kcalPorcion, string porcion = "1 porción", int[]? alergenos = null,
        int[]? comidas = null, string? grupoMotor = null) =>
        new(id, $"Alimento {id}", grupo, "100 g", kcalPorcion, 10, 60, 10, 5, 50, 40, "bajo", false, true,
            porcion, 100, (alergenos ?? []).ToHashSet(), (comidas ?? [Desayuno, Almuerzo]).ToHashSet(), grupoMotor);

    private static CatalogoMotor Cat(params AlimentoMotor[] a) => new()
    {
        Alimentos = a, Platos = [], NombresAlergenos = new Dictionary<int, string> { [2] = "lácteos" },
    };

    private static IEnumerable<Candidato> Combinaciones(CandidatosComida r) => r.Candidatos.Where(c => c.Tipo == TipoCandidato.Combinacion);

    // ---------------- combinaciones

    [Fact]
    public void Arma_base_mas_acompanamiento_cuando_solos_no_llegan_a_la_meta()
    {
        // pan 150 kcal + guineo 100 kcal: el guineo solo no llega a 350 ni con el doble; 1 pan + 2 guineos = 350 justo
        var r = FiltroReglas.FiltrarComida(Cat(A(1, "CER", 150), A(2, "FRU", 100)), Nadie, DesayunoMeta350);
        var c = Assert.Single(Combinaciones(r));
        Assert.Equal(1 * 10_000 + 2, c.Id);
        Assert.Equal("CER", c.Grupo);                                  // el grupo es el de la base
        Assert.Equal(new[] { 1, 2 }, c.Componentes!.Select(x => x.Id));
        Assert.Equal(c.Componentes!.Sum(x => x.Kcal), c.Kcal, 1);
        Assert.InRange(c.Kcal, 350 * 0.9, 350 * 1.1);
        Assert.Contains(" + ", c.Cantidad);
    }

    [Fact]
    public void Solo_en_el_desayuno()
    {
        var almuerzo = new RequerimientoComida(Almuerzo, "almuerzo", 0.35, 350, new Macronutrientes(17.5, 43.8, 11.7));
        var r = FiltroReglas.FiltrarComida(Cat(A(1, "CER", 150), A(2, "FRU", 100)), Nadie, almuerzo);
        Assert.Empty(Combinaciones(r));
    }

    [Fact]
    public void Cada_parte_debe_cumplir_las_reglas_un_acompanamiento_con_alergeno_no_se_combina()
    {
        var r = FiltroReglas.FiltrarComida(Cat(A(1, "CER", 150), A(2, "LAC", 100, alergenos: [2]), A(3, "FRU", 100)),
            new PerfilFiltro(false, false, new HashSet<int> { 2 }), DesayunoMeta350);
        Assert.DoesNotContain(Combinaciones(r), c => c.Componentes!.Any(x => x.Id == 2));
        Assert.Contains(Combinaciones(r), c => c.Id == 10_003);
        Assert.All(Combinaciones(r), c => Assert.Contains("Sin lácteos", c.Reglas));
    }

    [Fact]
    public void No_combina_dos_del_mismo_grupo_ni_dos_bebidas_ni_grupos_que_no_son_base()
    {
        var r = FiltroReglas.FiltrarComida(Cat(
                A(1, "CER", 150), A(2, "CER", 120),                                  // mismo grupo
                A(3, "LEG", 130, "1 vaso"), A(4, "LAC", 120, "1 vaso"),              // dos bebidas (bebida de soya + leche)
                A(5, "CAR", 150), A(6, "FRU", 100)),                                 // CAR no es base
            Nadie, DesayunoMeta350);
        var pares = Combinaciones(r).Select(c => (c.Componentes![0].Id, c.Componentes[1].Id)).ToList();
        Assert.DoesNotContain((1, 2), pares);
        Assert.DoesNotContain((3, 4), pares);
        Assert.DoesNotContain(pares, x => x.Item1 == 5);
        Assert.Contains((3, 6), pares);                                              // bebida de soya + fruta, sí
    }

    [Fact]
    public void Con_diabetes_una_parte_sin_IG_marca_la_combinacion()
    {
        var sinIg = new AlimentoMotor(2, "Fruta sin IG", "FRU", "100 g", 100, 1, 25, 0, 5, 1, null, "sin dato", false, true,
            "1 porción", 100, new HashSet<int>(), new HashSet<int> { Desayuno });
        var r = FiltroReglas.FiltrarComida(Cat(A(1, "CER", 150), sinIg), new PerfilFiltro(true, false, new HashSet<int>()), DesayunoMeta350);
        var c = Assert.Single(Combinaciones(r));
        Assert.True(c.IgSinDato);
        Assert.Contains(c.Reglas, x => x.Contains("una sin dato"));
    }

    // ---------------- grupos del motor y exclusiones

    private static Alimento Al(int id, string nombre, string grupo) => new()
    {
        Id = id, Nombre = nombre, GrupoCodigo = grupo, UnidadBase = "100 g", CategoriaIG = "sin dato",
        KcalPor100g = 100, ProteinaG = 10, AptoMotor = true,
    };
    private static Porcion Po(int id) => new() { Id = id, AlimentoId = id, Descripcion = "1 porción", Gramos = 100, EsPredeterminada = true };

    [Fact]
    public void Reasigna_grupos_sin_cambiar_el_de_la_tabla()
    {
        var alimentos = new[]
        {
            Al(1, "Huevo de gallina, entero, crudo", "CAR"), Al(2, "Res, lomo", "CAR"),
            Al(3, "Achiote, aceite, Alesol", "BEB"), Al(4, "Chicha, de yuca", "SNA"), Al(5, "Salsa, de tomate, regular", "SNA"),
        };
        var cat = CatalogoMotor.Construir(alimentos, alimentos.Select(a => Po(a.Id)), [], [], [], [], [], [],
            grupos: [new GrupoAlimento { Codigo = "CAR", Nombre = "Carnes y embutidos" }]);
        string G(int id) => cat.Alimentos.Single(a => a.Id == id).Grupo;

        Assert.Equal("HUE", G(1));
        Assert.Equal("CAR", G(2));
        Assert.Equal("GRA", G(3));
        Assert.Equal("BEB", G(4));
        Assert.Equal("SAL", G(5));
        Assert.Equal("CAR", cat.Alimentos.Single(a => a.Id == 1).GrupoCodigo);   // el de la tabla no cambia
        Assert.Equal("Huevos", cat.NombreGrupo("HUE"));
        Assert.Equal("Salsas y condimentos", cat.NombreGrupo("SAL"));
    }

    [Fact]
    public void Leche_materna_y_cereal_infantil_no_se_recomiendan()
    {
        var alimentos = new[]
        {
            Al(1, "DHA, etapa 1, Nido, Nestlé Leche, materna, fluida, madura", "LAC"),
            Al(2, "Cereal para niños, de trigo y leche, Cerelac", "CER"),
            Al(3, "Leche, de vaca, fluida, entera", "LAC"),
        };
        var cat = CatalogoMotor.Construir(alimentos, alimentos.Select(a => Po(a.Id)), [], [], [], [], [], []);
        Assert.False(cat.Alimentos.Single(a => a.Id == 1).AptoMotor);
        Assert.False(cat.Alimentos.Single(a => a.Id == 2).AptoMotor);
        Assert.True(cat.Alimentos.Single(a => a.Id == 3).AptoMotor);
    }

    // ---------------- con el catálogo real

    [Fact]
    public void Catalogo_real_huevos_en_su_grupo_y_leche_materna_fuera()
    {
        var cat = CatalogoCsv.Real;
        Assert.All(cat.Alimentos.Where(a => a.Nombre.StartsWith("Huevo de")), a => Assert.Equal("HUE", a.Grupo));
        Assert.False(cat.Alimentos.Single(a => a.Id == 608).AptoMotor);   // leche materna
        Assert.False(cat.Alimentos.Single(a => a.Id == 23).AptoMotor);    // Cerelac
        Assert.Equal("GRA", cat.Alimentos.Single(a => a.Id == 899).Grupo);   // aceite de achiote (estaba en Bebidas)
    }

    [Fact]
    public void Catalogo_real_el_desayuno_del_plan_tiene_combinaciones_de_grupos_distintos()
    {
        var plan = PerfilesPrueba.Todos[0];
        var desayuno = RankingCoseno.Recomendar(CatalogoCsv.Real, plan.Filtro, CalculadoraRequerimiento.Calcular(plan.Datos))[0];
        Assert.Contains(desayuno.Alternativas, a => a.Candidato.Tipo == TipoCandidato.Combinacion);
        Assert.DoesNotContain(desayuno.Alternativas, a => a.GrupoRepetido);
        Assert.True(desayuno.Alternativas.Count >= 3);
    }
}
