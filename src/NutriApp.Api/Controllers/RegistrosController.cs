using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 · Registro de comidas: lo que la persona comió, por día y comida. Cada registro guarda una COPIA de la
/// energía y los macronutrientes del momento (si el catálogo cambia, el historial no cambia).
/// Solo se ven y se cambian los registros propios: un registro de otra persona da 404 (no se revela que existe).
/// </summary>
[ApiController]
[Route("api/registros")]
[Authorize]
[Produces("application/json")]
public sealed class RegistrosController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControladorConPerfil(db, proveedor, reloj)
{
    /// <summary>Lo que registraste un día, en orden de comida y de registro.</summary>
    /// <param name="fecha">Opcional (sin valor: hoy)</param>
    [HttpGet]
    [ProducesResponseType<RegistrosDiaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar([FromQuery] DateOnly? fecha = null, CancellationToken ct = default)
    {
        if (ValidarFecha(fecha, nameof(fecha), out var dia) is { } errorFecha) return errorFecha;
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;

        var lista = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.PerfilId == datos!.Perfil.Id && r.Fecha == dia)
            .ToListAsync(ct);
        var respuesta = lista.OrderBy(r => r.TipoComidaId).ThenBy(r => r.CreadoEn).ThenBy(r => r.Id)
            .Select(r => Mapear(r, datos!.Catalogo, datos.Filtro)).ToList();
        return Ok(new RegistrosDiaRespuesta(dia, Math.Round(respuesta.Sum(r => r.Kcal), 1), respuesta));
    }

    /// <summary>
    /// Registra lo que comiste: un alimento o un plato, en gramos O en porciones (veces la porción típica).
    /// Si no cumple alguna regla de tu perfil se registra igual, pero la respuesta trae la advertencia.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<RegistroRespuesta>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Crear(RegistroComidaSolicitud s, CancellationToken ct = default)
    {
        if (ValidarFecha(s.Fecha, nameof(s.Fecha), out var dia) is { } errorFecha) return errorFecha;
        var comida = LeerComida(s.Comida);
        if (comida is null)
            ModelState.AddModelError(nameof(s.Comida), "La comida debe ser desayuno, almuerzo, merienda o cena.");
        var tipo = LeerTipo(s.Tipo);
        if (tipo is not (TipoCandidato.Alimento or TipoCandidato.Plato))
            ModelState.AddModelError(nameof(s.Tipo), "El tipo debe ser alimento o plato.");
        ValidarCantidad(s.Gramos, s.Porciones);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;

        var (n, gramos, errorItem) = Calcular(datos!.Catalogo, tipo!.Value, s.Id, s.Gramos, s.Porciones);
        if (errorItem is not null) return errorItem;

        var r = new RegistroComida
        {
            PerfilId = datos.Perfil.Id, Fecha = dia, TipoComidaId = comida!.Value.Id,
            AlimentoId = tipo == TipoCandidato.Alimento ? s.Id : null,
            PlatoId = tipo == TipoCandidato.Plato ? s.Id : null,
            CreadoEn = Reloj.GetUtcNow().UtcDateTime,
        };
        Copiar(n!, gramos, r);
        Db.RegistrosComida.Add(r);
        await Db.SaveChangesAsync(ct);

        return Created($"/api/registros?fecha={dia:yyyy-MM-dd}", Mapear(r, datos.Catalogo, datos.Filtro));
    }

    /// <summary>Cambia la cantidad de un registro (gramos O porciones). Se recalculan la energía y los macronutrientes.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<RegistroRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CambiarCantidad(int id, CantidadSolicitud s, CancellationToken ct = default)
    {
        ValidarCantidad(s.Gramos, s.Porciones);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;

        var r = await Db.RegistrosComida.FirstOrDefaultAsync(x => x.Id == id && x.PerfilId == datos!.Perfil.Id, ct);
        if (r is null) return NoExiste();

        var (tipo, itemId) = r.PlatoId is int pid ? (TipoCandidato.Plato, pid) : (TipoCandidato.Alimento, r.AlimentoId ?? 0);
        var (n, gramos, errorItem) = Calcular(datos!.Catalogo, tipo, itemId, s.Gramos, s.Porciones);
        if (errorItem is not null) return errorItem;

        Copiar(n!, gramos, r);
        await Db.SaveChangesAsync(ct);
        return Ok(Mapear(r, datos.Catalogo, datos.Filtro));
    }

