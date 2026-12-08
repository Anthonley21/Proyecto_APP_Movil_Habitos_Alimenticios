using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 · Progreso: energía consumida frente a la meta (ACT-08), por día y por comida, con el mismo margen de
/// ±10 % del motor, y el historial de peso. La meta es la de tu perfil ACTUAL (si cambias el perfil, los días
/// anteriores se comparan con la meta nueva).
/// </summary>
[ApiController]
[Route("api/progreso")]
[Authorize]
[Produces("application/json")]
public sealed class ProgresoController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControladorConPerfil(db, proveedor, reloj)
{
    /// <summary>Días máximos de un periodo.</summary>
    private const int MaxDias = 92;

    /// <summary>
    /// Progreso de un día: kcal y macronutrientes consumidos frente a la meta, cuánto falta, y cómo va cada comida.
    /// También el sodio (límite OMS de 2000 mg) y los azúcares registrados.
    /// </summary>
    /// <param name="fecha">Opcional (sin valor: hoy)</param>
    [HttpGet("dia")]
    [ProducesResponseType<ProgresoDiaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Dia([FromQuery] DateOnly? fecha = null, CancellationToken ct = default)
    {
        if (ValidarFecha(fecha, nameof(fecha), out var dia) is { } errorFecha) return errorFecha;
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var (req, errorEdad) = CalcularRequerimiento(datos!.Perfil);
        if (errorEdad is not null) return errorEdad;

        var registros = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.PerfilId == datos.Perfil.Id && r.Fecha == dia)
            .ToListAsync(ct);

        // kcal y macros: la copia guardada en el registro. Sodio y azúcares: del catálogo (el registro no los guarda).
        var cat = datos.Catalogo;
        var consumos = registros.Select(r =>
        {
            double g = (double)r.Gramos;
            Nutrientes? delCatalogo = r.PlatoId is int pid
                ? (cat.Plato(pid) is { } p ? CalculoConsumo.DePlato(p, g) : null)
                : (cat.Alimento(r.AlimentoId ?? 0) is { } a ? CalculoConsumo.DeAlimento(a, g) : null);
            return new Consumo(r.TipoComidaId, new Nutrientes((double)r.Kcal, (double)r.ProteinaG,
                (double)r.CarbohidratosG, (double)r.GrasaG, delCatalogo?.AzucaresG, delCatalogo?.SodioMg));
        }).ToList();

        var p = CalculadoraProgreso.Dia(dia, req!, consumos);

        // ACT-09.2: con hipoglucemia, recordar las comidas que aún no tienen registros
        var sinRegistro = p.Comidas.Where(c => c.Registros == 0).Select(c => c.Comida).ToList();
        var avisosSalud = CondicionesSinRegla.AvisosProgreso(await CargarCondiciones(datos.Perfil.Id, ct), sinRegistro);

        return Ok(new ProgresoDiaRespuesta(p.Fecha, p.KcalObjetivo, p.KcalConsumidas, p.Porcentaje, p.KcalRestantes, p.Estado,
            Macros(p.MacrosObjetivo), Macros(p.MacrosConsumidos), p.SodioMg, p.SodioCompleto, p.SodioMaxMg,
            p.AzucaresG, p.AzucaresLibresMaxG,
            p.Comidas.Select(c => new ProgresoComidaRespuesta(c.TipoComidaId, c.Comida, c.MetaKcal, c.KcalConsumidas,
                c.Porcentaje, c.Registros, c.Estado)).ToList(),
            Mapear(avisosSalud)));
    }

    /// <summary>
    /// Progreso de un periodo (gráfico): kcal de cada día frente a la meta, cuántos días quedaron dentro de la meta
    /// (% de cumplimiento) y el peso registrado.
    /// </summary>
    /// <param name="desde">Opcional (sin valor: 6 días antes de "hasta", o sea una semana)</param>
    /// <param name="hasta">Opcional (sin valor: hoy)</param>
    [HttpGet]
    [ProducesResponseType<ProgresoPeriodoRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Periodo([FromQuery] DateOnly? desde = null, [FromQuery] DateOnly? hasta = null,
        CancellationToken ct = default)
    {
        if (ValidarFecha(hasta, nameof(hasta), out var fin) is { } errorHasta) return errorHasta;
        var inicio = desde ?? fin.AddDays(-6);
        if (inicio > fin)
            ModelState.AddModelError(nameof(desde), "«desde» no puede ser posterior a «hasta».");
        else if (fin.DayNumber - inicio.DayNumber + 1 > MaxDias)
            ModelState.AddModelError(nameof(desde), $"El periodo puede tener hasta {MaxDias} días.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var (req, errorEdad) = CalcularRequerimiento(datos!.Perfil);
        if (errorEdad is not null) return errorEdad;
        var perfilId = datos.Perfil.Id;

        // Consultas simples; la suma por día se hace en C#
        var registros = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.PerfilId == perfilId && r.Fecha >= inicio && r.Fecha <= fin)
            .Select(r => new { r.Fecha, r.Kcal })
            .ToListAsync(ct);
        var kcalPorDia = registros.GroupBy(r => r.Fecha).ToDictionary(g => g.Key, g => (double)g.Sum(x => x.Kcal));

        var pesos = await Db.HistorialesPeso.AsNoTracking()
            .Where(h => h.PerfilId == perfilId && h.Fecha >= inicio && h.Fecha <= fin)
            .ToListAsync(ct);

        var p = CalculadoraProgreso.Periodo(inicio, fin, req!.KcalDia, kcalPorDia);
        return Ok(new ProgresoPeriodoRespuesta(p.Desde, p.Hasta, req.KcalDia, p.DiasConRegistros, p.DiasDentroMeta,
            p.PorcentajeCumplimiento, p.PromedioKcal,
            p.Dias.Select(d => new DiaProgresoRespuesta(d.Fecha, d.KcalConsumidas, d.Porcentaje, d.Estado)).ToList(),
            pesos.OrderBy(h => h.Fecha).Select(h => new PesoRespuesta(h.Fecha, h.PesoKg)).ToList()));
    }

    private static MacrosRespuesta Macros(Macronutrientes m) => new(m.ProteinaG, m.CarbohidratosG, m.GrasaG);
}
