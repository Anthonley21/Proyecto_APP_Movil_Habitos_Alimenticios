using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-09.2 · Condiciones de salud sin regla (hipoglucemia, hipotensión): se registran con la indicación del médico,
/// salen en el perfil y en "mis datos", y generan avisos, pero el menú no cambia.
/// Que se borren con la cuenta (cascada) se prueba en el modelo y en PostgreSQL: InMemory no aplica las cascadas.
/// </summary>
public class CondicionesTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private static object Perfil(bool hipertension = false, params object[] condiciones) => new
    {
        sexo = "F",
        edad = 30,
        estaturaCm = 160m,
        pesoKg = 70m,
        nivelActividad = "ligero",
        objetivo = "bajar",
        tieneDiabetes = false,
        tieneHipertension = hipertension,
        alergenoIds = new[] { 2 },
        condiciones,
    };

    private static object Condicion(int id, string? indicacion = null) => new { condicionId = id, indicacionMedica = indicacion };

    [Fact]
    public async Task El_catalogo_tiene_hipoglucemia_e_hipotension_y_no_adaptan_el_menu()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var lista = await c.GetFromJsonAsync<JsonElement>("/api/condiciones");
        var claves = lista.EnumerateArray().Select(x => x.GetProperty("clave").GetString()).ToList();
        Assert.Equal(["hipoglucemia", "hipotension"], claves);
        Assert.All(lista.EnumerateArray(), x => Assert.False(x.GetProperty("adaptaMenu").GetBoolean()));
    }

    [Fact]
    public async Task Se_guardan_con_la_indicacion_del_medico_y_salen_en_mis_datos()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var r = await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1, "  Comer   cada 3 horas ")));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);

        var perfil = await c.GetFromJsonAsync<JsonElement>("/api/perfil");
        var cond = Assert.Single(perfil.GetProperty("condiciones").EnumerateArray().ToList());
        Assert.Equal("hipoglucemia", cond.GetProperty("clave").GetString());
        Assert.Equal("Comer cada 3 horas", cond.GetProperty("indicacionMedica").GetString());
        Assert.Equal(Act12.Fecha(FabricaApi.Hoy), cond.GetProperty("registradaEn").GetString());

        var misDatos = await c.GetFromJsonAsync<JsonElement>("/api/cuenta/mis-datos");
        Assert.Single(misDatos.GetProperty("perfil").GetProperty("condiciones").EnumerateArray());
    }

    [Fact]
    public async Task Put_reemplaza_las_condiciones_y_una_indicacion_vacia_queda_null()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1, "Comer cada 3 horas"), Condicion(2)));

        var put = await c.PutAsJsonAsync("/api/perfil", Perfil(false, Condicion(1, "   ")));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var cond = Assert.Single((await put.Json()).GetProperty("condiciones").EnumerateArray().ToList());
        Assert.Equal(1, cond.GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Null, cond.GetProperty("indicacionMedica").ValueKind);

        // Sin "condiciones" = ninguna
        var sinNada = await c.PutAsJsonAsync("/api/perfil", FabricaApi.PerfilDelPlan(FabricaApi.Hoy));
        Assert.Empty((await sinNada.Json()).GetProperty("condiciones").EnumerateArray());
    }

    [Fact]
    public async Task Hipotension_con_hipertension_da_400()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        var r = await c.PostAsJsonAsync("/api/perfil", Perfil(true, Condicion(2)));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errores = (await r.Json()).GetProperty("errors").EnumerateObject()
            .SelectMany(e => e.Value.EnumerateArray().Select(x => x.GetString()!)).ToList();
        Assert.Contains(errores, e => e.Contains("hipertensión e hipotensión"));

        // Hipoglucemia sí puede ir con hipertensión
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/perfil", Perfil(true, Condicion(1)))).StatusCode);
    }

    [Theory]
    [InlineData(99)]   // no existe
    [InlineData(0)]    // fuera de rango
    public async Task Una_condicion_que_no_existe_da_400(int id)
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(id)))).StatusCode);
    }

    [Fact]
    public async Task Repetida_o_con_indicacion_muy_larga_da_400()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1), Condicion(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1, new string('x', 301))))).StatusCode);
    }

    [Fact]
    public async Task El_menu_muestra_los_avisos_pero_las_alternativas_no_cambian()
    {
        var sin = await Act12.ClienteConPerfil(api);
        var (con, _, _) = await api.ClienteAutenticado();
        (await con.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1), Condicion(2, "Tomar más líquidos")))).EnsureSuccessStatusCode();

        var menuSin = await (await sin.GetAsync("/api/recomendaciones/menu")).Json();
        var menuCon = await (await con.GetAsync("/api/recomendaciones/menu")).Json();

        Assert.Empty(menuSin.Lista("avisosSalud"));
        var codigos = menuCon.Lista("avisosSalud").Select(a => a.Txt("codigo")).ToList();
        Assert.Equal(["hipoglucemia", "hipotension", "hipotension_indicacion"], codigos);
        Assert.Contains("Tomar más líquidos", menuCon.Lista("avisosSalud")[2].Txt("texto"));

        static IEnumerable<string> Ids(JsonElement menu) => menu.Lista("comidas")
            .SelectMany(c => c.Lista("alternativas").Select(a => $"{c.Txt("comida")}:{a.Txt("tipo")}:{a.GetProperty("id").GetInt32()}"));
        Assert.Equal(Ids(menuSin), Ids(menuCon));
    }

    [Fact]
    public async Task El_progreso_con_hipoglucemia_recuerda_las_comidas_sin_registro()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        (await c.PostAsJsonAsync("/api/perfil", Perfil(false, Condicion(1)))).EnsureSuccessStatusCode();

        var dia = await (await c.GetAsync("/api/progreso/dia")).Json();
        var aviso = Assert.Single(dia.Lista("avisosSalud"));
        Assert.Equal("hipoglucemia_comidas", aviso.Txt("codigo"));
        Assert.EndsWith("Aún no registras: desayuno, almuerzo, merienda y cena.", aviso.Txt("texto"));
    }
}
