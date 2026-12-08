using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NutriApp.Tests.Api;

/// <summary>Ayudas comunes de las pruebas de ACT-12.</summary>
internal static class Act12
{
    public static async Task<HttpClient> ClienteConPerfil(FabricaApiConCatalogo api, int[]? alergenos = null)
    {
        var (c, _, _) = await api.ClienteAutenticado();
        (await c.PostAsJsonAsync("/api/perfil", FabricaApi.PerfilDelPlan(FabricaApi.Hoy, alergenos: alergenos))).EnsureSuccessStatusCode();
        return c;
    }

    public static async Task<JsonElement> Json(this HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    public static List<JsonElement> Lista(this JsonElement e, string propiedad) => e.GetProperty(propiedad).EnumerateArray().ToList();

    public static string Txt(this JsonElement e, string propiedad) => e.GetProperty(propiedad).GetString()!;

    public static string Fecha(DateOnly d) => d.ToString("yyyy-MM-dd");
}

/// <summary>ACT-12 · GET /api/recomendaciones/menu y explicaciones en /alternativas</summary>
public class MenuTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    [Fact]
    public async Task Sin_perfil_da_404()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/recomendaciones/menu")).StatusCode);
    }

    [Fact]
    public async Task El_menu_trae_4_comidas_con_alternativas_explicadas()
    {
        var c = await Act12.ClienteConPerfil(api);
        var r = await c.GetAsync("/api/recomendaciones/menu");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.Json();

        Assert.Equal(Act12.Fecha(FabricaApi.Hoy), json.Txt("fecha"));
        Assert.Equal(1410, json.GetProperty("kcalDia").GetDouble());
        Assert.Contains("no sustituye", json.Txt("avisoGeneral"));

        var comidas = json.Lista("comidas");
        Assert.Equal(new[] { "desayuno", "almuerzo", "merienda", "cena" }, comidas.Select(x => x.Txt("comida")));
        foreach (var comida in comidas)
        {
            Assert.Equal(0, comida.GetProperty("kcalRegistradas").GetDouble());
            Assert.Equal(JsonValueKind.Null, comida.GetProperty("elegida").ValueKind);
            var alt = comida.Lista("alternativas");
            Assert.InRange(alt.Count, 3, 5);
            foreach (var a in alt)
            {
                var e = a.GetProperty("explicacion");
                Assert.StartsWith("Encaja en tu " + comida.Txt("comida"), e.Txt("resumen"));
                var puntos = e.Lista("puntos").Select(p => p.GetString()!).ToList();
                Assert.Contains(puntos, p => p.StartsWith("No contiene lácteos"));
                Assert.DoesNotContain(puntos, p => p.Contains('{'));
            }
        }
        // los platos traen foto si la tienen; los alimentos nunca
        var todas = comidas.SelectMany(x => x.Lista("alternativas")).ToList();
        Assert.All(todas.Where(a => a.Txt("tipo") != "plato"),
            a => Assert.Equal(JsonValueKind.Null, a.GetProperty("imagenUrl").ValueKind));
    }

    [Fact]
    public async Task Las_alternativas_tambien_traen_la_explicacion()
    {
        var c = await Act12.ClienteConPerfil(api);
        var json = await (await c.GetAsync("/api/recomendaciones/alternativas?comida=almuerzo")).Json();
        var a = json.Lista("comidas")[0].Lista("alternativas")[0];
        Assert.StartsWith("Encaja en tu almuerzo", a.GetProperty("explicacion").Txt("resumen"));
    }

    [Theory]
    [InlineData("?fecha=2099-01-01")]
    [InlineData("?fecha=2000-01-01")]
    [InlineData("?fecha=ayer")]
    public async Task Fecha_invalida_da_400(string consulta)
    {
        var c = await Act12.ClienteConPerfil(api);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/recomendaciones/menu" + consulta)).StatusCode);
    }
}

