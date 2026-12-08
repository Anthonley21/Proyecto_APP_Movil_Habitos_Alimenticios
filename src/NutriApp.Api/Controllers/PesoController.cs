using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 - 08.1 · Peso real, predicción y calibración. La meta de calorías (ACT-08) se calcula con una fórmula que
/// es una estimación; tu peso real dice si acertó. Te pesas (en ayunas, 2 veces por semana), la app compara con lo
/// que predecía y, los días 14, 21, 28… desde tu primer peso, corrige el gasto con un factor (pasos de ±5 %, entre
/// 0,85 y 1,15). Solo corrige si registraste tus comidas; si bajas demasiado rápido, sube las calorías.
/// </summary>
[ApiController]
[Route("api/peso")]
[Authorize]
[Produces("application/json")]
public sealed class PesoController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj, ILogger<PesoController> log)
    : ControladorConPerfil(db, proveedor, reloj)
{
    /// <summary>Días máximos del gráfico de predicción.</summary>
    private const int MaxDiasSerie = 366;

    /// <summary>
    /// Registra tu peso (uno por día: si ya hay uno ese día, se reemplaza). Si es el más reciente, pasa a ser tu peso
    /// actual. Si es de hoy y toca un ajuste, se evalúa la calibración y la respuesta trae el resultado.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<RegistroPesoRespuesta>(StatusCodes.Status201Created)]
    [ProducesResponseType<RegistroPesoRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Registrar(PesoSolicitud s, CancellationToken ct = default)
    {
        if (ValidarFecha(s.Fecha, nameof(s.Fecha), out var dia) is { } errorFecha) return errorFecha;
        var perfil = await PerfilParaModificar(ct);
        if (perfil is null) return PerfilNoExiste();

        var peso = Math.Round(s.PesoKg!.Value, 1, MidpointRounding.AwayFromZero);   // numeric(5,1)
        var existente = await Db.HistorialesPeso.FirstOrDefaultAsync(h => h.PerfilId == perfil.Id && h.Fecha == dia, ct);
        bool nuevo = existente is null;
        if (existente is null)
            Db.HistorialesPeso.Add(new HistorialPeso { PerfilId = perfil.Id, Fecha = dia, PesoKg = peso });
        else
            existente.PesoKg = peso;

        // El peso actual es el del último día registrado (un peso de días pasados no lo cambia)
        var ultimaFecha = await Db.HistorialesPeso.Where(h => h.PerfilId == perfil.Id)
            .Select(h => (DateOnly?)h.Fecha).MaxAsync(ct);
        if (ultimaFecha is null || dia >= ultimaFecha)
        {
            perfil.PesoKg = peso;
            perfil.ActualizadoEn = Reloj.GetUtcNow().UtcDateTime;
        }
        await Db.SaveChangesAsync(ct);

        // Calibración: solo con el peso de HOY (un peso de días pasados corrige el historial, no dispara ajustes)
        CalibracionRespuesta? calibracion = null;
        string? mensaje = null;
        var (inicio, ultimaEvaluacion) = await Fechas(perfil.Id, ct);
        if (dia == Hoy && inicio is DateOnly ini && Calibracion.TocaEvaluar(ini, Hoy, ultimaEvaluacion))
        {
            // null: la edad actual salió de 18 a 80 (los otros endpoints piden confirmarla con 409); no se evalúa
            var r = await Evaluar(perfil, ini, ct);
            if (r is { SeGuarda: false })
                mensaje = r.Explicacion;   // faltan pesos: se reintenta con el siguiente
            else if (r is not null)
            {
                var fila = new CalibracionEnergia
                {
                    PerfilId = perfil.Id, Fecha = r.Fecha, Desde = r.Desde, PesosUsados = r.PesosUsados,
                    Adherencia = D(r.Adherencia, 3), KcalConsumidasPromedio = D(r.KcalConsumidasPromedio, 1),
                    GastoEstimadoKcal = D(r.GastoEstimadoKcal, 1), GastoRealKcal = D(r.GastoRealKcal, 1),
                    CambioRealKg = D(r.CambioRealKg, 2), CambioPredichoKg = D(r.CambioPredichoKg, 2),
                    CambioPredichoSinCalibrarKg = D(r.CambioPredichoSinCalibrarKg, 2),
                    FactorAnterior = D(r.FactorAnterior, 3), Factor = D(r.Factor, 3), Motivo = r.Motivo,
                    Explicacion = r.Explicacion.Length > 400 ? r.Explicacion[..400] : r.Explicacion,
                    CreadoEn = Reloj.GetUtcNow().UtcDateTime,
                };
                Db.CalibracionesEnergia.Add(fila);
                perfil.FactorCalibracion = fila.Factor;
                await Db.SaveChangesAsync(ct);
                ultimaEvaluacion = fila.Fecha;
                calibracion = Mapear(fila);
                log.LogInformation("Calibración {Motivo} perfil {PerfilId}: {Antes} → {Despues}",
                    fila.Motivo, perfil.Id, fila.FactorAnterior, fila.Factor);
            }
        }

        var respuesta = new RegistroPesoRespuesta(new PesoRespuesta(dia, peso), perfil.PesoKg, perfil.FactorCalibracion,
            calibracion, mensaje, inicio is DateOnly i2 ? Calibracion.SiguienteAjuste(i2, Hoy, ultimaEvaluacion) : null);
        return nuevo ? CreatedAtAction(nameof(Listar), null, respuesta) : Ok(respuesta);
    }

    /// <summary>Tu historial de peso, el peso actual, el factor vigente y todos los ajustes con su explicación.</summary>
    /// <param name="desde">Opcional (sin valor: desde el primer peso)</param>
    /// <param name="hasta">Opcional (sin valor: hoy)</param>
    [HttpGet]
    [ProducesResponseType<PesosRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar([FromQuery] DateOnly? desde = null, [FromQuery] DateOnly? hasta = null,
        CancellationToken ct = default)
    {
        if (ValidarFecha(hasta, nameof(hasta), out var fin) is { } errorHasta) return errorHasta;
        if (desde > fin)
        {
            ModelState.AddModelError(nameof(desde), "«desde» no puede ser posterior a «hasta».");
            return ValidationProblem(ModelState);
        }
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var perfil = datos!.Perfil;

        var pesos = await Db.HistorialesPeso.AsNoTracking()
            .Where(h => h.PerfilId == perfil.Id && h.Fecha <= fin && (desde == null || h.Fecha >= desde))
            .ToListAsync(ct);
        var (inicio, ultimaEvaluacion) = await Fechas(perfil.Id, ct);
        return Ok(new PesosRespuesta(perfil.PesoKg, perfil.FactorCalibracion, inicio,
            inicio is DateOnly i ? Calibracion.SiguienteAjuste(i, Hoy, ultimaEvaluacion) : null,
            pesos.OrderBy(h => h.Fecha).Select(h => new PesoRespuesta(h.Fecha, h.PesoKg)).ToList(),
            await Calibraciones(perfil.Id, ct)));
    }

    /// <summary>
    /// Gráfico peso real frente a predicción, día a día desde tu primer peso: la predicción con la fórmula original
    /// (sin calibrar) y con el factor que estaba vigente cada día. También el error medio de las dos en las
    /// evaluaciones guardadas (cuánto se equivocó cada una frente a la báscula).
    /// </summary>
    /// <param name="hasta">Opcional (sin valor: hoy)</param>
    [HttpGet("prediccion")]
    [ProducesResponseType<PrediccionRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Prediccion([FromQuery] DateOnly? hasta = null, CancellationToken ct = default)
    {
        if (ValidarFecha(hasta, nameof(hasta), out var fin) is { } errorHasta) return errorHasta;
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var perfil = datos!.Perfil;
        var (_, errorEdad) = CalcularRequerimiento(perfil);
        if (errorEdad is not null) return errorEdad;

        var (inicio, ultimaEvaluacion) = await Fechas(perfil.Id, ct);
        var calibraciones = await Db.CalibracionesEnergia.AsNoTracking().Where(c => c.PerfilId == perfil.Id).ToListAsync(ct);
        calibraciones = calibraciones.OrderBy(c => c.Fecha).ToList();

        IReadOnlyList<PuntoPrediccion> serie = [];
        if (inicio is DateOnly ini && ini <= fin)
        {
            var desde = fin.DayNumber - ini.DayNumber + 1 > MaxDiasSerie ? fin.AddDays(-(MaxDiasSerie - 1)) : ini;
            var pesos = await Db.HistorialesPeso.AsNoTracking()
                .Where(h => h.PerfilId == perfil.Id && h.Fecha >= desde && h.Fecha <= fin)
                .ToListAsync(ct);
            var comidas = await ComidasPorDia(perfil.Id, desde, fin.AddDays(1), ct);
            // Los factores rigen desde el día de su evaluación; antes de la primera, 1
            var factores = calibraciones.Select(c => new FactorVigente(c.Fecha, (double)c.Factor)).ToList();
            serie = Calibracion.Serie(DatosRequerimiento.DesdePerfil(perfil, Hoy),
                fin, pesos.Select(h => new PesoDia(h.Fecha, (double)h.PesoKg)).ToList(), factores, comidas);
        }

        var evaluadas = calibraciones.Where(c => c.CambioRealKg is not null && c.CambioPredichoKg is not null
                                                 && c.CambioPredichoSinCalibrarKg is not null).ToList();
        ErrorPrediccionRespuesta? errorPrediccion = evaluadas.Count == 0 ? null : new(evaluadas.Count,
            R(evaluadas.Average(c => Math.Abs((double)(c.CambioRealKg!.Value - c.CambioPredichoSinCalibrarKg!.Value)))),
            R(evaluadas.Average(c => Math.Abs((double)(c.CambioRealKg!.Value - c.CambioPredichoKg!.Value)))));

        return Ok(new PrediccionRespuesta(inicio, fin, perfil.FactorCalibracion,
            inicio is DateOnly i ? Calibracion.SiguienteAjuste(i, Hoy, ultimaEvaluacion) : null,
            serie.Select(x => new PuntoPrediccionRespuesta(x.Fecha, x.PesoRealKg, x.PredichoSinCalibrarKg,
                x.PredichoCalibradoKg, x.Factor)).ToList(),
            errorPrediccion, calibraciones.Select(Mapear).ToList()));
    }

    /// <summary>
    /// Borra el peso de un día (por ejemplo, uno mal escrito). No se puede borrar el único peso que queda. Si era el
    /// más reciente, tu peso actual pasa a ser el anterior. Los ajustes ya hechos se mantienen.
    /// </summary>
    /// <param name="fecha">Día del peso (aaaa-mm-dd)</param>
    [HttpDelete("{fecha}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Borrar(DateOnly fecha, CancellationToken ct = default)
    {
        var perfil = await PerfilParaModificar(ct);
        if (perfil is null) return PerfilNoExiste();

        var pesos = await Db.HistorialesPeso.Where(h => h.PerfilId == perfil.Id).ToListAsync(ct);
        var borrar = pesos.FirstOrDefault(h => h.Fecha == fecha);
        if (borrar is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No hay un peso registrado ese día");
        if (pesos.Count == 1)
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Es tu único peso",
                detail: "Registra otro peso antes de borrar este (el cálculo de tu meta necesita al menos uno).");

        Db.HistorialesPeso.Remove(borrar);
        perfil.PesoKg = pesos.Where(h => h != borrar).MaxBy(h => h.Fecha)!.PesoKg;
        perfil.ActualizadoEn = Reloj.GetUtcNow().UtcDateTime;
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>Evalúa la calibración con los datos hasta hoy; null si la edad actual quedó fuera de 18 a 80.</summary>
    private async Task<ResultadoCalibracion?> Evaluar(PerfilUsuario perfil, DateOnly inicio, CancellationToken ct)
    {
        DatosRequerimiento datos;
        try
        {
            datos = DatosRequerimiento.DesdePerfil(perfil, Hoy);
            CalculadoraRequerimiento.Calcular(datos);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
        var p = ParametrosCalibracion.Predeterminados;
        var desde = Hoy.AddDays(-p.VentanaDias) > inicio.AddDays(p.DiasExcluidosInicio)
            ? Hoy.AddDays(-p.VentanaDias) : inicio.AddDays(p.DiasExcluidosInicio);
        var pesos = await Db.HistorialesPeso.AsNoTracking()
            .Where(h => h.PerfilId == perfil.Id && h.Fecha >= desde && h.Fecha <= Hoy)
            .ToListAsync(ct);
        var comidas = await ComidasPorDia(perfil.Id, desde, Hoy, ct);
        return Calibracion.Evaluar(datos, inicio, Hoy, pesos.Select(h => new PesoDia(h.Fecha, (double)h.PesoKg)).ToList(), comidas);
    }

    /// <summary>kcal registradas por día en [desde, hasta) y si el día tiene las 4 comidas.</summary>
    private async Task<Dictionary<DateOnly, ComidasDia>> ComidasPorDia(int perfilId, DateOnly desde, DateOnly hasta,
        CancellationToken ct)
    {
        // Consulta simple; la suma por día se hace en C#
        var filas = await Db.RegistrosComida.AsNoTracking()
            .Where(r => r.PerfilId == perfilId && r.Fecha >= desde && r.Fecha < hasta)
            .Select(r => new { r.Fecha, r.TipoComidaId, r.Kcal })
            .ToListAsync(ct);
        int comidasDelDia = ParametrosMotor.Predeterminados.Comidas.Count;
        return filas.GroupBy(f => f.Fecha).ToDictionary(g => g.Key, g => new ComidasDia(g.Key,
            (double)g.Sum(x => x.Kcal), g.Select(x => x.TipoComidaId).Distinct().Count() >= comidasDelDia));
    }

    /// <summary>Día del primer peso y de la última evaluación guardada.</summary>
    private async Task<(DateOnly? Inicio, DateOnly? UltimaEvaluacion)> Fechas(int perfilId, CancellationToken ct)
    {
        var inicio = await Db.HistorialesPeso.Where(h => h.PerfilId == perfilId).Select(h => (DateOnly?)h.Fecha).MinAsync(ct);
        var ultima = await Db.CalibracionesEnergia.Where(c => c.PerfilId == perfilId).Select(c => (DateOnly?)c.Fecha).MaxAsync(ct);
        return (inicio, ultima);
    }

    private async Task<List<CalibracionRespuesta>> Calibraciones(int perfilId, CancellationToken ct)
    {
        var filas = await Db.CalibracionesEnergia.AsNoTracking().Where(c => c.PerfilId == perfilId).ToListAsync(ct);
        return filas.OrderBy(c => c.Fecha).Select(Mapear).ToList();
    }

    private Task<PerfilUsuario?> PerfilParaModificar(CancellationToken ct)
    {
        var id = User.IdUsuario();
        return Db.PerfilesUsuario.FirstOrDefaultAsync(p => p.UsuarioId == id, ct);
    }

    private ObjectResult PerfilNoExiste() => Problem(statusCode: StatusCodes.Status404NotFound,
        title: "Aún no tienes perfil", detail: "Créalo con POST /api/perfil.");

    private static CalibracionRespuesta Mapear(CalibracionEnergia c) => new(c.Fecha, c.Desde, c.Motivo, c.Explicacion,
        c.FactorAnterior, c.Factor, c.CambioRealKg, c.CambioPredichoKg, c.CambioPredichoSinCalibrarKg, c.Adherencia,
        c.PesosUsados, c.KcalConsumidasPromedio, c.GastoEstimadoKcal, c.GastoRealKcal);

    private static decimal D(double x, int decimales) => Math.Round((decimal)x, decimales, MidpointRounding.AwayFromZero);
    private static decimal? D(double? x, int decimales) => x is null ? null : D(x.Value, decimales);
    private static double R(double x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
}
