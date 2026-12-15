using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-23.1 · Estado del servicio. La app lo pide apenas se abre, antes de iniciar sesión: si hay un aviso de
/// mantenimiento o de fin del servicio vigente, lo muestra en una pantalla que no se puede cerrar.
/// </summary>
[ApiController]
[Route("api/estado")]
[AllowAnonymous]
[Produces("application/json")]
public sealed class EstadoController(NutriAppDbContext db, TimeProvider reloj) : ControllerBase
{
    /// <summary>Los avisos de bloqueo vigentes (como máximo 2), del más nuevo al más antiguo. Vacío = todo normal.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<List<AvisoBloqueo>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Bloqueos(CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var avisos = await db.Avisos.AsNoTracking()
            .Where(a => a.Activo && a.Tipo != TiposAviso.Normal
                        && (a.Desde == null || a.Desde <= ahora) && (a.Hasta == null || a.Hasta >= ahora))
            .OrderByDescending(a => a.CreadoEn)
            .Take(BotonesAviso.MaxBloqueos)
            .ToListAsync(ct);
        return Ok(avisos.Select(a => new AvisoBloqueo(a.Id, a.Tipo, a.Titulo, a.Mensaje, BotonesAviso.Leer(a.BotonesJson),
            a.Hasta is { } h ? new DateTimeOffset(DateTime.SpecifyKind(h, DateTimeKind.Utc)) : null)).ToList());
    }
}
