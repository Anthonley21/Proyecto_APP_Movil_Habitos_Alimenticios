using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NutriApp.Tests.Api;

/// <summary>ACT-15 · La rotación desde la API: lo elegido en los días anteriores baja de puesto en el menú de hoy.</summary>
public class RotacionMenuApiTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static string F(DateOnly d) => Act12.Fecha(d);

    private static async Task<JsonElement> Comida(HttpClient c, string comida, DateOnly dia)
    {
        var menu = await (await c.GetAsync($"/api/recomendaciones/menu?fecha={F(dia)}")).Json();
        return menu.Lista("comidas").Single(x => x.Txt("comida") == comida);
    }

    private static (string Tipo, int Id) Clave(JsonElement a) => (a.Txt("tipo"), a.GetProperty("id").GetInt32());

    private static Task<HttpResponseMessage> Elegir(HttpClient c, string comida, JsonElement alt, DateOnly dia) =>
        c.PostAsJsonAsync("/api/recomendaciones/elegir",
            new { fecha = F(dia), comida, tipo = alt.Txt("tipo"), id = alt.GetProperty("id").GetInt32() });

    [Fact]
    public async Task Lo_elegido_ayer_no_vuelve_hoy_y_el_menu_de_ayer_no_cambia()
    {
        var c = await Act12.ClienteConPerfil(api);
        var hoy = FabricaApi.Hoy;
        var ayer = hoy.AddDays(-1);

        var deAyer = await Comida(c, "almuerzo", ayer);
        var primera = deAyer.Lista("alternativas")[0];
        Assert.Equal(HttpStatusCode.Created, (await Elegir(c, "almuerzo", primera, ayer)).StatusCode);

        // Ayer: la misma lista, con la elegida marcada
        var ayerOtraVez = await Comida(c, "almuerzo", ayer);
        Assert.Equal(deAyer.Lista("alternativas").Select(Clave), ayerOtraVez.Lista("alternativas").Select(Clave));
        Assert.Equal(Clave(primera), (ayerOtraVez.GetProperty("elegida").Txt("tipo"), ayerOtraVez.GetProperty("elegida").GetProperty("id").GetInt32()));

        // Hoy: ya no está (hay opciones de sobra) y la que era segunda sigue en el menú
        var deHoy = await Comida(c, "almuerzo", hoy);
        var alternativas = deHoy.Lista("alternativas");
        Assert.DoesNotContain(Clave(primera), alternativas.Select(Clave));
        Assert.InRange(alternativas.Count, 3, 5);
        Assert.Contains(Clave(deAyer.Lista("alternativas")[1]), alternativas.Select(Clave));
        Assert.All(alternativas, a => Assert.Equal(JsonValueKind.Null, a.GetProperty("elegidaHaceDias").ValueKind));

        // Las otras comidas no cambian
        var cenaAyer = await Comida(c, "cena", ayer);
        var cenaHoy = await Comida(c, "cena", hoy);
        Assert.Equal(cenaAyer.Lista("alternativas").Select(Clave), cenaHoy.Lista("alternativas").Select(Clave));
    }

    [Fact]
    public async Task Hace_8_dias_ya_no_cuenta()
    {
        var c = await Act12.ClienteConPerfil(api);
        var hoy = FabricaApi.Hoy;
        var hace8 = hoy.AddDays(-8);

        var antes = await Comida(c, "almuerzo", hace8);
        var primera = antes.Lista("alternativas")[0];
        Assert.Equal(HttpStatusCode.Created, (await Elegir(c, "almuerzo", primera, hace8)).StatusCode);

        var deHoy = await Comida(c, "almuerzo", hoy);
        Assert.Equal(Clave(primera), Clave(deHoy.Lista("alternativas")[0]));
    }

    [Fact]
    public async Task Las_alternativas_de_hoy_tambien_rotan()
    {
        var c = await Act12.ClienteConPerfil(api);
        var ayer = FabricaApi.Hoy.AddDays(-1);
        var primera = (await Comida(c, "cena", ayer)).Lista("alternativas")[0];
        (await Elegir(c, "cena", primera, ayer)).EnsureSuccessStatusCode();

        var json = await (await c.GetAsync("/api/recomendaciones/alternativas?comida=cena")).Json();
        Assert.DoesNotContain(Clave(primera), json.Lista("comidas")[0].Lista("alternativas").Select(Clave));
    }
}