/// <summary>ACT-12 · POST /api/recomendaciones/elegir (botón «Elegir»)</summary>
public class ElegirTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static async Task<JsonElement> Alternativa(HttpClient c, string comida, int posicion)
    {
        var menu = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        return menu.Lista("comidas").Single(x => x.Txt("comida") == comida).Lista("alternativas")[posicion];
    }

    private static Task<HttpResponseMessage> Elegir(HttpClient c, string comida, JsonElement alt) =>
        c.PostAsJsonAsync("/api/recomendaciones/elegir",
            new { comida, tipo = alt.Txt("tipo"), id = alt.GetProperty("id").GetInt32() });

    [Fact]
    public async Task Elegir_registra_la_comida_y_el_menu_la_marca()
    {
        var c = await Act12.ClienteConPerfil(api);
        var alt = await Alternativa(c, "almuerzo", 0);

        var r = await Elegir(c, "almuerzo", alt);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var json = await r.Json();
        var recId = json.GetProperty("recomendacionId").GetInt32();
        Assert.StartsWith("Encaja en tu almuerzo", json.GetProperty("explicacion").Txt("resumen"));
        var reg = Assert.Single(json.Lista("registros"));
        Assert.Equal(alt.Txt("nombre"), reg.Txt("nombre"));
        Assert.Equal(alt.GetProperty("kcal").GetDouble(), reg.GetProperty("kcal").GetDouble(), 0);
        Assert.Equal(recId, reg.GetProperty("recomendacionId").GetInt32());

        // El menú ya la muestra como elegida y con lo registrado
        var menu = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        var almuerzo = menu.Lista("comidas").Single(x => x.Txt("comida") == "almuerzo");
        Assert.Equal(recId, almuerzo.GetProperty("elegida").GetProperty("recomendacionId").GetInt32());
        Assert.Equal(alt.GetProperty("kcal").GetDouble(), almuerzo.GetProperty("kcalRegistradas").GetDouble(), 0);

        // Y aparece en los registros del día
        var dia = await (await c.GetAsync("/api/registros")).Json();
        Assert.Single(dia.Lista("registros"));
    }

    [Fact]
    public async Task Elegir_una_combinacion_deja_un_registro_por_parte()
    {
        var c = await Act12.ClienteConPerfil(api);
        var menu = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        var combinacion = menu.Lista("comidas")[0].Lista("alternativas").First(a => a.Txt("tipo") == "combinacion");

        var json = await (await Elegir(c, "desayuno", combinacion)).Json();
        var registros = json.Lista("registros");
        Assert.Equal(2, registros.Count);
        var partes = combinacion.Lista("componentes");
        Assert.Equal(partes.Select(p => p.Txt("nombre")), registros.Select(r => r.Txt("nombre")));
        Assert.All(registros, r => Assert.Equal("alimento", r.Txt("tipo")));

        // En el menú, la elegida tiene el mismo tipo e id que la tarjeta (para marcarla)
        var despues = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        var elegida = despues.Lista("comidas")[0].GetProperty("elegida");
        Assert.Equal("combinacion", elegida.Txt("tipo"));
        Assert.Equal(combinacion.GetProperty("id").GetInt32(), elegida.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Elegir_otra_reemplaza_la_anterior()
    {
        var c = await Act12.ClienteConPerfil(api);
        var primera = await Alternativa(c, "cena", 0);
        var segunda = await Alternativa(c, "cena", 1);
        (await Elegir(c, "cena", primera)).EnsureSuccessStatusCode();
        (await Elegir(c, "cena", segunda)).EnsureSuccessStatusCode();

        var dia = await (await c.GetAsync("/api/registros")).Json();
        var reg = Assert.Single(dia.Lista("registros"));
        Assert.Equal(segunda.Txt("nombre"), reg.Txt("nombre"));
    }

    [Fact]
    public async Task Borrar_el_registro_quita_la_eleccion()
    {
        var c = await Act12.ClienteConPerfil(api);
        var alt = await Alternativa(c, "merienda", 0);
        var json = await (await Elegir(c, "merienda", alt)).Json();
        var regId = json.Lista("registros")[0].GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/registros/{regId}")).StatusCode);
        var menu = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        var merienda = menu.Lista("comidas").Single(x => x.Txt("comida") == "merienda");
        Assert.Equal(JsonValueKind.Null, merienda.GetProperty("elegida").ValueKind);
    }

    [Fact]
    public async Task Algo_que_no_esta_en_el_menu_da_409()
    {
        var c = await Act12.ClienteConPerfil(api);
        var r = await c.PostAsJsonAsync("/api/recomendaciones/elegir", new { comida = "almuerzo", tipo = "alimento", id = 581 });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);   // leche: el perfil es sin lácteos
    }

    [Theory]
    [InlineData("brunch", "plato")]
    [InlineData("almuerzo", "postre")]
    [InlineData(null, "plato")]
    public async Task Datos_invalidos_dan_400(string? comida, string tipo)
    {
        var c = await Act12.ClienteConPerfil(api);
        var r = await c.PostAsJsonAsync("/api/recomendaciones/elegir", new { comida, tipo, id = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}

/// <summary>ACT-12 · GET /api/alimentos, /api/alimentos/{id}, /api/platos/{id}, /api/alimentos/grupos</summary>
public class AlimentosApiTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    [Fact]
    public async Task Buscar_funciona_sin_perfil_y_sin_advertencias()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var json = await (await c.GetAsync("/api/alimentos?buscar=arroz&tamano=5")).Json();
        Assert.True(json.GetProperty("total").GetInt32() > 5);
        var res = json.Lista("resultados");
        Assert.Equal(5, res.Count);
        Assert.All(res, x => Assert.Contains("arroz", x.Txt("nombre").ToLowerInvariant()));
        // sin perfil no hay reglas de salud ni alérgenos: a lo mucho, "NutriApp no lo recomienda"
        Assert.All(res, x => Assert.All(x.Lista("advertencias"), a => Assert.Equal("calidad_dato", a.Txt("codigo"))));
    }

    [Fact]
    public async Task Con_perfil_sin_lacteos_la_leche_trae_advertencia()
    {
        var c = await Act12.ClienteConPerfil(api);
        var json = await (await c.GetAsync("/api/alimentos?buscar=leche%20de%20vaca%20entera&tipo=alimento")).Json();
        var leche = json.Lista("resultados").First();
        var adv = Assert.Single(leche.Lista("advertencias"));
        Assert.Equal("alergeno", adv.Txt("codigo"));
    }

    [Theory]
    [InlineData("?buscar=a")]
    [InlineData("")]
    [InlineData("?buscar=arroz&tipo=combinacion")]
    [InlineData("?buscar=arroz&comida=brunch")]
    [InlineData("?buscar=arroz&tamano=51")]
    public async Task Busqueda_invalida_da_400(string consulta)
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/alimentos" + consulta)).StatusCode);
    }

    [Fact]
    public async Task Detalle_de_un_alimento()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var json = await (await c.GetAsync("/api/alimentos/1")).Json();
        Assert.Equal("Arroz blanco grano largo, cocido", json.Txt("nombre"));
        Assert.Equal("1 taza", json.Txt("porcion"));
        Assert.Equal(126.0, json.GetProperty("por100").GetProperty("kcal").GetDouble());
        Assert.Equal(199.0, json.GetProperty("porPorcion").GetProperty("kcal").GetDouble());
        Assert.Equal(72, json.GetProperty("indiceGlucemico").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/alimentos/999999")).StatusCode);
    }

    [Fact]
    public async Task Detalle_de_un_plato_con_sus_ingredientes()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var json = await (await c.GetAsync("/api/platos/1")).Json();
        Assert.Equal("Sancocho de Res", json.Txt("nombre"));
        Assert.True(json.GetProperty("esEcuatoriana").GetBoolean());
        Assert.Equal(343, json.GetProperty("porcionGramos").GetDouble());
        Assert.Equal(458.2, json.GetProperty("porPorcion").GetProperty("kcal").GetDouble());
        Assert.NotEmpty(json.Lista("ingredientes"));
        Assert.Equal("02:30", json.Txt("tiempo"));
        // ACT-07.3: los mismos datos, ya separados (tablas normalizadas)
        Assert.Equal(150, json.GetProperty("tiempoMin").GetInt32());
        Assert.Equal(["Ecuador"], json.Lista("origenes").Select(x => x.GetString()));
        Assert.Equal(["Sopa"], json.Lista("categorias").Select(x => x.GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync("/api/platos/999999")).StatusCode);
    }

    [Fact]
    public async Task Lista_de_grupos()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var grupos = (await (await c.GetAsync("/api/alimentos/grupos")).Content.ReadFromJsonAsync<List<JsonElement>>())!;
        Assert.Contains(grupos, g => g.Txt("codigo") == "HUE" && g.Txt("nombre") == "Huevos");
        Assert.All(grupos, g => Assert.True(g.GetProperty("alimentos").GetInt32() + g.GetProperty("platos").GetInt32() > 0));
    }
}

