using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Api.Seguridad;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>Cuenta propia: cerrar sesión, ver todos mis datos y eliminar la cuenta (derechos LOPDP).</summary>
[ApiController]
[Route("api/cuenta")]
[Authorize]
[Produces("application/json")]
public sealed class CuentaController(
    UserManager<IdentityUser> usuarios,
    NutriAppDbContext db,
    TimeProvider reloj,
    ILogger<CuentaController> log) : ControllerBase
{
    /// <summary>Invalida TODOS los tokens de la cuenta (en todos los dispositivos).</summary>
    [HttpPost("cerrar-sesion")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CerrarSesion()
    {
        var usuario = await usuarios.FindByIdAsync(User.IdUsuario());
        if (usuario is null)
            return Unauthorized();
        await usuarios.UpdateSecurityStampAsync(usuario);
        return NoContent();
    }

    /// <summary>
    /// ACT-21 · Renueva una sesión de «Mantener mi sesión iniciada»: entrega un token nuevo con la misma duración.
    /// La app lo pide al abrirse cuando al token le quedan menos de 30 días. Los tokens normales (30 minutos) no se
    /// renuevan: hay que iniciar sesión otra vez.
    /// </summary>
    [HttpPost("renovar")]
    [ProducesResponseType<TokenEmitido>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Renovar([FromServices] ServicioTokens tokens)
    {
        if (User.FindFirst(ClaimsToken.Recordar)?.Value != "1")
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Esta sesión no se renueva",
                detail: "Solo se renuevan las sesiones con «Mantener mi sesión iniciada». Inicia sesión otra vez.");
        var usuario = await usuarios.FindByIdAsync(User.IdUsuario());
        if (usuario is null)
            return Unauthorized();
        return Ok(tokens.Crear(usuario, recordar: true));
    }

    /// <summary>Todo lo que NutriApp guarda de ti (derecho de acceso): cuenta, perfil, pesos, registros, elecciones y agua (ACT-07.2).</summary>
    [HttpGet("mis-datos")]
    [ProducesResponseType<MisDatosRespuesta>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MisDatos()
    {
        var usuario = await usuarios.FindByIdAsync(User.IdUsuario());
        if (usuario is null)
            return Unauthorized();

        var claims = await usuarios.GetClaimsAsync(usuario);
        var consentimiento = claims.FirstOrDefault(c => c.Type == AuthController.ClaimConsentimiento)?.Value;
        DateTimeOffset? fechaConsentimiento = DateTimeOffset.TryParse(consentimiento, CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var f) ? f : null;

        var hoy = DateOnly.FromDateTime(reloj.GetLocalNow().DateTime);
        var perfil = await db.PerfilesUsuario.FirstOrDefaultAsync(p => p.UsuarioId == usuario.Id);
        List<PesoRespuesta> historial = perfil is null
            ? []
            : await db.HistorialesPeso.Where(h => h.PerfilId == perfil.Id)
                .OrderBy(h => h.Fecha)
                .Select(h => new PesoRespuesta(h.Fecha, h.PesoKg))
                .ToListAsync();

        // ACT-12: también lo que registró y las recomendaciones que eligió (se ordena ANTES de proyectar)
        List<RegistroComidaDatos> registros = perfil is null
            ? []
            : await db.RegistrosComida.Where(r => r.PerfilId == perfil.Id)
                .OrderBy(r => r.Fecha).ThenBy(r => r.Id)
                .Select(r => new RegistroComidaDatos(r.Fecha, r.TipoComidaId, r.AlimentoId, r.PlatoId, r.Gramos, r.Kcal,
                    r.ProteinaG, r.CarbohidratosG, r.GrasaG, r.RecomendacionId, r.CreadoEn))
                .ToListAsync();
        List<RecomendacionDatos> recomendaciones = perfil is null
            ? []
            : await db.Recomendaciones.Where(r => r.PerfilId == perfil.Id)
                .OrderBy(r => r.Fecha).ThenBy(r => r.Id)
                .Select(r => new RecomendacionDatos(r.Id, r.Fecha, r.TipoComidaId, r.AlimentoId, r.PlatoId, r.Posicion,
                    r.Similitud, r.Gramos, r.Kcal, r.Explicacion, r.Elegida, r.CreadoEn))
                .ToListAsync();

        // ACT-07.2: agua registrada (con los metadatos de la foto) y recordatorios
        List<RegistroAguaDatos> agua = perfil is null
            ? []
            : await db.RegistrosAgua.Where(r => r.PerfilId == perfil.Id)
                .OrderBy(r => r.FechaHoraConsumo).ThenBy(r => r.Id)
                .Select(r => new RegistroAguaDatos(r.FechaHoraConsumo, r.Fecha, r.CantidadMl, r.Origen, r.Estado, r.CreadoEn,
                    r.Foto == null ? null : new FotoAguaDatos(r.Foto.FechaTomaExif, r.Foto.MarcaDispositivo,
                        r.Foto.ModeloDispositivo, r.Foto.AnchoPx, r.Foto.AltoPx, r.Foto.VolumenEstimadoMl, r.Foto.EsAgua,
                        r.Foto.Confianza, r.Foto.ModeloAnalisis, r.Foto.ClaveArchivo == null)))
                .ToListAsync();
        var recordatorio = perfil is null
            ? null
            : await db.RecordatoriosAgua.Where(r => r.PerfilId == perfil.Id)
                .Select(r => new RecordatorioAguaDatos(r.Activo, r.HoraInicio, r.HoraFin, r.IntervaloMin,
                    r.HoraDesayuno, r.HoraAlmuerzo, r.HoraCena))
                .FirstOrDefaultAsync();

        // ACT-12 - 08.1: ajustes de la meta con el peso real (se ordena ANTES de proyectar)
        List<CalibracionDatos> calibraciones = perfil is null
            ? []
            : await db.CalibracionesEnergia.Where(c => c.PerfilId == perfil.Id)
                .OrderBy(c => c.Fecha)
                .Select(c => new CalibracionDatos(c.Fecha, c.Desde, c.PesosUsados, c.Adherencia, c.KcalConsumidasPromedio,
                    c.GastoEstimadoKcal, c.GastoRealKcal, c.CambioRealKg, c.CambioPredichoKg, c.CambioPredichoSinCalibrarKg,
                    c.FactorAnterior, c.Factor, c.Motivo, c.Explicacion, c.CreadoEn))
                .ToListAsync();

        return Ok(new MisDatosRespuesta(
            usuario.Email ?? string.Empty,
            fechaConsentimiento,
            perfil is null ? null : await Mapeo.APerfil(db, perfil, hoy),
            historial,
            registros,
            recomendaciones,
            perfil?.MetaAguaMl,
            agua,
            recordatorio,
            perfil?.FactorCalibracion,
            calibraciones));
    }

    /// <summary>
    /// Elimina la cuenta y TODOS sus datos (perfil, alérgenos, historial, recomendaciones, registros),
    /// en cascada desde la base. Pide la contraseña para evitar borrados con un token robado.
    /// </summary>
    [HttpPost("eliminar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Eliminar(ConfirmarContrasenaSolicitud s)
    {
        var usuario = await usuarios.FindByIdAsync(User.IdUsuario());
        if (usuario is null)
            return Unauthorized();

        if (!await usuarios.CheckPasswordAsync(usuario, s.Contrasena))
        {
            await usuarios.AccessFailedAsync(usuario);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Contraseña incorrecta");
        }

        var r = await usuarios.DeleteAsync(usuario);
        if (!r.Succeeded)
            return Problem(statusCode: StatusCodes.Status500InternalServerError, title: "No se pudo eliminar la cuenta");

        log.LogInformation("Cuenta eliminada {UsuarioId}", usuario.Id);
        return NoContent();
    }
}
