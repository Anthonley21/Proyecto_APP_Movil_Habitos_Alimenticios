using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NutriApp.Domain.Motor;
using NutriApp.Tests.Motor;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-14 · HITO 3: el motor completo desde la API, con los 20 perfiles de <see cref="PerfilesPrueba"/>.
///
///   registro → login → POST /api/perfil → GET /api/perfil/requerimiento → GET /api/recomendaciones/menu
///
/// Criterio del plan: menú de 4 comidas con 3 o más alternativas cada una y 0 violaciones de presupuesto y alérgenos.
/// «Presupuesto» = presupuesto de ENERGÍA de cada comida (meta en kcal ± tolerancia). El presupuesto en dinero
/// se quitó del proyecto porque los datasets no traen precios.
///
/// Cada alternativa se revisa contra el catálogo con <see cref="VerificadorMenu"/>, que NO reutiliza las reglas
/// del filtro (así el motor no se califica a sí mismo): alérgenos (también los de cada parte de una combinación),
/// energía, tipo de comida, diabetes (IG y azúcares) e hipertensión (sodio).
/// </summary>
public class Hito3MotorCompletoTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static readonly string[] Comidas = ["desayuno", "almuerzo", "merienda", "cena"];

    /// <summary>Por nombre, para que cada perfil salga como una prueba aparte en el Explorador de pruebas.</summary>
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    private static PerfilPrueba Buscar(string nombre) => PerfilesPrueba.Todos.Single(p => p.Nombre == nombre);

    /// <summary>Clave del nivel de actividad que corresponde al factor del perfil (1,2 → sedentario …).</summary>
    private static string Nivel(double factor) =>
        ParametrosMotor.Predeterminados.NivelesActividad.MinBy(n => Math.Abs(n.Factor - factor))!.Clave;

    private async Task<HttpClient> ClienteCon(PerfilPrueba p)
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var d = p.Datos;
        var r = await c.PostAsJsonAsync("/api/perfil", new
        {
            sexo = d.Sexo,
            edad = d.Edad,
            estaturaCm = (decimal)d.EstaturaCm,
            pesoKg = (decimal)d.PesoKg,
            nivelActividad = Nivel(d.FactorActividad),
            objetivo = d.Objetivo,
            tieneDiabetes = p.Filtro.TieneDiabetes,
            tieneHipertension = p.Filtro.TieneHipertension,
            alergenoIds = p.Filtro.Alergenos.ToArray(),
        });
        Assert.True(r.IsSuccessStatusCode, $"POST /api/perfil devolvió {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return c;
    }

    [Theory]
    [MemberData(nameof(Perfiles))]
    public async Task El_requerimiento_de_la_API_es_el_del_motor(string perfil)
    {
        var p = Buscar(perfil);
        var c = await ClienteCon(p);
        var req = await c.GetFromJsonAsync<JsonElement>("/api/perfil/requerimiento");
        var esperado = CalculadoraRequerimiento.Calcular(p.Datos);

        Assert.Equal(esperado.KcalDia, req.GetProperty("kcalDia").GetDouble());
        var comidas = req.GetProperty("comidas").EnumerateArray().ToList();
        Assert.Equal(4, comidas.Count);
        for (int i = 0; i < 4; i++)
            Assert.Equal(esperado.Comidas[i].Kcal, comidas[i].GetProperty("kcal").GetDouble());
    }

    [Theory]
    [MemberData(nameof(Perfiles))]
    public async Task Menu_de_4_comidas_con_3_o_mas_alternativas_y_0_violaciones(string perfil)
    {
        var p = Buscar(perfil);
        var c = await ClienteCon(p);
        var r = await c.GetAsync("/api/recomendaciones/menu");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var menu = await r.Json();

        Assert.Equal(CalculadoraRequerimiento.Calcular(p.Datos).KcalDia, menu.GetProperty("kcalDia").GetDouble());
        var comidas = menu.Lista("comidas");
        Assert.Equal(Comidas, comidas.Select(x => x.Txt("comida")));

        var violaciones = new List<string>();
        foreach (var comida in comidas)
        {
            var nombre = comida.Txt("comida");
            var meta = comida.GetProperty("metaKcal").GetDouble();
            var alternativas = comida.Lista("alternativas");

            // 3 o más alternativas (máximo 5), sin aviso de "no alcanza"
            Assert.True(comida.GetProperty("suficiente").GetBoolean(), $"{p.Nombre}: {nombre} sin alternativas suficientes");
            Assert.InRange(alternativas.Count, 3, 5);

            // posiciones 1..n, ordenadas por similitud (de mayor a menor) y sin repetir
            Assert.Equal(Enumerable.Range(1, alternativas.Count), alternativas.Select(a => a.GetProperty("posicion").GetInt32()));
            Assert.Equal(alternativas.Count, alternativas.Select(a => (a.Txt("tipo"), a.GetProperty("id").GetInt32())).Distinct().Count());

            foreach (var a in alternativas)
            {
                var tipo = a.Txt("tipo");
                var componentes = a.GetProperty("componentes").ValueKind == JsonValueKind.Array
                    ? a.Lista("componentes").Select(x => x.GetProperty("id").GetInt32()).ToList()
                    : [];
                var o = new OpcionRevisada(comida.GetProperty("tipoComidaId").GetInt32(), nombre, meta,
                    tipo, a.GetProperty("id").GetInt32(), a.Txt("nombre"), a.GetProperty("kcal").GetDouble(), componentes);
                violaciones.AddRange(VerificadorMenu.Violaciones(o, p.Filtro, CatalogoCsv.Real));

                // cada alternativa trae su explicación completa (sin marcadores sin llenar)
                var e = a.GetProperty("explicacion");
                Assert.StartsWith("Encaja en tu " + nombre, e.Txt("resumen"));
                var puntos = e.Lista("puntos").Select(x => x.GetString()!).ToList();
                Assert.NotEmpty(puntos);
                Assert.DoesNotContain(puntos, x => x.Contains('{'));
            }
        }

        Assert.True(violaciones.Count == 0, $"{p.Nombre}: {violaciones.Count} violación(es)\n" + string.Join("\n", violaciones));
    }
}
