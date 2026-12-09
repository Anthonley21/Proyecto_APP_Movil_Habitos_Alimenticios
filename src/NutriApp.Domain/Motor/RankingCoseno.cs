namespace NutriApp.Domain.Motor;

/// <summary>Una alternativa elegida para una comida.</summary>
/// <param name="Posicion">1 = la mejor</param>
/// <param name="Similitud">Similitud coseno (0 a 1) entre [proteína, carbohidratos, grasa] del candidato y de la meta</param>
/// <param name="Puntaje">Similitud menos la penalización (IG sin dato con diabetes). Es lo que ordena</param>
/// <param name="GrupoRepetido">true si se tuvo que repetir grupo porque no había suficientes grupos distintos</param>
/// <param name="PocoParecida">true si su puntaje es menor que la similitud mínima (0,85): solo entra si no hay otra forma
/// de llegar a 3 alternativas</param>
/// <param name="ElegidaHaceDias">ACT-15 · Si la persona la eligió en los días anteriores (1 a 7), hace cuántos días.
/// Solo entra si sin ella no se llega a 3 alternativas, y va al final</param>
public sealed record Alternativa(
    int Posicion, Candidato Candidato, double Similitud, double Puntaje,
    string Grupo, string NombreGrupo, bool GrupoRepetido, bool PocoParecida,
    int? ElegidaHaceDias = null);

/// <summary>ACT-15 · Identifica una opción del menú (la combinación usa id = base × 10 000 + acompañamiento).</summary>
public readonly record struct ClaveOpcion(TipoCandidato Tipo, int Id);

/// <summary>
/// ACT-15 · Lo que la persona eligió en los días ANTERIORES al menú (no el mismo día), con hace cuántos días
/// (si eligió lo mismo varias veces, la vez más reciente).
/// </summary>
public sealed class EleccionesRecientes
{
    public static readonly EleccionesRecientes Ninguna = new(new Dictionary<ClaveOpcion, int>());

    private readonly IReadOnlyDictionary<ClaveOpcion, int> _haceDias;

    public EleccionesRecientes(IReadOnlyDictionary<ClaveOpcion, int> haceDias) => _haceDias = haceDias;

    /// <summary>Arma las elecciones de la ventana [dia − dias, dia − 1]; las de otras fechas se ignoran.</summary>
    public static EleccionesRecientes Desde(IEnumerable<(ClaveOpcion Clave, DateOnly Fecha)> elecciones, DateOnly dia, int dias)
    {
        var d = new Dictionary<ClaveOpcion, int>();
        foreach (var (clave, fecha) in elecciones)
        {
            int hace = dia.DayNumber - fecha.DayNumber;
            if (hace < 1 || hace > dias) continue;
            if (!d.TryGetValue(clave, out var actual) || hace < actual) d[clave] = hace;
        }
        return new EleccionesRecientes(d);
    }

    public int Cantidad => _haceDias.Count;

    public int? HaceDias(Candidato c) =>
        _haceDias.TryGetValue(new ClaveOpcion(c.Tipo, c.Id), out var h) ? h : null;
}

/// <summary>Las alternativas de una comida (ACT-11).</summary>
/// <param name="MetaMacros">Gramos de proteína, carbohidratos y grasa que pide la comida (ACT-08)</param>
/// <param name="TotalCandidatos">Cuántos pasaron el filtro (ACT-10)</param>
/// <param name="Suficiente">true si hay al menos 3 alternativas</param>
public sealed record AlternativasComida(
    int TipoComidaId, string Comida, double MetaKcal, Macronutrientes MetaMacros,
    double ToleranciaAplicada, int TotalCandidatos,
    bool Suficiente, string? Aviso,
    IReadOnlyList<Alternativa> Alternativas);

/// <summary>
/// ACT-11 · Ranking por similitud coseno.
///
/// Cada candidato y la meta de la comida se ven como un vector [proteína, carbohidratos, grasa] en gramos.
/// La similitud coseno mide si el candidato tiene la MISMA PROPORCIÓN de nutrientes que la meta (1 = idéntica),
/// sin importar el tamaño: duplicar la porción no la cambia. Por eso se combina bien con el filtro de ACT-10,
/// que ya se encargó de la cantidad de energía.
///
///   similitud = (p₁·p₂ + c₁·c₂ + g₁·g₂) / (‖v₁‖ · ‖v₂‖)
///
/// Después se eligen de 3 a 5 alternativas, de mayor a menor puntaje, sin repetir grupo de alimentos.
/// </summary>
public static class RankingCoseno
{
    /// <summary>Similitud coseno entre dos vectores de 3 componentes. 0 si alguno es el vector cero.</summary>
    public static double Similitud(double p1, double c1, double g1, double p2, double c2, double g2)
    {
        double producto = p1 * p2 + c1 * c2 + g1 * g2;
        double norma = Math.Sqrt(p1 * p1 + c1 * c1 + g1 * g1) * Math.Sqrt(p2 * p2 + c2 * c2 + g2 * g2);
        return norma == 0 ? 0 : producto / norma;
    }

    public static double Similitud(Candidato c, Macronutrientes meta) =>
        Similitud(c.ProteinaG, c.CarbohidratosG, c.GrasaG, meta.ProteinaG, meta.CarbohidratosG, meta.GrasaG);

    /// <summary>Filtro (ACT-10) + ranking (ACT-11) para todas las comidas del día.</summary>
    public static IReadOnlyList<AlternativasComida> Recomendar(CatalogoMotor catalogo, PerfilFiltro perfil,
        Requerimiento requerimiento, ParametrosFiltro? parametros = null, EleccionesRecientes? recientes = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        return requerimiento.Comidas
            .Select(c => Ordenar(FiltroReglas.FiltrarComida(catalogo, perfil, c, p), c, perfil, catalogo, p, recientes))
            .ToList();
    }