    /// <summary>
    /// Borra un registro. Si venía del botón «Elegir» y era el último registro de esa elección, la elección también
    /// se borra (la comida vuelve a quedar sin elegir en el menú).
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Borrar(int id, CancellationToken ct = default)
    {
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;

        var r = await Db.RegistrosComida.FirstOrDefaultAsync(x => x.Id == id && x.PerfilId == datos!.Perfil.Id, ct);
        if (r is null) return NoExiste();

        Db.RegistrosComida.Remove(r);
        if (r.RecomendacionId is int recId
            && !await Db.RegistrosComida.AnyAsync(x => x.RecomendacionId == recId && x.Id != r.Id, ct))
        {
            var rec = await Db.Recomendaciones.FirstOrDefaultAsync(x => x.Id == recId && x.PerfilId == r.PerfilId, ct);
            if (rec is not null) Db.Recomendaciones.Remove(rec);
        }
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ------------------------------------------------------------------ utilidades

    private ObjectResult NoExiste() =>
        Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese registro");

    private void ValidarCantidad(double? gramos, double? porciones)
    {
        if (gramos is null == porciones is null)
            ModelState.AddModelError("cantidad", "Indica la cantidad en gramos O en porciones (una de las dos).");
    }

    /// <summary>Nutrientes y gramos de la cantidad pedida, o el error (404 si no existe, 409 si el plato no tiene porción).</summary>
    private (Nutrientes? N, double Gramos, IActionResult? Error) Calcular(CatalogoMotor cat, TipoCandidato tipo, int id,
        double? gramos, double? porciones)
    {
        if (tipo == TipoCandidato.Plato)
        {
            var p = cat.Plato(id);
            if (p is null)
                return (null, 0, Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese plato"));
            if (p.PorcionG is null or <= 0 || p.KcalPorcion is null)
                return (null, 0, Problem(statusCode: StatusCodes.Status409Conflict, title: "Ese plato no tiene datos de porción",
                    detail: "No se puede calcular su energía. Registra sus ingredientes por separado."));
            double g = gramos ?? porciones!.Value * p.PorcionG.Value;
            return (CalculoConsumo.DePlato(p, g), g, null);
        }
        var a = cat.Alimento(id);
        if (a is null)
            return (null, 0, Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese alimento"));
        double ga = gramos ?? porciones!.Value * a.PorcionGramos;
        return (CalculoConsumo.DeAlimento(a, ga), ga, null);
    }

    private static void Copiar(Nutrientes n, double gramos, RegistroComida r)
    {
        r.Gramos = Math.Round((decimal)gramos, 1);
        r.Kcal = Math.Round((decimal)n.Kcal, 1);
        r.ProteinaG = Math.Round((decimal)n.ProteinaG, 1);
        r.CarbohidratosG = Math.Round((decimal)n.CarbohidratosG, 1);
        r.GrasaG = Math.Round((decimal)n.GrasaG, 1);
    }

    /// <summary>Registro → respuesta (también la usa el botón «Elegir» del menú).</summary>
    internal static RegistroRespuesta Mapear(RegistroComida r, CatalogoMotor cat, PerfilFiltro filtro)
    {
        string tipo, nombre, cantidad, unidad;
        int itemId;
        IReadOnlyList<Advertencia> adv;
        double g = (double)r.Gramos;
        if (r.PlatoId is int pid)
        {
            var p = cat.Plato(pid);
            (tipo, itemId, unidad) = ("plato", pid, "g");
            nombre = p?.Nombre ?? $"Plato {pid}";
            cantidad = CalculoConsumo.Cantidad(TipoCandidato.Plato, g, "1 porción", p?.PorcionG ?? 0, "g");
            adv = p is null ? [] : Advertencias.Para(p, filtro, cat);
        }
        else
        {
            var aid = r.AlimentoId ?? 0;
            var a = cat.Alimento(aid);
            (tipo, itemId) = ("alimento", aid);
            unidad = a?.EsLiquido == true ? "ml" : "g";
            nombre = a?.Nombre ?? $"Alimento {aid}";
            cantidad = CalculoConsumo.Cantidad(TipoCandidato.Alimento, g, a?.PorcionDescripcion ?? "", a?.PorcionGramos ?? 0, unidad);
            adv = a is null ? [] : Advertencias.Para(a, filtro, cat);
        }
        return new RegistroRespuesta(r.Id, r.Fecha, r.TipoComidaId, NombreComida(r.TipoComidaId), tipo, itemId, nombre,
            cantidad, g, unidad, (double)r.Kcal, (double)r.ProteinaG, (double)r.CarbohidratosG, (double)r.GrasaG,
            r.RecomendacionId ?? r.Recomendacion?.Id, r.CreadoEn,
            adv.Select(x => new AdvertenciaRespuesta(x.Codigo, x.Texto)).ToList());
    }
}
