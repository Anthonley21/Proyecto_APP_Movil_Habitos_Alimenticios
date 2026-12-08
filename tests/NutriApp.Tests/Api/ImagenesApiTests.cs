using System.Net.Http.Json;
using System.Text.Json;

namespace NutriApp.Tests.Api;

/// <summary>ACT-12 - 12.1 · Cada tarjeta trae "imagen": la foto de la receta o el ícono del grupo.</summary>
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
            if (a.Txt("tipo") == "plato" && i.Txt("tipo") == "foto")
            {
                Assert.StartsWith("https://", i.Txt("url"));
                Assert.Equal(i.Txt("url"), a.Txt("imagenUrl"));
                Assert.False(string.IsNullOrEmpty(i.Txt("fuente")));
            }
            else
            {
                Assert.Equal("icono", i.Txt("tipo"));
                Assert.Equal(JsonValueKind.Null, i.GetProperty("url").ValueKind);
            }
            // En las combinaciones, cada parte trae su ícono
            if (a.Txt("tipo") == "combinacion")
                Assert.All(a.Lista("componentes"), x => Assert.Equal("icono", x.GetProperty("imagen").Txt("tipo")));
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
    public async Task Los_alimentos_traen_el_icono_de_su_grupo()
    {
        var c = await Act12.ClienteConPerfil(api);
        var a = await c.GetFromJsonAsync<JsonElement>("/api/alimentos/1");
        Assert.Equal("icono", a.GetProperty("imagen").Txt("tipo"));
        Assert.Equal("cereales", a.GetProperty("imagen").Txt("icono"));

        var busqueda = await c.GetFromJsonAsync<JsonElement>("/api/alimentos?buscar=encebollado");
        var resultados = busqueda.Lista("resultados");
        Assert.NotEmpty(resultados);
        Assert.All(resultados, r => Assert.False(string.IsNullOrEmpty(r.GetProperty("imagen").Txt("icono"))));
        Assert.Contains(resultados, r => r.GetProperty("imagen").Txt("tipo") == "foto");
    }
}
