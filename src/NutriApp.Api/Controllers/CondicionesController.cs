using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-09.2 · Catálogo de condiciones de salud sin regla (hipoglucemia, hipotensión) para la pantalla del perfil.
/// Se marcan en POST/PUT /api/perfil (campo "condiciones"), con la indicación del médico. NO cambian el menú.
/// </summary>
[ApiController]
[Route("api/condiciones")]
[Authorize]
[Produces("application/json")]
public sealed class CondicionesController(NutriAppDbContext db) : ControllerBase
{
    /// <summary>Lista de condiciones que se pueden registrar en el perfil.</summary>
    [HttpGet]
    [ProducesResponseType<List<CondicionRespuesta>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar(CancellationToken ct = default)
    {
        var lista = await db.CondicionesSalud.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => new CondicionRespuesta(c.Id, c.Clave, c.Nombre, c.Descripcion, false))
            .ToListAsync(ct);
        return Ok(lista);
    }
}
