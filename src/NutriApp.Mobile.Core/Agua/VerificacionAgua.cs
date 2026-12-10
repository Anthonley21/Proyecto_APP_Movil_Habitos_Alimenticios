namespace NutriApp.Mobile.Core.Agua;

/// <summary>Una etiqueta que el reconocedor de imágenes encontró en la foto (en inglés, como la da ML Kit).</summary>
public sealed record EtiquetaImagen(string Texto, double Confianza);

/// <summary>
/// ACT-18 · Reconoce qué hay en una foto con un modelo YA ENTRENADO que corre en el teléfono (Android: Google ML Kit
/// Image Labeling, modelo base incluido en la app; sin internet, sin clave y sin entrenar nada).
/// </summary>
public interface IReconocedorEnvase
{
    /// <summary>false donde no hay modelo (Windows, pruebas): la app lo avisa y no registra nada.</summary>
    bool Disponible { get; }

    Task<IReadOnlyList<EtiquetaImagen>> EtiquetarAsync(Stream foto, CancellationToken ct = default);
}

/// <summary>ACT-18 · Toma la foto del envase (cámara) o la elige de la galería. null: la persona canceló.</summary>
public interface ICamaraAgua
{
    bool PuedeTomarFoto { get; }
    Task<Stream?> TomarFotoAsync();
    Task<Stream?> ElegirFotoAsync();
}

/// <summary>Qué se concluyó de la foto.</summary>
public sealed record ResultadoEnvase(bool Reconocido, string? Envase, string? Etiqueta, double Confianza)
{
    /// <summary>Si se rechazó porque se vio otra bebida: cuál («café», «jugo»…).</summary>
    public string? OtraBebida { get; init; }
}

/// <summary>
/// ACT-18 · Registro de agua verificado con foto.
///
/// La foto solo sirve para VERIFICAR que la persona tiene un envase con agua (vaso, taza o botella): no se mide
/// cuánta agua hay. Cada verificación suma la cantidad estándar de un vaso, <see cref="MlPorVaso"/> = 250 ml:
///   • Guías Alimentarias del Ecuador (MSP–FAO): «Tomemos 8 vasos de agua segura» al día.
///   • EFSA (2010): 2,0 L/día adecuados para mujeres → 2.000 ml ÷ 8 vasos = 250 ml por vaso.
///   • 250 ml es también la «taza métrica» (NIST SP 430).
/// Estimar el volumen exacto por foto da errores grandes (MAPE ≈ 28 % con redes entrenadas para eso), por eso se usa
/// el promedio estándar y a la persona solo se le dice que se verificó que tomó agua.
/// </summary>
public static class VerificacionAgua
{
    public const int MlPorVaso = 250;

    /// <summary>Modelo que reconoce el envase (se guarda con la huella de la foto, para auditar).</summary>
    public const string ModeloAnalisis = "ML Kit · MobileNetV2 (631 clases)";
    public const double ConfianzaMinima = 0.35;

