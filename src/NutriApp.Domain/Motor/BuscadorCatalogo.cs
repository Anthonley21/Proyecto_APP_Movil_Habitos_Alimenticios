namespace NutriApp.Domain.Motor;

/// <summary>Un resultado del buscador: un alimento o un plato con su porción típica.</summary>
/// <param name="Tipo">Alimento o Plato (no hay combinaciones en el buscador)</param>
/// <param name="Porcion">"1 taza", "1 porción"</param>
/// <param name="Unidad">"g" o "ml"</param>
/// <param name="Recomendable">false si el motor nunca lo recomienda (dato poco confiable, no es para adultos)</param>
public sealed record ResultadoBusqueda(
    TipoCandidato Tipo, int Id, string Nombre, string Grupo, string NombreGrupo,
    string Porcion, double PorcionGramos, string Unidad, double KcalPorcion, bool Recomendable);

/// <summary>Una página de resultados.</summary>
public sealed record PaginaBusqueda(int Total, int Pagina, int Tamano, IReadOnlyList<ResultadoBusqueda> Resultados);

/// <summary>
/// ACT-12 · Buscador de alimentos y platos para el registro de comidas (ACT-16). Busca en el catálogo en memoria,
/// sin tildes ni mayúsculas ("platano" encuentra "Plátano"); todas las palabras deben aparecer en el nombre.
/// Orden: primero los que empiezan con lo buscado, luego los que tienen una palabra que empieza así (antes si es la
/// primera), luego el resto;
/// dentro de cada nivel, los recomendables y los nombres más cortos primero.
/// </summary>
public static class BuscadorCatalogo
{
    public static PaginaBusqueda Buscar(CatalogoMotor catalogo, string? texto, TipoCandidato? tipo = null,
        string? grupo = null, int? tipoComidaId = null, int pagina = 1, int tamano = 20,
        ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var q = ParametrosFiltro.Normalizar(texto);
        var palabras = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var g = string.IsNullOrWhiteSpace(grupo) ? null : grupo.Trim().ToUpperInvariant();

        var todos = new List<(ResultadoBusqueda r, string nombre)>();
        if (tipo is null or TipoCandidato.Alimento)
            foreach (var a in catalogo.Alimentos)
            {
                if (g is not null && a.Grupo != g) continue;
                if (tipoComidaId is int tc && !a.TiposComida.Contains(tc)) continue;
                todos.Add((Resultado(a, catalogo, p), ParametrosFiltro.Normalizar(a.Nombre)));
            }
        if (tipo is null or TipoCandidato.Plato)
            foreach (var pl in catalogo.Platos)
            {
                if (pl.PorcionG is null or <= 0 || pl.KcalPorcion is null) continue;   // sin porción no se puede registrar
                if (g is not null && pl.GrupoPrincipal != g) continue;
                if (tipoComidaId is int tc && !pl.TiposComida.Contains(tc)) continue;
                todos.Add((Resultado(pl, catalogo, p), ParametrosFiltro.Normalizar(pl.Nombre)));
            }

        var encontrados = todos
            .Where(x => palabras.All(w => x.nombre.Contains(w, StringComparison.Ordinal)))
            .Select(x => (x.r, nivel: Nivel(x.nombre, q, palabras)))
            .OrderBy(x => x.nivel)
            .ThenByDescending(x => x.r.Recomendable)
            .ThenBy(x => x.r.Nombre.Length)
            .ThenBy(x => x.r.Tipo).ThenBy(x => x.r.Id)
            .Select(x => x.r)
            .ToList();

        pagina = Math.Max(1, pagina);
        tamano = Math.Clamp(tamano, 1, 50);
        return new PaginaBusqueda(encontrados.Count, pagina, tamano,
            encontrados.Skip((pagina - 1) * tamano).Take(tamano).ToList());
    }

    /// <summary>0: el nombre empieza con lo buscado; 1: su primera palabra empieza con la primera palabra buscada
    /// ("leche" → "Leche, de vaca…"); 2: otra palabra empieza así ("Queso, fresco, leche entera"); 3: el resto.</summary>
    private static int Nivel(string nombre, string q, string[] palabras)
    {
        if (palabras.Length == 0) return 0;
        if (nombre.StartsWith(q, StringComparison.Ordinal)) return 0;
        var w = palabras[0];
        var partes = nombre.Split([' ', ',', '(', '-', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length > 0 && partes[0].StartsWith(w, StringComparison.Ordinal)) return 1;
        if (partes.Any(x => x.StartsWith(w, StringComparison.Ordinal))) return 2;
        return 3;
    }

    public static ResultadoBusqueda Resultado(AlimentoMotor a, CatalogoMotor catalogo, ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        return new ResultadoBusqueda(TipoCandidato.Alimento, a.Id, a.Nombre, a.Grupo, catalogo.NombreGrupo(a.Grupo),
            a.PorcionDescripcion, a.PorcionGramos, a.EsLiquido ? "ml" : "g",
            Math.Round(a.KcalPor100 * a.PorcionGramos / 100, 1),
            (!p.UsarSoloAptoMotor || a.AptoMotor) && a.KcalPor100 > 0);
    }

    public static ResultadoBusqueda Resultado(PlatoMotor pl, CatalogoMotor catalogo, ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        bool recomendable = !p.PlatosExcluirClasificacion.Contains(pl.Clasificacion)
                            && !p.PlatosExcluirCalidad.Contains(pl.CalidadNutricional)
                            && !(p.PlatosExcluirRevisar && pl.Revisar);
        return new ResultadoBusqueda(TipoCandidato.Plato, pl.Id, pl.Nombre, pl.GrupoPrincipal, catalogo.NombreGrupo(pl.GrupoPrincipal),
            "1 porción", pl.PorcionG ?? 0, "g", Math.Round(pl.KcalPorcion ?? 0, 1), recomendable);
    }
}
