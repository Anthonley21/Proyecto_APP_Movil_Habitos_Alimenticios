using System.Net.Http.Json;
using System.Text.Json;

namespace NutriApp.Tests.Api;

/// <summary>
/// ACT-12 - 12.1 · Cada tarjeta trae "imagen": la foto de la receta o el ícono del grupo.
/// ACT-16 · Los alimentos (y las partes de una combinación) traen su foto si la tienen en la base; si no, el ícono.
/// "imagenUrl" sigue siendo solo la foto de un plato.
/// </summary>
public class ImagenesApiTests(FabricaApiConCatalogo api) : IClassFixture<FabricaApiConCatalogo>
{
    [Fact]
    public async Task Cada_alternativa_del_menu_trae_imagen_con_icono()
    {
        var c = await Act12.ClienteConPerfil(api);
        var menu = await (await c.GetAsync("/api/recomendaciones/menu")).Json();
        var todas = menu.Lista("comidas").SelectMany(x => x.Lista("alternativas")).ToList();
        Assert.NotEmpty(todas);
        foreach (var a in todas)
        {
            var i = a.GetProperty("imagen");
            Assert.False(string.IsNullOrEmpty(i.Txt("icono")));
            ImagenValida(i);
            if (a.Txt("tipo") == "plato" && i.Txt("tipo") == "foto")
                Assert.Equal(i.Txt("url"), a.Txt("imagenUrl"));
            else
                Assert.Equal(JsonValueKind.Null, a.GetProperty("imagenUrl").ValueKind);   // solo platos
            // En las combinaciones, cada parte trae su foto o su ícono
            if (a.Txt("tipo") == "combinacion")
                Assert.All(a.Lista("componentes"), x => ImagenValida(x.GetProperty("imagen")));
        }
    }

    /// <summary>Foto: https, con crédito. Ícono: sin dirección ni crédito.</summary>
    private static void ImagenValida(JsonElement i)
    {
        Assert.False(string.IsNullOrEmpty(i.Txt("icono")));
        if (i.Txt("tipo") == "foto")
        {
            Assert.StartsWith("https://", i.Txt("url"));
            Assert.False(string.IsNullOrEmpty(i.Txt("fuente")));
        }
        else
        {
            Assert.Equal("icono", i.Txt("tipo"));
            Assert.Equal(JsonValueKind.Null, i.GetProperty("url").ValueKind);
            Assert.Equal(JsonValueKind.Null, i.GetProperty("fuente").ValueKind);
        }
    }

    [Fact]
    public async Task Un_plato_con_foto_trae_el_credito_de_la_receta()
    {
        var c = await Act12.ClienteConPerfil(api);
        var p = await c.GetFromJsonAsync<JsonElement>("/api/platos/1");   // Sancocho de Res (Recetas Kwa)
        var i = p.GetProperty("imagen");
        Assert.Equal("foto", i.Txt("tipo"));
        Assert.Equal("Recetas Kwa", i.Txt("fuente"));
        Assert.Equal(p.Txt("url"), i.Txt("fuenteUrl"));
        Assert.Equal("carnes", i.Txt("icono"));
    }

    [Fact]
    public async Task Un_plato_con_el_marcador_vacio_de_la_pagina_trae_el_icono()
    {
        var c = await Act12.ClienteConPerfil(api);
        var p = await c.GetFromJsonAsync<JsonElement>("/api/platos/235");   // Vacío de ternera muy jugoso
        Assert.Equal("icono", p.GetProperty("imagen").Txt("tipo"));
        Assert.Equal(JsonValueKind.Null, p.GetProperty("imagenUrl").ValueKind);   // antes salía "data:image/svg+xml…"
    }

    [Fact]
    public async Task Los_alimentos_traen_su_foto_o_el_icono_de_su_grupo()
    {
        var c = await Act12.ClienteConPerfil(api);
        var a = await c.GetFromJsonAsync<JsonElement>("/api/alimentos/1");
        var i = a.GetProperty("imagen");
        Assert.Equal("cereales", i.Txt("icono"));            // el ícono va siempre
        ImagenValida(i);
        // ACT-16: lo mismo que dice la base (columna ImagenUrl de Alimentos)
        var esperado = NutriApp.Domain.Motor.Imagenes.DeAlimento(NutriApp.Tests.Motor.CatalogoCsv.Real.Alimento(1));
        Assert.Equal(esperado.Tipo, i.Txt("tipo"));
        if (esperado.Url is not null) Assert.Equal(esperado.Url, i.Txt("url"));

        var busqueda = await c.GetFromJsonAsync<JsonElement>("/api/alimentos?buscar=encebollado");
        var resultados = busqueda.Lista("resultados");
        Assert.NotEmpty(resultados);
        Assert.All(resultados, r => Assert.False(string.IsNullOrEmpty(r.GetProperty("imagen").Txt("icono"))));
        Assert.Contains(resultados, r => r.GetProperty("imagen").Txt("tipo") == "foto");
    }
}