    /// <summary>
    /// Etiquetas de ENVASE que cuentan, con su nombre en español. Son clases del modelo que va en la app
    /// (modelo_envases.tflite: MobileNetV2 de los ejemplos oficiales de ML Kit, 631 clases): Water bottle, Bottle,
    /// cup, Tumbler, Mug, Coffee cup, Teacup, Measuring cup, Pitcher, Wine glass.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Envases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Cup"] = "un vaso o taza",
        ["Mug"] = "una taza",
        ["Coffee cup"] = "una taza",
        ["Glass"] = "un vaso",
        ["Drinking glass"] = "un vaso",
        ["Tumbler"] = "un vaso",
        ["Wine glass"] = "una copa",
        ["Bottle"] = "una botella",
        ["Water bottle"] = "una botella de agua",
        ["Teacup"] = "una taza",
        ["Measuring cup"] = "un vaso medidor",
        ["Pitcher"] = "una jarra",
        ["Drinkware"] = "un envase para beber",
    };

    /// <summary>
    /// Etiquetas que indican que lo que hay NO es agua (en el modelo de la app: Juice, Milk, Beer, Cocktail,
    /// Wine bottle). Si alguna aparece con confianza suficiente, la foto se rechaza aunque se vea el envase.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> NoEsAgua = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Juice"] = "jugo",
        ["Cola"] = "gaseosa",
        ["Soft drink"] = "gaseosa",
        ["Coffee"] = "café",
        ["Cappuccino"] = "café",
        ["Espresso"] = "café",
        ["Tea"] = "té",
        ["Milk"] = "leche",
        ["Alcohol"] = "una bebida alcohólica",
        ["Beer"] = "cerveza",
        ["Wine"] = "vino",
        ["Wine bottle"] = "vino",
        ["Cocktail"] = "un cóctel",
    };

    /// <summary>
    /// La etiqueta de envase con más confianza, si llega al mínimo y si el modelo no vio otra bebida (jugo, café,
    /// gaseosa…). Límite honesto: un modelo de imágenes no distingue agua de otro líquido transparente.
    /// </summary>
    public static ResultadoEnvase Evaluar(IEnumerable<EtiquetaImagen> etiquetas)
    {
        var lista = etiquetas.ToList();
        var otra = lista
            .Where(e => NoEsAgua.ContainsKey(e.Texto.Trim()) && e.Confianza >= ConfianzaMinima)
            .OrderByDescending(e => e.Confianza)
            .FirstOrDefault();
        if (otra is not null)
            return new ResultadoEnvase(false, null, otra.Texto.Trim(), otra.Confianza) { OtraBebida = NoEsAgua[otra.Texto.Trim()] };

        var mejor = lista
            .Where(e => Envases.ContainsKey(e.Texto.Trim()) && e.Confianza >= ConfianzaMinima)
            .OrderByDescending(e => e.Confianza)
            .FirstOrDefault();
        return mejor is null
            ? new ResultadoEnvase(false, null, null, 0)
            : new ResultadoEnvase(true, Envases[mejor.Texto.Trim()], mejor.Texto.Trim(), mejor.Confianza);
    }

    /// <summary>Cuántos vasos equivalen a estos ml (lo de antes, registrado a mano en ml, también cuenta).</summary>
    public static int Vasos(int ml) => ml <= 0 ? 0 : (int)Math.Max(1, Math.Round(ml / (double)MlPorVaso, MidpointRounding.AwayFromZero));

    /// <summary>La meta del día en vasos (1.600 ml → 7 vasos; se redondea hacia arriba para no quedarse corto).</summary>
    public static int MetaVasos(int metaMl) => metaMl <= 0 ? 0 : (int)Math.Ceiling(metaMl / (double)MlPorVaso);

    public static string TextoVasos(int vasos) => vasos == 1 ? "1 vaso" : $"{vasos} vasos";

    /// <summary>«Toma 500 ml de agua…» → «Toma 2 vasos de agua…»: en la app el agua nunca se muestra en ml.</summary>
    public static string SinMl(string texto) =>
        System.Text.RegularExpressions.Regex.Replace(texto, @"(\d+)\s*ml\b",
            m => TextoVasos(Vasos(int.Parse(m.Groups[1].Value))));

    /// <summary>
    /// Junta las etiquetas de varios recortes de la misma foto: por cada etiqueta queda la confianza más alta.
    /// (El reconocedor mira la foto entera y recortes del centro, porque el envase suele ocupar poco espacio.)
    /// </summary>
    public static IReadOnlyList<EtiquetaImagen> Combinar(IEnumerable<IEnumerable<EtiquetaImagen>> recortes) =>
        recortes.SelectMany(r => r)
            .GroupBy(e => e.Texto.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new EtiquetaImagen(g.Key, g.Max(e => e.Confianza)))
            .OrderByDescending(e => e.Confianza)
            .ToList();
}
