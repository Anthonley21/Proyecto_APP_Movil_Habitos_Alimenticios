using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-16 · Campo de foto de los alimentos (tabla Alimentos: ImagenUrl, ImagenCredito, ImagenFuenteUrl). Por ahora las
/// columnas van vacías (las fotos se cargan después); las pruebas valen con las columnas vacías y llenas.
/// </summary>
public class ImagenesAlimentosTests
{
    private static CatalogoMotor Cat => CatalogoCsv.Real;

    private static AlimentoMotor Arroz => Cat.Alimento(1)!;

    [Fact]
    public void Un_alimento_con_foto_lleva_la_foto_el_credito_y_el_icono_de_su_grupo()
    {
        var a = Arroz with
        {
            Foto = new FotoAlimento("https://upload.wikimedia.org/wikipedia/commons/thumb/a/ab/Arroz.jpg/320px-Arroz.jpg",
                "Autor · CC BY-SA 4.0 · Wikimedia Commons", "https://commons.wikimedia.org/wiki/File:Arroz.jpg"),
        };
        var i = Imagenes.DeAlimento(a);
        Assert.Equal(Imagenes.Foto, i.Tipo);
        Assert.Equal("cereales", i.Icono);
        Assert.StartsWith("https://upload.wikimedia.org/", i.Url);
        Assert.Equal("Autor · CC BY-SA 4.0 · Wikimedia Commons", i.Fuente);
        Assert.Equal("https://commons.wikimedia.org/wiki/File:Arroz.jpg", i.FuenteUrl);
    }

    [Theory]
    [InlineData("http://upload.wikimedia.org/foto.jpg", "Autor · CC0")]    // sin https
    [InlineData("/wiki/foto.jpg", "Autor · CC0")]                          // dirección incompleta
    [InlineData("https://upload.wikimedia.org/foto.jpg", "")]             // sin crédito
    public void Sin_una_foto_valida_lleva_el_icono(string url, string credito)
    {
        var i = Imagenes.DeAlimento(Arroz with { Foto = new FotoAlimento(url, credito, null) });
        Assert.Equal(Imagenes.Icono, i.Tipo);
        Assert.Equal("cereales", i.Icono);
        Assert.Null(i.Url);
        Assert.Null(i.Fuente);
    }

    [Fact]
    public void Sin_foto_o_sin_alimento_lleva_el_icono()
    {
        Assert.Equal(Imagenes.Icono, Imagenes.DeAlimento(Arroz with { Foto = null }).Tipo);
        Assert.Equal("frutas", Imagenes.DeAlimento(null, "FRU").Icono);
        Assert.Equal("otros", Imagenes.DeAlimento(null).Icono);
    }

    [Fact]
    public void Un_candidato_alimento_o_combinacion_usa_la_foto_de_su_alimento_base()
    {
        var con = Arroz with { Foto = new FotoAlimento("https://upload.wikimedia.org/a.jpg", "Autor · CC0 · Wikimedia Commons", null) };
        var cat = CatalogoConAlimento(con);

        var cAlimento = new Candidato(TipoCandidato.Alimento, con.Id, con.Nombre, con.Grupo, 1, "1 taza", 160,
            200, 4, 45, 0.5, null, null, null, 0, false, []);
        Assert.Equal(Imagenes.Foto, Imagenes.De(cAlimento, cat).Tipo);

        var parte = new Componente(con.Id, con.Nombre, con.Grupo, 1, "1 taza", 160, 200);
        var otra = cat.Alimentos.First(a => a.Id != con.Id);
        var cCombo = new Candidato(TipoCandidato.Combinacion, con.Id * 10_000 + otra.Id, "Arroz + otra", con.Grupo, 1, "", 300,
            350, 8, 60, 5, null, null, null, 0, false, [],
            [parte, new Componente(otra.Id, otra.Nombre, otra.Grupo, 1, "1", 100, 150)]);
        var i = Imagenes.De(cCombo, cat);
        Assert.Equal(Imagenes.Foto, i.Tipo);
        Assert.Equal("https://upload.wikimedia.org/a.jpg", i.Url);
    }

    [Fact]
    public void Las_fotos_del_catalogo_son_https_de_fuentes_libres_y_tienen_credito()
    {
        // fuentes con licencia libre previstas: Wikipedia/Wikimedia Commons, Open Food Facts y Pexels
        string[] hosts = ["upload.wikimedia.org", "images.openfoodfacts.org", "static.openfoodfacts.org", "images.pexels.com"];
        var conFoto = Cat.Alimentos.Where(a => a.Foto is not null).ToList();
        Assert.All(conFoto, a =>
        {
            Assert.StartsWith("https://", a.Foto!.Url);
            Assert.Contains(new Uri(a.Foto.Url).Host, hosts);
            Assert.False(string.IsNullOrWhiteSpace(a.Foto.Credito));
            Assert.True(a.Foto.Credito.Length <= 300);
            Assert.Equal(Imagenes.Foto, Imagenes.DeAlimento(a).Tipo);
        });
    }

    /// <summary>Un catálogo igual al real pero con ese alimento reemplazado.</summary>
    private static CatalogoMotor CatalogoConAlimento(AlimentoMotor a) => new()
    {
        Alimentos = Cat.Alimentos.Select(x => x.Id == a.Id ? a : x).ToList(),
        Platos = Cat.Platos,
        NombresAlergenos = Cat.NombresAlergenos,
        NombresGrupos = Cat.NombresGrupos,
    };
}
