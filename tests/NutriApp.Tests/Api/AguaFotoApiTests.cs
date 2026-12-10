using System.Net;
using System.Net.Http.Json;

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
}
