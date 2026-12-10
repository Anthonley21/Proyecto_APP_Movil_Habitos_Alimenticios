using System.Text.Json;
using System.Text.RegularExpressions;

namespace NutriApp.Domain.Motor;

/// <summary>ACT-12 - 12.1 · Parámetros de las imágenes (parametros_motor.json, sección "imagenes").</summary>
public sealed class ParametrosImagenes
{
    /// <summary>Código de grupo (también los del motor: HUE, SAL, OTR) → nombre del ícono en la app</summary>
    public required IReadOnlyDictionary<string, string> IconosGrupo { get; init; }
    public required string IconoPredeterminado { get; init; }
    /// <summary>Sitios de los que se acepta la foto de un plato (host → nombre para el crédito)</summary>
    public required IReadOnlyDictionary<string, string> SitiosFoto { get; init; }

    public static ParametrosImagenes Predeterminados { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static ParametrosImagenes DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var i = doc.RootElement.GetProperty("imagenes");
        static Dictionary<string, string> Mapa(JsonElement e) =>
            e.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString()!, StringComparer.OrdinalIgnoreCase);
        var p = new ParametrosImagenes
        {
            IconosGrupo = Mapa(i.GetProperty("iconos_grupo")),
            IconoPredeterminado = i.GetProperty("icono_predeterminado").GetString()!,
            SitiosFoto = Mapa(i.GetProperty("sitios_foto")),
        };
        foreach (var icono in p.IconosGrupo.Values.Append(p.IconoPredeterminado))
            if (!Regex.IsMatch(icono, "^[a-z_]+$"))
                throw new InvalidOperationException($"imagenes: el ícono '{icono}' debe ser minúsculas y guion bajo (nombre de archivo).");
        return p;
    }
}

/// <summary>
/// ACT-12 - 12.1 · Qué imagen mostrar en una tarjeta.
/// </summary>
/// <param name="Tipo">"foto" o "icono"</param>
/// <param name="Icono">Siempre: el ícono del grupo (también para mostrar mientras carga la foto o si no carga)</param>
/// <param name="Url">Solo con foto</param>
/// <param name="Fuente">Solo con foto: el crédito (el sitio de la receta, o autor · licencia · sitio de la foto del alimento)</param>
/// <param name="FuenteUrl">Solo con foto: la página de la receta o de la foto</param>
public sealed record ImagenCatalogo(string Tipo, string Icono, string? Url, string? Fuente, string? FuenteUrl);

/// <summary>
/// ACT-12 - 12.1 · Imagen de un alimento, plato o combinación. ACT-16: los alimentos llevan su foto referencial si la
/// tienen (tabla Alimentos, Wikipedia con licencia libre); si no, el ícono de su grupo. Los platos usan la foto de su receta solo si es una dirección http(s) de un sitio conocido
/// (hay 2 recetas cuya "foto" es un marcador vacío de la página); si no, el ícono de su grupo.
/// </summary>
public static class Imagenes
{
    public const string Foto = "foto";
    public const string Icono = "icono";

    public static string IconoDe(string? grupo, ParametrosImagenes? parametros = null)
    {
        var p = parametros ?? ParametrosImagenes.Predeterminados;
        return grupo is not null && p.IconosGrupo.TryGetValue(grupo, out var i) ? i : p.IconoPredeterminado;
    }

    /// <param name="imagenUrl">Foto de la receta (solo platos)</param>
    /// <param name="recetaUrl">Página de la receta (solo platos)</param>
    public static ImagenCatalogo De(string? grupo, string? imagenUrl = null, string? recetaUrl = null,
        ParametrosImagenes? parametros = null)
    {
        var p = parametros ?? ParametrosImagenes.Predeterminados;
        var icono = IconoDe(grupo, p);
        if (imagenUrl is not null
            && Uri.TryCreate(imagenUrl.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && p.SitiosFoto.TryGetValue(uri.Host, out var sitio))
            return new ImagenCatalogo(Foto, icono, uri.ToString(), sitio, recetaUrl);
        return new ImagenCatalogo(Icono, icono, null, null, null);
    }

    /// <summary>
    /// ACT-16 · Imagen de un alimento: su foto si tiene una dirección https y crédito; si no, el ícono de su grupo.
    /// El ícono va siempre (para mostrarlo mientras carga la foto o si no carga).
    /// </summary>
    public static ImagenCatalogo DeAlimento(AlimentoMotor? a, string? grupo = null, ParametrosImagenes? parametros = null)
    {
        var icono = IconoDe(grupo ?? a?.Grupo, parametros);
        if (a?.Foto is { } f
            && Uri.TryCreate(f.Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            && !string.IsNullOrWhiteSpace(f.Credito))
            return new ImagenCatalogo(Foto, icono, uri.ToString(), f.Credito, f.FuenteUrl);
        return new ImagenCatalogo(Icono, icono, null, null, null);
    }

    /// <summary>Imagen de un candidato del motor (alimento, plato o combinación).</summary>
    public static ImagenCatalogo De(Candidato c, CatalogoMotor catalogo, ParametrosImagenes? parametros = null)
    {
        if (c.Tipo == TipoCandidato.Plato && catalogo.Plato(c.Id) is { } pl)
            return De(pl.GrupoPrincipal, pl.Datos?.ImagenUrl, pl.Datos?.Url, parametros);
        // alimento, o combinación: la foto de su base (el grupo de la tarjeta es el de la base)
        var id = c.Tipo == TipoCandidato.Combinacion && c.Componentes is { Count: > 0 } partes ? partes[0].Id : c.Id;
        return DeAlimento(catalogo.Alimento(id), c.Grupo, parametros);
    }
}
