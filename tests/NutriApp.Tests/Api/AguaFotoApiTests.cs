using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-18 · Registro de agua verificado con foto: la app reconoce el envase en el teléfono y envía la cantidad
/// estándar de un vaso (250 ml) con VerificadoConFoto = true. Queda confirmado y con origen "foto".
/// </summary>
public class AguaFotoApiTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    private async Task<HttpClient> Cliente()
    {
        var (c, _, _) = await api.ClienteAutenticado();
        (await c.PostAsJsonAsync("/api/perfil", FabricaApi.PerfilDelPlan(FabricaApi.Hoy))).EnsureSuccessStatusCode();
        return c;
    }

    [Fact]
    public async Task Un_vaso_verificado_con_foto_suma_250_ml_con_origen_foto()
    {
        var c = await Cliente();
        var r = await c.PostAsJsonAsync("/api/agua", new { cantidadMl = 250, verificadoConFoto = true });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var reg = await r.Json();
        Assert.Equal("foto", reg.Txt("origen"));
        Assert.Equal("confirmado", reg.Txt("estado"));

        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(250, dia.GetProperty("consumidoMl").GetInt32());
    }

    [Fact]
    public async Task Sin_la_marca_sigue_siendo_manual()
    {
        var c = await Cliente();
        var reg = await (await c.PostAsJsonAsync("/api/agua", new { cantidadMl = 250 })).Json();
        Assert.Equal("manual", reg.Txt("origen"));
    }

    // ---------- ACT-19 · La misma foto no cuenta dos veces; una foto que no es de hoy, tampoco

    private static string Sha(char c) => new(c, 64);

    private static object ConFoto(string sha, DateTimeOffset? tomada, long? perceptual = null) => new
    {
        cantidadMl = 250, verificadoConFoto = true,
        foto = new { sha256 = sha, hashPerceptual = perceptual, fechaToma = tomada, anchoPx = 1080, altoPx = 1920,
                     tamanoBytes = 250_000, confianza = 0.97m, modeloAnalisis = "ML Kit · MobileNetV2 (631 clases)" },
    };

    [Fact]
    public async Task La_misma_foto_dos_veces_se_rechaza()
    {
        var c = await Cliente();
        var ahora = DateTimeOffset.Now.AddMinutes(-1);
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('a'), ahora))).StatusCode);

        var otra = await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('a'), ahora.AddSeconds(-30)));
        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
        Assert.Contains("Ya usaste esta foto", (await otra.Json()).Txt("detail"));

        var dia = await (await c.GetAsync("/api/agua")).Json();
        Assert.Equal(250, dia.GetProperty("consumidoMl").GetInt32());   // solo cuenta una vez
    }

    [Fact]
    public async Task Otra_foto_con_la_misma_fecha_de_toma_se_rechaza()
    {
        var c = await Cliente();
        var tomada = DateTimeOffset.Now.AddMinutes(-2);
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('b'), tomada))).StatusCode);
        // la misma foto recomprimida: otro archivo, mismo instante de toma
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('c'), tomada))).StatusCode);
    }

    [Fact]
    public async Task Sin_fecha_una_imagen_casi_igual_se_rechaza_y_una_distinta_no()
    {
        var c = await Cliente();
        const long imagen = 0x5A5A_1234_F0F0_0F0FL;
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('d'), null, imagen))).StatusCode);
        // captura de la misma imagen: 2 bits distintos
        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('e'), null, imagen ^ 0b101))).StatusCode);
        // otra imagen: muchos bits distintos
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('f'), null, ~imagen))).StatusCode);
    }

    [Fact]
    public async Task Dos_fotos_reales_parecidas_del_mismo_vaso_si_cuentan()
    {
        var c = await Cliente();
        const long imagen = 0x1111_2222_3333_4444L;
        var t = DateTimeOffset.Now.AddMinutes(-60);
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('1'), t, imagen))).StatusCode);
        // otra foto (otro instante de toma) del mismo vaso en la misma mesa: el hash perceptual casi igual no la bloquea
        Assert.Equal(HttpStatusCode.Created, (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('2'), t.AddMinutes(45), imagen ^ 1))).StatusCode);
    }

    [Fact]
    public async Task Una_foto_de_ayer_no_cuenta()
    {
        var c = await Cliente();
        var r = await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('9'), DateTimeOffset.Now.AddDays(-1)));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("no es de hoy", (await r.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task La_huella_queda_guardada_con_el_registro()
    {
        var c = await Cliente();
        var reg = await (await c.PostAsJsonAsync("/api/agua", ConFoto(Sha('7'), DateTimeOffset.Now.AddMinutes(-3)))).Json();
        Assert.Equal("foto", reg.Txt("origen"));
        using var alcance = api.Services.CreateScope();
        var db = alcance.ServiceProvider.GetRequiredService<NutriApp.Infrastructure.Persistencia.NutriAppDbContext>();
        var foto = Assert.Single(db.FotosAgua.Where(f => f.RegistroAguaId == reg.GetProperty("id").GetInt32()));
        Assert.Equal(32, foto.HashSha256.Length);
        Assert.Equal(0.97m, foto.Confianza);
        Assert.True(foto.EsAgua);
    }
}