    /// <summary>
    /// Ordena los candidatos de una comida y elige las alternativas.
    /// ACT-15: con <paramref name="recientes"/>, lo elegido en los días anteriores baja de puesto (rotación).
    /// </summary>
    public static AlternativasComida Ordenar(CandidatosComida filtrado, RequerimientoComida comida, PerfilFiltro perfil,
        CatalogoMotor catalogo, ParametrosFiltro? parametros = null, EleccionesRecientes? recientes = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var rec = recientes ?? EleccionesRecientes.Ninguna;

        // 1. Puntaje de cada candidato
        var ordenados = filtrado.Candidatos
            .Select(c =>
            {
                double sim = Similitud(c, comida.Macros);
                double puntaje = sim - (perfil.TieneDiabetes && c.IgSinDato ? p.PenalizacionIgSinDato : 0);
                return (c, sim, puntaje);
            })
            // 2. Mayor puntaje; empate (a 4 decimales) → más cerca de la meta de energía → alimento antes que plato → id
            .OrderByDescending(x => Math.Round(x.puntaje, 4))
            .ThenBy(x => Math.Abs(x.c.DesvioEnergia))
            .ThenBy(x => x.c.Tipo).ThenBy(x => x.c.Id)
            .ToList();

        // 3. Elegir. "Aceptable" = puntaje ≥ 0,85 (proporción de nutrientes parecida a la meta).
        //    a) los mejores aceptables de grupos distintos, hasta 5;
        //    b) si son menos de 3, se completa con aceptables aunque repitan grupo;
        //    c) si aún son menos de 3, se completa con los demás (proporción menos parecida), con aviso.
        //    ACT-15: los pasos a–c se hacen SIN lo elegido en los días anteriores; solo si aún faltan para 3,
        //    d) se completa con lo elegido antes (de lo más antiguo a lo más reciente; empate: mayor puntaje).
        //    Todos ya cumplen las reglas de salud del filtro: lo único que cede es la variedad, el parecido o la rotación.
        var frescos = ordenados.Where(x => rec.HaceDias(x.c) is null).ToList();
        var repetibles = ordenados.Where(x => rec.HaceDias(x.c) is not null)
            .OrderByDescending(x => rec.HaceDias(x.c)).ThenByDescending(x => Math.Round(x.puntaje, 4)).ToList();

        var elegidos = new List<(Candidato c, double sim, double puntaje, bool repetido, int? hace)>();
        var grupos = new HashSet<string>();
        bool Elegido(Candidato c) => elegidos.Any(e => e.c.Tipo == c.Tipo && e.c.Id == c.Id);

        foreach (var x in frescos.Where(x => x.puntaje >= p.SimilitudMinima))
        {
            if (elegidos.Count == p.AlternativasMax) break;
            if (grupos.Add(x.c.Grupo)) elegidos.Add((x.c, x.sim, x.puntaje, false, null));
        }
        foreach (var x in frescos.Where(x => x.puntaje >= p.SimilitudMinima))
        {
            if (elegidos.Count >= p.AlternativasMin) break;
            if (!Elegido(x.c)) elegidos.Add((x.c, x.sim, x.puntaje, true, null));
        }
        foreach (var x in frescos)
        {
            if (elegidos.Count >= p.AlternativasMin) break;
            if (!Elegido(x.c)) elegidos.Add((x.c, x.sim, x.puntaje, !grupos.Add(x.c.Grupo), null));
        }
        foreach (var x in repetibles)
        {
            if (elegidos.Count >= p.AlternativasMin) break;
            elegidos.Add((x.c, x.sim, x.puntaje, !grupos.Add(x.c.Grupo), rec.HaceDias(x.c)));
        }

        // Orden final: primero las nuevas por puntaje; lo ya elegido antes, al final
        var alternativas = elegidos
            .OrderBy(e => e.hace is null ? 0 : 1)
            .ThenByDescending(e => Math.Round(e.puntaje, 4)).ThenBy(e => Math.Abs(e.c.DesvioEnergia))
            .Select((e, i) => new Alternativa(i + 1, e.c, Math.Round(e.sim, 4), Math.Round(e.puntaje, 4),
                e.c.Grupo, catalogo.NombreGrupo(e.c.Grupo), e.repetido, e.puntaje < p.SimilitudMinima, e.hace))
            .ToList();

        bool suficiente = alternativas.Count >= p.AlternativasMin;
        var avisos = new List<string>();
        if (filtrado.Aviso is not null) avisos.Add(filtrado.Aviso);
        if (alternativas.Any(a => a.GrupoRepetido))
            avisos.Add($"Para {comida.Nombre} no hubo {p.AlternativasMin} grupos de alimentos distintos: se repite grupo.");
        if (alternativas.Any(a => a.PocoParecida))
            avisos.Add($"Alguna opción de {comida.Nombre} tiene una proporción de nutrientes menos parecida a la meta.");
        if (alternativas.Any(a => a.ElegidaHaceDias is not null))
            avisos.Add($"Para {comida.Nombre} se repite algo que elegiste en los últimos {p.RotacionDias} días porque no hay más opciones que cumplan tus reglas.");
        string? aviso = avisos.Count == 0 ? null : string.Join(" ", avisos);

        return new AlternativasComida(comida.TipoComidaId, comida.Nombre, comida.Kcal, comida.Macros,
            filtrado.ToleranciaAplicada, filtrado.Candidatos.Count, suficiente, aviso, alternativas);
    }
}
