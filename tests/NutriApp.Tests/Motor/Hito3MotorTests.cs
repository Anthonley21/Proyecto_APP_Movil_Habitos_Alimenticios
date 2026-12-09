using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-14 · HITO 3 en el dominio: requerimiento (ACT-08) → filtro (ACT-10) → ranking coseno (ACT-11) →
/// explicación (ACT-12) con el catálogo real y los 20 perfiles. La misma revisión se hace desde la API en
/// Api/Hito3MotorCompletoTests; esta versión no necesita servidor y muestra el detalle de cada comida.
/// </summary>
public class Hito3MotorTests
{
    /// <summary>Por nombre, para que cada perfil salga como una prueba aparte en el Explorador de pruebas.</summary>
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    private static PerfilPrueba Buscar(string nombre) => PerfilesPrueba.Todos.Single(p => p.Nombre == nombre);

    private static string TipoTexto(TipoCandidato t) => t switch
    {
        TipoCandidato.Plato => "plato",
        TipoCandidato.Combinacion => "combinacion",
        _ => "alimento",
    };

    [Theory]
    [MemberData(nameof(Perfiles))]
    public void Cuatro_comidas_con_3_a_5_alternativas_explicadas_y_0_violaciones(string perfil)
    {
        var p = Buscar(perfil);
        var cat = CatalogoCsv.Real;
        var req = CalculadoraRequerimiento.Calcular(p.Datos);
        var menu = RankingCoseno.Recomendar(cat, p.Filtro, req);

        Assert.Equal(new[] { "desayuno", "almuerzo", "merienda", "cena" }, menu.Select(c => c.Comida));
        var violaciones = new List<string>();
        foreach (var comida in menu)
        {
            Assert.True(comida.Suficiente, $"{p.Nombre}: {comida.Comida} — {comida.Aviso}");
            Assert.InRange(comida.Alternativas.Count, 3, 5);

            // la variedad solo cede cuando no hay grupos suficientes, y entonces queda marcada
            var sinMarca = comida.Alternativas.Where(a => !a.GrupoRepetido).Select(a => a.Grupo).ToList();
            Assert.Equal(sinMarca.Count, sinMarca.Distinct().Count());

            foreach (var a in comida.Alternativas)
            {
                var c = a.Candidato;
                var o = new OpcionRevisada(comida.TipoComidaId, comida.Comida, comida.MetaKcal, TipoTexto(c.Tipo), c.Id,
                    c.Nombre, c.Kcal, c.Componentes?.Select(x => x.Id).ToList() ?? []);
                violaciones.AddRange(VerificadorMenu.Violaciones(o, p.Filtro, cat));

                var e = Explicador.Explicar(a, comida, p.Filtro, cat);
                Assert.StartsWith("Encaja en tu " + comida.Comida, e.Resumen);
                Assert.NotEmpty(e.Puntos);
            }
        }
        Assert.True(violaciones.Count == 0, $"{p.Nombre}: " + string.Join("\n", violaciones));
    }

    /// <summary>El verificador sí detecta violaciones (si no, un 0 no demostraría nada).</summary>
    [Fact]
    public void El_verificador_detecta_alergeno_energia_y_salud()
    {
        var cat = CatalogoCsv.Real;
        var leche = cat.Alimentos.First(a => a.Alergenos.Contains(2) && a.AptoMotor);
        var sinLacteos = new PerfilFiltro(false, false, new HashSet<int> { 2 });
        var v = VerificadorMenu.Violaciones(
            new OpcionRevisada(leche.TiposComida.First(), "desayuno", 100, "alimento", leche.Id, leche.Nombre, 200, []),
            sinLacteos, cat);
        Assert.Contains(v, x => x.StartsWith("alérgeno"));
        Assert.Contains(v, x => x.StartsWith("energía"));

        var salado = cat.Alimentos.First(a => a.AptoMotor && a.SodioMgPor100 >= 600 && !a.EsLiquido);
        var hta = new PerfilFiltro(false, true, new HashSet<int>());
        v = VerificadorMenu.Violaciones(
            new OpcionRevisada(salado.TiposComida.First(), "almuerzo", 300, "alimento", salado.Id, salado.Nombre, 300, []),
            hta, cat);
        Assert.Contains(v, x => x.StartsWith("hipertensión"));
    }
}
