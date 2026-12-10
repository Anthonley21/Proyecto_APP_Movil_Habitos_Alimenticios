using NutriApp.Domain.Entidades;

namespace NutriApp.Domain.Motor;

/// <summary>ACT-16 · Foto referencial de un alimento (tabla Alimentos: ImagenUrl, ImagenCredito, ImagenFuenteUrl).</summary>
public sealed record FotoAlimento(string Url, string Credito, string? FuenteUrl);

/// <summary>
/// ACT-10 · Un alimento tal como lo usa el motor: valores por 100 g (o 100 ml), su porción típica,
/// sus alérgenos y las comidas en las que puede ir.
/// </summary>
public sealed record AlimentoMotor(
    int Id, string Nombre, string GrupoCodigo, string UnidadBase,
    double KcalPor100, double ProteinaPor100, double CarbohidratosPor100, double GrasaPor100,
    double? AzucaresPor100, double? SodioMgPor100, int? IndiceGlucemico, string CategoriaIG,
    bool EsProductoDeMarca, bool AptoMotor,
    string PorcionDescripcion, double PorcionGramos,
    IReadOnlySet<int> Alergenos, IReadOnlySet<int> TiposComida,
    string? GrupoMotor = null,
    FotoAlimento? Foto = null)
{
    public bool EsLiquido => UnidadBase.Contains("ml", StringComparison.OrdinalIgnoreCase);

    /// <summary>ACT-11 · Se toma como bebida: por 100 ml o su porción es un vaso (la leche y la bebida de soya están por 100 g).</summary>
    public bool EsBebida => EsLiquido || PorcionDescripcion.Contains("vaso", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// ACT-11 · Grupo para la variedad: el de la tabla (GrupoCodigo), salvo las reasignaciones de parametros_motor.json
    /// (huevos → HUE, aceites que estaban en Bebidas → GRA, etc.). GrupoCodigo se mantiene para las reglas del filtro.
    /// </summary>
    public string Grupo => GrupoMotor ?? GrupoCodigo;
}

/// <summary>
/// ACT-10 · Un plato tal como lo usa el motor: valores por porción y alérgenos derivados de sus ingredientes.
/// ACT-11 · GrupoPrincipal: el grupo de alimentos que más proteína aporta al plato (Seco de carne → CAR,
/// Encebollado → PES); si la proteína es menos del 10 % de su energía (postres, panes), el que más energía aporta
/// sin contar la grasa de cocina (aceite, mantequilla).
/// Sirve para no repetir grupo entre las alternativas de una comida.
/// </summary>
public sealed record PlatoMotor(
    int Id, string Nombre, bool EsEcuatoriana, string Clasificacion, string CalidadNutricional, bool Revisar,
    double? PorcionG, double? KcalPorcion, double? ProteinaGPorcion, double? CarbohidratosGPorcion, double? GrasaGPorcion,
    double? AzucaresGPorcion, double? SodioMgPorcion, int? IndiceGlucemico,
    IReadOnlySet<int> Alergenos, IReadOnlySet<int> TiposComida,
    string GrupoPrincipal = CatalogoMotor.GrupoOtros,
    DatosPlato? Datos = null)
{
    /// <summary>Valor por 100 g a partir del valor por porción (para comparar con los umbrales del semáforo).</summary>
    public double? Por100g(double? valorPorcion) =>
        valorPorcion is null || PorcionG is null or <= 0 ? null : valorPorcion.Value / PorcionG.Value * 100;
}

/// <summary>
/// ACT-12 · Datos de un plato para mostrarlo (no los usa el motor): origen, tiempo, dificultad, enlaces e ingredientes.
/// ACT-07.3 · PaisOrigen y Tiempo se arman desde las tablas normalizadas ("Italia/Ecuador (adaptación)", "02:30"),
/// así la API sigue mostrando lo mismo; además van los orígenes, los tipos y los minutos por separado.
/// </summary>
public sealed record DatosPlato(
    string? PaisOrigen, string? Tiempo, string? Dificultad, string? Url, string? ImagenUrl,
    IReadOnlyList<string> Ingredientes,
    int? TiempoMin = null, IReadOnlyList<string>? Origenes = null, IReadOnlyList<string>? Categorias = null,
    string? Subtipo = null)
{
    /// <summary>"Italia/Ecuador (adaptación)"; sin orígenes: "Desconocido" (+ nota), como en la fuente.</summary>
    public static string TextoOrigen(IReadOnlyList<string> origenes, string? nota)
    {
        var principal = origenes.Count == 0 ? "Desconocido" : string.Join("/", origenes);
        return nota is null ? principal : $"{principal} ({nota})";
    }

    /// <summary>150 → "02:30"</summary>
    public static string? TextoTiempo(int? minutos) =>
        minutos is int m ? $"{m / 60:00}:{m % 60:00}" : null;
}

/// <summary>
/// ACT-10 · Catálogo en memoria para el motor (997 alimentos y 471 platos: cabe holgado en memoria).
/// Se arma una vez a partir de las entidades, ya sea desde la base (API) o desde los CSV (pruebas).
/// </summary>
public sealed class CatalogoMotor
{
    public required IReadOnlyList<AlimentoMotor> Alimentos { get; init; }
    public required IReadOnlyList<PlatoMotor> Platos { get; init; }
    /// <summary>Id → nombre del alérgeno (para los textos de las reglas).</summary>
    public required IReadOnlyDictionary<int, string> NombresAlergenos { get; init; }

    /// <summary>Código → nombre del grupo de alimentos (CAR → "Carnes y embutidos").</summary>
    public IReadOnlyDictionary<string, string> NombresGrupos { get; init; } = new Dictionary<string, string>();

    /// <summary>ACT-07.3 · Nombre del origen que hace "ecuatoriano" a un plato.</summary>
    public const string OrigenEcuador = "Ecuador";

    /// <summary>Grupo de un plato sin ingredientes con gramos conocidos.</summary>
    public const string GrupoOtros = "OTR";

    private Dictionary<int, AlimentoMotor>? _alimentoPorId;
    private Dictionary<int, PlatoMotor>? _platoPorId;

    /// <summary>ACT-12 · Alimento por Id, o null si no existe.</summary>
    public AlimentoMotor? Alimento(int id) =>
        (_alimentoPorId ??= Alimentos.ToDictionary(a => a.Id)).GetValueOrDefault(id);

    /// <summary>ACT-12 · Plato por Id, o null si no existe.</summary>
    public PlatoMotor? Plato(int id) =>
        (_platoPorId ??= Platos.ToDictionary(p => p.Id)).GetValueOrDefault(id);

    public string NombreGrupo(string codigo) =>
        NombresGrupos.TryGetValue(codigo, out var n) ? n : codigo == GrupoOtros ? "Otros" : codigo;

    public static CatalogoMotor Construir(
        IEnumerable<Alimento> alimentos,
        IEnumerable<Porcion> porciones,
        IEnumerable<AlimentoAlergeno> alimentoAlergenos,
        IEnumerable<AlimentoTipoComida> alimentoComidas,
        IEnumerable<Plato> platos,
        IEnumerable<PlatoIngrediente> ingredientes,
        IEnumerable<PlatoTipoComida> platoComidas,
        IEnumerable<Alergeno> alergenos,
        ParametrosFiltro? parametros = null,
        IEnumerable<GrupoAlimento>? grupos = null,
        IEnumerable<PlatoOrigen>? platoOrigenes = null,
        IEnumerable<Origen>? origenes = null,
        IEnumerable<PlatoCategoria>? platoCategorias = null,
        IEnumerable<CategoriaPlato>? categorias = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;

        var porcion = porciones
            .GroupBy(x => x.AlimentoId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EsPredeterminada).ThenBy(x => x.Id).First());
        var alergAlim = alimentoAlergenos.GroupBy(x => x.AlimentoId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(x => x.AlergenoId).ToHashSet());
        var comidasAlim = alimentoComidas.GroupBy(x => x.AlimentoId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(x => x.TipoComidaId).ToHashSet());
        var comidasPlato = platoComidas.GroupBy(x => x.PlatoId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<int>)g.Select(x => x.TipoComidaId).ToHashSet());
        IReadOnlySet<int> vacio = new HashSet<int>();

        // ACT-07.3: orígenes y tipos de cada plato (tablas varios a varios), en el orden de la fuente
        var nombreOrigen = (origenes ?? []).ToDictionary(o => o.Id, o => o.Nombre);
        var origenesPlato = (platoOrigenes ?? []).GroupBy(x => x.PlatoId).ToDictionary(g => g.Key,
            g => (IReadOnlyList<string>)g.OrderBy(x => x.Orden).Select(x => nombreOrigen.GetValueOrDefault(x.OrigenId, "?")).ToList());
        var nombreCategoria = (categorias ?? []).ToDictionary(c => c.Id, c => c.Nombre);
        var categoriasPlato = (platoCategorias ?? []).GroupBy(x => x.PlatoId).ToDictionary(g => g.Key,
            g => (IReadOnlyList<string>)g.OrderBy(x => x.Orden).Select(x => nombreCategoria.GetValueOrDefault(x.CategoriaId, "?")).ToList());

        var alimentosLista = alimentos.ToList();
        var porId = alimentosLista.ToDictionary(a => a.Id);

        // ACT-11: grupo del motor de cada alimento (reasignaciones de parametros_motor.json)
        var grupoMotor = alimentosLista.ToDictionary(a => a.Id, a =>
        {
            var nombre = ParametrosFiltro.Normalizar(a.Nombre);
            var r = p.ReasignacionesGrupo.FirstOrDefault(x => x.Desde == a.GrupoCodigo && x.Patron.IsMatch(nombre));
            return r?.Hacia ?? a.GrupoCodigo;
        });

        var listaAlimentos = new List<AlimentoMotor>();
        foreach (var a in alimentosLista)
        {
            if (!porcion.TryGetValue(a.Id, out var por)) continue;   // sin porción no se puede recomendar

            // Alérgenos = los de AlimentoAlergeno (ACT-06) + los que nombra el propio nombre del alimento.
            // Segunda red de seguridad: p. ej. "Crema, de avellana, leche y chocolate" no tenía lácteos en ACT-06.
            var ale = new HashSet<int>(alergAlim.GetValueOrDefault(a.Id, vacio));
            var texto = ParametrosFiltro.Normalizar(a.Nombre + " | " + a.NombreIngles);
            foreach (var regla in p.PalabrasAlergenos)
                if (regla.DetectaEnNombre(texto)) ale.Add(regla.AlergenoId);

            // ACT-11: alimentos que no son para adultos (leche materna, cereal infantil) → no aptos para el motor
            var nombreNorm = ParametrosFiltro.Normalizar(a.Nombre);
            bool apto = a.AptoMotor && !p.AlimentosExcluidos.Any(r => r.IsMatch(nombreNorm));

            listaAlimentos.Add(new AlimentoMotor(
                a.Id, a.Nombre, a.GrupoCodigo, a.UnidadBase,
                (double)a.KcalPor100g, (double)a.ProteinaG, (double)a.CarbohidratosG, (double)a.GrasaG,
                (double?)a.AzucaresG, (double?)a.SodioMg, a.IndiceGlucemico,
                Glucemia.CategoriaIG(Glucemia.CarbDisponible(a.CarbohidratosG, a.FibraG), a.IndiceGlucemico),   // ACT-07.3
                a.EsProductoDeMarca, apto,
                por.Descripcion, (double)por.Gramos,
                ale, comidasAlim.GetValueOrDefault(a.Id, vacio),
                grupoMotor[a.Id] == a.GrupoCodigo ? null : grupoMotor[a.Id],
                // ACT-16 · foto del alimento (solo si tiene dirección y crédito)
                string.IsNullOrWhiteSpace(a.ImagenUrl) || string.IsNullOrWhiteSpace(a.ImagenCredito)
                    ? null : new FotoAlimento(a.ImagenUrl.Trim(), a.ImagenCredito.Trim(), a.ImagenFuenteUrl)));
        }

        // Alérgenos de cada plato = los de sus ingredientes enlazados + los que nombran sus textos.
        var porPlato = ingredientes.GroupBy(i => i.PlatoId).ToDictionary(g => g.Key, g => g.ToList());
        var listaPlatos = new List<PlatoMotor>();
        foreach (var pl in platos)
        {
            var ale = new HashSet<int>();
            var textos = new List<string> { pl.Nombre };
            var proteinaPorGrupo = new Dictionary<string, double>();
            var kcalPorGrupo = new Dictionary<string, double>();
            foreach (var ing in porPlato.GetValueOrDefault(pl.Id, []))
            {
                if (ing.AlimentoId is int aid && alergAlim.TryGetValue(aid, out var s)) ale.UnionWith(s);
                if (ing.AlimentoId is int id2 && ing.Gramos is decimal g && porId.TryGetValue(id2, out var al))
                {
                    var gm = grupoMotor[al.Id];
                    proteinaPorGrupo[gm] = proteinaPorGrupo.GetValueOrDefault(gm) + (double)(g * al.ProteinaG / 100);
                    kcalPorGrupo[gm] = kcalPorGrupo.GetValueOrDefault(gm) + (double)(g * al.KcalPor100g / 100);
                }
                textos.Add(ing.Texto);
            }
            double kcalTotal = kcalPorGrupo.Values.Sum();
            bool proteico = kcalTotal > 0 && proteinaPorGrupo.Values.Sum() * 4 / kcalTotal >= p.GrupoPlatoProteinaMinima;
            var sinGrasaDeCocina = kcalPorGrupo.Where(x => !p.GrupoPlatoNoCuentanPorEnergia.Contains(x.Key))
                .ToDictionary(x => x.Key, x => x.Value);
            var porCriterio = proteico ? proteinaPorGrupo
                : sinGrasaDeCocina.Values.Sum() > 0 ? sinGrasaDeCocina : kcalPorGrupo;
            var grupoPrincipal = porCriterio.Count == 0 || porCriterio.Values.Sum() <= 0 ? GrupoOtros
                : porCriterio.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key;
            foreach (var t in textos.Select(ParametrosFiltro.Normalizar))
                foreach (var regla in p.PalabrasAlergenos)
                    if (regla.DetectaEnTexto(t)) ale.Add(regla.AlergenoId);

            // ACT-07.3: ecuatoriano = Ecuador está entre sus orígenes (antes columna EsEcuatoriana)
            var oris = origenesPlato.GetValueOrDefault(pl.Id, []);
            bool ecuatoriana = oris.Contains(OrigenEcuador, StringComparer.OrdinalIgnoreCase);

            listaPlatos.Add(new PlatoMotor(
                pl.Id, pl.Nombre, ecuatoriana, pl.Clasificacion, pl.CalidadNutricional, pl.Revisar,
                pl.PorcionG, (double?)pl.KcalPorcion, (double?)pl.ProteinaGPorcion, (double?)pl.CarbohidratosGPorcion,
                (double?)pl.GrasaGPorcion, (double?)pl.AzucaresGPorcion, (double?)pl.SodioMgPorcion, pl.IndiceGlucemico,
                ale, comidasPlato.GetValueOrDefault(pl.Id, vacio), grupoPrincipal,
                new DatosPlato(DatosPlato.TextoOrigen(oris, pl.NotaOrigen), DatosPlato.TextoTiempo(pl.TiempoMin),
                    pl.Dificultad, pl.Url, pl.ImagenUrl,
                    porPlato.GetValueOrDefault(pl.Id, []).OrderBy(i => i.Orden).Select(i => i.Texto).ToList(),
                    pl.TiempoMin, oris, categoriasPlato.GetValueOrDefault(pl.Id, []), pl.Subtipo)));
        }

        return new CatalogoMotor
        {
            Alimentos = listaAlimentos,
            Platos = listaPlatos,
            NombresAlergenos = alergenos.ToDictionary(a => a.Id, a => a.Nombre),
            NombresGrupos = (grupos ?? []).Select(g => (g.Codigo, g.Nombre))
                .Concat(p.ReasignacionesGrupo.Where(r => r.Nombre is not null).Select(r => (Codigo: r.Hacia, Nombre: r.Nombre!)))
                .GroupBy(x => x.Codigo).ToDictionary(g => g.Key, g => g.First().Nombre),
        };
    }
}

/// <summary>De dónde saca el motor el catálogo (base de datos en la API; CSV en las pruebas).</summary>
public interface IProveedorCatalogo
{
    Task<CatalogoMotor> ObtenerAsync(CancellationToken ct = default);
}