/// <summary>ACT-12 · /api/registros</summary>
public class RegistrosTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private const string Url = "/api/registros";

    [Fact]
    public async Task Registrar_cambiar_y_borrar()
    {
        var c = await Act12.ClienteConPerfil(api);

        // 1 taza de arroz (158 g) en el almuerzo
        var r = await c.PostAsJsonAsync(Url, new { comida = "almuerzo", tipo = "alimento", id = 1, porciones = 1 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var reg = await r.Json();
        var id = reg.GetProperty("id").GetInt32();
        Assert.Equal(158, reg.GetProperty("gramos").GetDouble());
        Assert.Equal(199.0, reg.GetProperty("kcal").GetDouble());
        Assert.Equal("1 taza", reg.Txt("cantidad"));
        Assert.Equal("almuerzo", reg.Txt("comida"));

        // Cambiar a 79 g (media taza)
        var cambio = await (await c.PutAsJsonAsync($"{Url}/{id}", new { gramos = 79 })).Json();
        Assert.Equal(99.5, cambio.GetProperty("kcal").GetDouble());
        Assert.Equal("½ × 1 taza", cambio.Txt("cantidad"));

        var dia = await (await c.GetAsync(Url)).Json();
        Assert.Equal(99.5, dia.GetProperty("kcalTotal").GetDouble());

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"{Url}/{id}")).StatusCode);
        Assert.Empty((await (await c.GetAsync(Url)).Json()).Lista("registros"));
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"{Url}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Registrar_un_plato_en_gramos_y_en_otro_dia()
    {
        var c = await Act12.ClienteConPerfil(api);
        var ayer = Act12.Fecha(FabricaApi.Hoy.AddDays(-1));
        var r = await c.PostAsJsonAsync(Url, new { fecha = ayer, comida = "cena", tipo = "plato", id = 1, gramos = 171.5 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(229.1, (await r.Json()).GetProperty("kcal").GetDouble());

        Assert.Empty((await (await c.GetAsync(Url)).Json()).Lista("registros"));                       // hoy: nada
        Assert.Single((await (await c.GetAsync($"{Url}?fecha={ayer}")).Json()).Lista("registros"));   // ayer: 1
    }

    [Fact]
    public async Task Lo_que_no_cumple_el_perfil_se_registra_con_advertencia()
    {
        var c = await Act12.ClienteConPerfil(api);   // sin lácteos
        var reg = await (await c.PostAsJsonAsync(Url, new { comida = "desayuno", tipo = "alimento", id = 581, porciones = 1 })).Json();
        Assert.Equal("alergeno", Assert.Single(reg.Lista("advertencias")).Txt("codigo"));
    }

    private static readonly object[] Invalidos =
    [
        new { comida = "almuerzo", tipo = "alimento", id = 1 },                                  // sin cantidad
        new { comida = "almuerzo", tipo = "alimento", id = 1, gramos = 100, porciones = 1 },     // las dos
        new { comida = "almuerzo", tipo = "alimento", id = 1, gramos = 0 },
        new { comida = "almuerzo", tipo = "alimento", id = 1, porciones = 11 },
        new { comida = "almuerzo", tipo = "combinacion", id = 1, porciones = 1 },
        new { comida = "brunch", tipo = "alimento", id = 1, porciones = 1 },
        new { fecha = "2099-01-01", comida = "almuerzo", tipo = "alimento", id = 1, porciones = 1 },
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task Datos_invalidos_dan_400(int caso)
    {
        var c = await Act12.ClienteConPerfil(api);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(Url, Invalidos[caso])).StatusCode);
    }

    [Fact]
    public async Task Alimento_inexistente_da_404()
    {
        var c = await Act12.ClienteConPerfil(api);
        var r = await c.PostAsJsonAsync(Url, new { comida = "almuerzo", tipo = "alimento", id = 999999, porciones = 1 });
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Nadie_ve_ni_cambia_registros_de_otra_persona()
    {
        var a = await Act12.ClienteConPerfil(api);
        var b = await Act12.ClienteConPerfil(api);
        var reg = await (await a.PostAsJsonAsync(Url, new { comida = "cena", tipo = "alimento", id = 1, porciones = 1 })).Json();
        var id = reg.GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsJsonAsync($"{Url}/{id}", new { porciones = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync($"{Url}/{id}")).StatusCode);
        Assert.Empty((await (await b.GetAsync(Url)).Json()).Lista("registros"));
        Assert.Single((await (await a.GetAsync(Url)).Json()).Lista("registros"));
    }

    [Fact]
    public async Task Mis_datos_incluye_los_registros()
    {
        var c = await Act12.ClienteConPerfil(api);
        (await c.PostAsJsonAsync(Url, new { comida = "cena", tipo = "alimento", id = 1, porciones = 1 })).EnsureSuccessStatusCode();
        var datos = await (await c.GetAsync("/api/cuenta/mis-datos")).Json();
        Assert.Single(datos.Lista("registrosComida"));
        Assert.Empty(datos.Lista("recomendacionesElegidas"));
    }
}

/// <summary>ACT-12 · /api/progreso y /api/progreso/dia</summary>
public class ProgresoApiTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    [Fact]
    public async Task Progreso_del_dia_suma_lo_registrado()
    {
        var c = await Act12.ClienteConPerfil(api);
        (await c.PostAsJsonAsync("/api/registros", new { comida = "almuerzo", tipo = "alimento", id = 1, porciones = 2 })).EnsureSuccessStatusCode();

        var json = await (await c.GetAsync("/api/progreso/dia")).Json();
        Assert.Equal(1410, json.GetProperty("kcalObjetivo").GetDouble());
        Assert.Equal(398.0, json.GetProperty("kcalConsumidas").GetDouble());   // 2 tazas de arroz
        Assert.Equal("por_debajo", json.Txt("estado"));
        Assert.Equal(1207, json.GetProperty("sodioMg").GetDouble());           // 382 mg/100 g × 316 g
        Assert.Equal(2000, json.GetProperty("sodioMaxMg").GetDouble());

        var comidas = json.Lista("comidas");
        Assert.Equal(4, comidas.Count);
        Assert.Equal("sin_registros", comidas[0].Txt("estado"));
        Assert.Equal(1, comidas[1].GetProperty("registros").GetInt32());
        Assert.Equal("por_debajo", comidas[1].Txt("estado"));                 // 398 de 493,5
    }

    [Fact]
    public async Task Progreso_de_la_semana_y_el_peso()
    {
        var c = await Act12.ClienteConPerfil(api);
        (await c.PostAsJsonAsync("/api/registros", new { comida = "cena", tipo = "alimento", id = 1, porciones = 1 })).EnsureSuccessStatusCode();

        var json = await (await c.GetAsync("/api/progreso")).Json();
        Assert.Equal(7, json.Lista("dias").Count);
        Assert.Equal(1, json.GetProperty("diasConRegistros").GetInt32());
        Assert.Equal(0, json.GetProperty("porcentajeCumplimiento").GetDouble());
        var peso = Assert.Single(json.Lista("pesos"));                          // se guardó al crear el perfil
        Assert.Equal(70, peso.GetProperty("pesoKg").GetDecimal());
    }

    [Theory]
    [InlineData("?desde=2026-12-10&hasta=2026-12-01")]
    [InlineData("?hasta=2099-01-01")]
    public async Task Periodo_invalido_da_400(string consulta)
    {
        var c = await Act12.ClienteConPerfil(api);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/progreso" + consulta)).StatusCode);
    }

    [Fact]
    public async Task Periodo_de_mas_de_92_dias_da_400()
    {
        var c = await Act12.ClienteConPerfil(api);
        var hasta = FabricaApi.Hoy;
        var desde = hasta.AddDays(-92);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.GetAsync($"/api/progreso?desde={Act12.Fecha(desde)}&hasta={Act12.Fecha(hasta)}")).StatusCode);
    }
}
