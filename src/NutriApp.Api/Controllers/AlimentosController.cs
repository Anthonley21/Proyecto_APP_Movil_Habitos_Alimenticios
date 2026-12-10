using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 · Catálogo de alimentos y platos: buscador (para registrar lo que comiste) y detalle.
/// Busca en el catálogo en memoria del motor (no consulta la base en cada búsqueda).
/// Si tienes perfil, cada resultado trae las advertencias de TUS reglas (alérgenos, diabetes, hipertensión).
/// </summary>
[ApiController]
[Authorize]
[Produces("application/json")]
public sealed class AlimentosController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControladorConPerfil(db, proveedor, reloj)
{
    private static readonly PerfilFiltro SinRestricciones = new(false, false, new HashSet<int>());

    /// <summary>
    /// Busca alimentos y platos por nombre, sin importar tildes ni mayúsculas ("platano" encuentra "Plátano").
    /// Todas las palabras deben aparecer en el nombre.
    /// </summary>
    /// <param name="buscar">Texto a buscar (2 a 60 letras). Puede ir vacío si filtras por grupo.</param>
    /// <param name="tipo">Opcional: alimento o plato</param>
    /// <param name="grupo">Opcional: código de grupo (CER, FRU, CAR…; ver /api/alimentos/grupos)</param>
    /// <param name="comida">Opcional: solo los aptos para desayuno, almuerzo, merienda o cena</param>
    /// <param name="pagina">Página (desde 1)</param>
    /// <param name="tamano">Resultados por página (1 a 50)</param>
    [HttpGet("api/alimentos")]
    [ProducesResponseType<BusquedaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Buscar(
        [FromQuery, StringLength(60, ErrorMessage = "La búsqueda puede tener hasta 60 letras.")] string? buscar = null,
        [FromQuery] string? tipo = null,
        [FromQuery] string? grupo = null,
        [FromQuery] string? comida = null,
        [FromQuery, Range(1, 1000, ErrorMessage = "La página debe estar entre 1 y 1000.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño debe estar entre 1 y 50.")] int tamano = 20,
        CancellationToken ct = default)
    {
        var texto = buscar?.Trim() ?? "";
        if (texto.Length == 1)
            ModelState.AddModelError(nameof(buscar), "Escribe al menos 2 letras.");
        if (texto.Length == 0 && string.IsNullOrWhiteSpace(grupo))
            ModelState.AddModelError(nameof(buscar), "Escribe qué buscar o elige un grupo.");
        TipoCandidato? t = null;
        if (!string.IsNullOrWhiteSpace(tipo))
        {
            t = LeerTipo(tipo);
            if (t is not (TipoCandidato.Alimento or TipoCandidato.Plato))
                ModelState.AddModelError(nameof(tipo), "El tipo debe ser alimento o plato.");
        }
        int? comidaId = null;
        if (!string.IsNullOrWhiteSpace(comida))
        {
            comidaId = LeerComida(comida)?.Id;
            if (comidaId is null)
                ModelState.AddModelError(nameof(comida), "La comida debe ser desayuno, almuerzo, merienda o cena.");
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (cat, filtro) = await CatalogoYFiltro(ct);
        var pag = BuscadorCatalogo.Buscar(cat, texto, t, grupo, comidaId, pagina, tamano);
        return Ok(new BusquedaRespuesta(pag.Total, pag.Pagina, pag.Tamano,
            pag.Resultados.Select(r => new ResultadoBusquedaRespuesta(
                TipoTexto(r.Tipo), r.Id, r.Nombre, r.Grupo, r.NombreGrupo, r.Porcion, r.PorcionGramos, r.Unidad,
                r.KcalPorcion, r.Recomendable,
                Mapear(r.Tipo == TipoCandidato.Plato
                    ? Advertencias.Para(cat.Plato(r.Id)!, filtro, cat)
                    : Advertencias.Para(cat.Alimento(r.Id)!, filtro, cat)),
                Mapear(r.Tipo == TipoCandidato.Plato && cat.Plato(r.Id) is { } pl
                    ? Imagenes.De(pl.GrupoPrincipal, pl.Datos?.ImagenUrl, pl.Datos?.Url)
                    : Imagenes.DeAlimento(cat.Alimento(r.Id), r.Grupo)))).ToList()));   // ACT-16: foto del alimento
    }

    /// <summary>Grupos de alimentos con cuántos alimentos y platos tiene cada uno (para filtrar el buscador).</summary>
    [HttpGet("api/alimentos/grupos")]
    [ProducesResponseType<List<GrupoRespuesta>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Grupos(CancellationToken ct = default)
    {
        var cat = await Proveedor.ObtenerAsync(ct);
        var alimentos = cat.Alimentos.GroupBy(a => a.Grupo).ToDictionary(g => g.Key, g => g.Count());
        var platos = cat.Platos.GroupBy(p => p.GrupoPrincipal).ToDictionary(g => g.Key, g => g.Count());
        var lista = alimentos.Keys.Union(platos.Keys)
            .Select(c => new GrupoRespuesta(c, cat.NombreGrupo(c), alimentos.GetValueOrDefault(c), platos.GetValueOrDefault(c)))
            .OrderBy(g => ParametrosFiltro.Normalizar(g.Nombre), StringComparer.Ordinal)
            .ToList();
        return Ok(lista);
    }

    /// <summary>Detalle de un alimento: nutrientes por 100 g y por porción, alérgenos, comidas y advertencias.</summary>
    [HttpGet("api/alimentos/{id:int}")]
    [ProducesResponseType<AlimentoDetalleRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Alimento(int id, CancellationToken ct = default)
    {
        var (cat, filtro) = await CatalogoYFiltro(ct);
        var a = cat.Alimento(id);
        if (a is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese alimento");

        var r = BuscadorCatalogo.Resultado(a, cat);
        return Ok(new AlimentoDetalleRespuesta(
            a.Id, a.Nombre, a.Grupo, cat.NombreGrupo(a.Grupo), r.Unidad, a.PorcionDescripcion, a.PorcionGramos,
            Nutr(CalculoConsumo.DeAlimento(a, 100)), Nutr(CalculoConsumo.DeAlimento(a, a.PorcionGramos)),
            a.IndiceGlucemico, a.CategoriaIG, a.EsProductoDeMarca, r.Recomendable,
            Nombres(a.Alergenos, cat), a.TiposComida.Order().Select(NombreComida).ToList(),
            Mapear(Advertencias.Para(a, filtro, cat)),
            Mapear(Imagenes.DeAlimento(a))));   // ACT-16: foto del alimento o ícono
    }

    /// <summary>Detalle de un plato: nutrientes por porción, ingredientes, tiempo, dificultad, foto y advertencias.</summary>
    [HttpGet("api/platos/{id:int}")]
    [ProducesResponseType<PlatoDetalleRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Plato(int id, CancellationToken ct = default)
    {
        var (cat, filtro) = await CatalogoYFiltro(ct);
        var p = cat.Plato(id);
        if (p is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese plato");

        var n = p.PorcionG is > 0 ? CalculoConsumo.DePlato(p, p.PorcionG.Value) : null;
        var imagen = Imagenes.De(p.GrupoPrincipal, p.Datos?.ImagenUrl, p.Datos?.Url);
        return Ok(new PlatoDetalleRespuesta(
            p.Id, p.Nombre, p.GrupoPrincipal, cat.NombreGrupo(p.GrupoPrincipal), p.EsEcuatoriana, p.Datos?.PaisOrigen,
            p.PorcionG ?? 0, n is null ? new NutrientesRespuesta(0, 0, 0, 0, null, null) : Nutr(n),
            p.IndiceGlucemico, p.Datos?.Tiempo, p.Datos?.Dificultad, p.Datos?.Url, imagen.Url,
            BuscadorCatalogo.Resultado(p, cat).Recomendable,
            Nombres(p.Alergenos, cat), p.TiposComida.Order().Select(NombreComida).ToList(),
            p.Datos?.Ingredientes ?? [],
            Mapear(Advertencias.Para(p, filtro, cat)),
            // ACT-07.3: los mismos datos, ya separados
            p.Datos?.TiempoMin, p.Datos?.Origenes ?? [], p.Datos?.Categorias ?? [], p.Datos?.Subtipo,
            Mapear(imagen)));
    }

    // ------------------------------------------------------------------ utilidades

    /// <summary>Catálogo y reglas de la persona (sin perfil: sin restricciones, así que sin advertencias).</summary>
    private async Task<(CatalogoMotor, PerfilFiltro)> CatalogoYFiltro(CancellationToken ct)
    {
        var (datos, _) = await CargarPerfil(ct);
        return datos is null ? (await Proveedor.ObtenerAsync(ct), SinRestricciones) : (datos.Catalogo, datos.Filtro);
    }

    private static NutrientesRespuesta Nutr(Nutrientes n) =>
        new(n.Kcal, n.ProteinaG, n.CarbohidratosG, n.GrasaG, n.AzucaresG, n.SodioMg);

    private static List<string> Nombres(IReadOnlySet<int> alergenos, CatalogoMotor cat) =>
        alergenos.Order().Select(x => cat.NombresAlergenos.GetValueOrDefault(x, $"alérgeno {x}")).ToList();
}
