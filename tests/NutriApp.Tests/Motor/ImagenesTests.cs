using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-12 - 12.1 · Imágenes: los alimentos llevan el ícono de su grupo; los platos, la foto de su receta (con crédito)
/// o, si no tiene una válida, el ícono de su grupo.
/// </summary>
public class ImagenesTests
{
    private static CatalogoMotor Cat => CatalogoCsv.Real;

    [Fact]
    public void Cada_grupo_tiene_su_icono()
    {
        var grupos = CatalogoCsv.Leer(Path.Combine(CatalogoCsv.BuscarCarpeta(), "GruposAlimento.csv"))
            .Select(g => g["Codigo"]).Concat(["HUE", "SAL", CatalogoMotor.GrupoOtros]).ToList();
        var p = ParametrosImagenes.Predeterminados;
        Assert.Equal(14, grupos.Count);
        Assert.All(grupos, g => Assert.True(p.IconosGrupo.ContainsKey(g), $"Falta el ícono del grupo {g}"));
        // Iconos distintos: cada grupo se reconoce
        Assert.Equal(grupos.Count, grupos.Select(g => p.IconosGrupo[g]).Distinct().Count());
    }

    [Fact]
    public void Un_alimento_lleva_el_icono_de_su_grupo_y_ninguna_foto()
    {
        var i = Imagenes.De("FRU");
        Assert.Equal(Imagenes.Icono, i.Tipo);
        Assert.Equal("frutas", i.Icono);
        Assert.Null(i.Url);
        Assert.Null(i.Fuente);
        Assert.Equal("otros", Imagenes.De("XYZ").Icono);   // grupo desconocido
        Assert.Equal("otros", Imagenes.De(null).Icono);
        Assert.Equal(Imagenes.Icono, Imagenes.De("CAR", null, null).Tipo);   // plato sin foto
    }

    [Fact]
    public void Un_plato_con_foto_de_un_sitio_conocido_lleva_foto_y_credito()
    {
        var i = Imagenes.De("PES", "https://recetaskwa.com/wp-content/uploads/2025/04/Sopa-de-cangrejo.png",
            "https://recetaskwa.com/sopa-de-cangrejo/");
        Assert.Equal(Imagenes.Foto, i.Tipo);
        Assert.Equal("pescados", i.Icono);   // el ícono va siempre (mientras carga o si falla)
        Assert.Equal("Recetas Kwa", i.Fuente);
        Assert.Equal("https://recetaskwa.com/sopa-de-cangrejo/", i.FuenteUrl);
    }

    [Theory]
    [InlineData("data:image/svg+xml,%3Csvg%20xmlns='http://www.w3.org/2000/svg'%3E%3C/svg%3E")]   // marcador vacío de la página
    [InlineData("https://otro-sitio.com/foto.png")]   // sitio no conocido
    [InlineData("/wp-content/uploads/foto.png")]      // dirección incompleta
    [InlineData("")]
    [InlineData("   ")]
    public void Sin_una_foto_valida_el_plato_lleva_el_icono(string? url)
    {
        var i = Imagenes.De("CAR", url, "https://www.recetasdesbieta.com/x/");
        Assert.Equal(Imagenes.Icono, i.Tipo);
        Assert.Equal("carnes", i.Icono);
        Assert.Null(i.Url);
        Assert.Null(i.FuenteUrl);
    }

    [Fact]
    public void En_el_catalogo_469_platos_tienen_foto_y_los_alimentos_ninguno()
    {
        var platos = Cat.Platos.Select(p => Imagenes.De(p.GrupoPrincipal, p.Datos?.ImagenUrl, p.Datos?.Url)).ToList();
        Assert.Equal(469, platos.Count(i => i.Tipo == Imagenes.Foto));
        // Los 2 sin foto son las recetas con el marcador vacío de la página (Vacío de ternera, Tartar de bonito)
        var sinFoto = Cat.Platos.Where(p => Imagenes.De(p.GrupoPrincipal, p.Datos?.ImagenUrl).Tipo == Imagenes.Icono)
            .Select(p => p.Id).Order();
        Assert.Equal("235,449", string.Join(",", sinFoto));

        Assert.All(Cat.Alimentos, a => Assert.Equal(Imagenes.Icono, Imagenes.De(a.Grupo).Tipo));
        // Todo alimento tiene un ícono de su grupo (ninguno cae en "otros")
        Assert.DoesNotContain(Cat.Alimentos, a => Imagenes.De(a.Grupo).Icono == "otros");
    }

    [Fact]
    public void Un_candidato_usa_su_plato_o_su_grupo()
    {
        var plato = Cat.Platos.First(p => p.Id == 1);
        var cPlato = new Candidato(TipoCandidato.Plato, plato.Id, plato.Nombre, plato.GrupoPrincipal, 1, "1 porción", 100,
            100, 5, 10, 3, null, null, null, 0, false, []);
        Assert.Equal(Imagenes.De(plato.GrupoPrincipal, plato.Datos?.ImagenUrl, plato.Datos?.Url), Imagenes.De(cPlato, Cat));

        // Una combinación (desayuno) lleva el ícono del grupo de la base
        var combo = new Candidato(TipoCandidato.Combinacion, 10_0020, "Huevo + Naranja", "HUE", 1, "", 200,
            300, 15, 40, 10, null, null, null, 0, false, []);
        var i = Imagenes.De(combo, Cat);
        Assert.Equal(Imagenes.Icono, i.Tipo);
        Assert.Equal("huevos", i.Icono);
    }

    [Fact]
    public void Un_icono_con_mayusculas_o_espacios_se_rechaza()
    {
        var ruta = Path.Combine(Directory.GetParent(CatalogoCsv.BuscarCarpeta())!.Parent!.FullName,
            "src", "NutriApp.Domain", "Motor", "parametros_motor.json");
        var json = File.ReadAllText(ruta).Replace("\"FRU\": \"frutas\"", "\"FRU\": \"Frutas frescas\"");
        Assert.Contains("Frutas frescas", json);
        Assert.Throws<InvalidOperationException>(() => ParametrosImagenes.DesdeJson(json));
    }
}
