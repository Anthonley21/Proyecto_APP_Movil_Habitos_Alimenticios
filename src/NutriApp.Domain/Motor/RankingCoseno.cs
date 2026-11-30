namespace NutriApp.Domain.Motor;

/// <summary>Una alternativa elegida para una comida.</summary>
/// <param name="Posicion">1 = la mejor</param>
/// <param name="Similitud">Similitud coseno (0 a 1) entre [proteína, carbohidratos, grasa] del candidato y de la meta</param>
/// <param name="Puntaje">Similitud menos la penalización (IG sin dato con diabetes). Es lo que ordena</param>
/// <param name="GrupoRepetido">true si se tuvo que repetir grupo porque no había suficientes grupos distintos</param>
/// <param name="PocoParecida">true si su puntaje es menor que la similitud mínima (0,85): solo entra si no hay otra forma
/// de llegar a 3 alternativas</param>
public sealed record Alternativa(
    int Posicion, Candidato Candidato, double Similitud, double Puntaje,
    string Grupo, string NombreGrupo, bool GrupoRepetido, bool PocoParecida);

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
        Requerimiento requerimiento, ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        return requerimiento.Comidas
            .Select(c => Ordenar(FiltroReglas.FiltrarComida(catalogo, perfil, c, p), c, perfil, catalogo, p))
            .ToList();
    }

    /// <summary>Ordena los candidatos de una comida y elige las alternativas.</summary>
    public static AlternativasComida Ordenar(CandidatosComida filtrado, RequerimientoComida comida, PerfilFiltro perfil,
        CatalogoMotor catalogo, ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;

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
        //    Todos ya cumplen las reglas de salud del filtro: lo único que cede es la variedad o el parecido.
        var elegidos = new List<(Candidato c, double sim, double puntaje, bool repetido)>();
        var grupos = new HashSet<string>();
        bool Elegido(Candidato c) => elegidos.Any(e => e.c.Tipo == c.Tipo && e.c.Id == c.Id);

        foreach (var x in ordenados.Where(x => x.puntaje >= p.SimilitudMinima))
        {
            if (elegidos.Count == p.AlternativasMax) break;
            if (grupos.Add(x.c.Grupo)) elegidos.Add((x.c, x.sim, x.puntaje, false));
        }
        foreach (var x in ordenados.Where(x => x.puntaje >= p.SimilitudMinima))
        {
            if (elegidos.Count >= p.AlternativasMin) break;
            if (!Elegido(x.c)) elegidos.Add((x.c, x.sim, x.puntaje, true));
        }
        foreach (var x in ordenados)
        {
            if (elegidos.Count >= p.AlternativasMin) break;
            if (!Elegido(x.c)) elegidos.Add((x.c, x.sim, x.puntaje, !grupos.Add(x.c.Grupo)));
        }

        var alternativas = elegidos
            .OrderByDescending(e => Math.Round(e.puntaje, 4)).ThenBy(e => Math.Abs(e.c.DesvioEnergia))
            .Select((e, i) => new Alternativa(i + 1, e.c, Math.Round(e.sim, 4), Math.Round(e.puntaje, 4),
                e.c.Grupo, catalogo.NombreGrupo(e.c.Grupo), e.repetido, e.puntaje < p.SimilitudMinima))
            .ToList();

        bool suficiente = alternativas.Count >= p.AlternativasMin;
        var avisos = new List<string>();
        if (filtrado.Aviso is not null) avisos.Add(filtrado.Aviso);
        if (alternativas.Any(a => a.GrupoRepetido))
            avisos.Add($"Para {comida.Nombre} no hubo {p.AlternativasMin} grupos de alimentos distintos: se repite grupo.");
        if (alternativas.Any(a => a.PocoParecida))
            avisos.Add($"Alguna opción de {comida.Nombre} tiene una proporción de nutrientes menos parecida a la meta.");
        string? aviso = avisos.Count == 0 ? null : string.Join(" ", avisos);

        return new AlternativasComida(comida.TipoComidaId, comida.Nombre, comida.Kcal, comida.Macros,
            filtrado.ToleranciaAplicada, filtrado.Candidatos.Count, suficiente, aviso, alternativas);
    }
}
