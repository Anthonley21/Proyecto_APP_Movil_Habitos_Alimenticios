using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-12 - 08.1 · Agua: cuánta debes tomar (meta del médico, o la general por sexo ajustada por actividad), lo que
/// llevas, las tomas antes de comer (objetivo "bajar") y los avisos. Aquí solo está el registro MANUAL; el registro
/// con foto (ACT-07.2) queda para cuando el modelo esté entrenado.
/// </summary>
[ApiController]
[Route("api/agua")]
[Authorize]
[Produces("application/json")]
public sealed class AguaController(NutriAppDbContext db, IProveedorCatalogo proveedor, TimeProvider reloj)
    : ControladorConPerfil(db, proveedor, reloj)
{
    private static ParametrosHidratacion P => ParametrosHidratacion.Predeterminados;

    /// <summary>
    /// Agua de un día: tu meta y de dónde sale, lo que llevas (solo registros confirmados), las tomas antes de comer
    /// y los avisos (poca agua; hipotensión sin meta del médico).
    /// </summary>
    /// <param name="fecha">Opcional (sin valor: hoy)</param>
    [HttpGet]
    [ProducesResponseType<AguaDiaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Dia([FromQuery] DateOnly? fecha = null, CancellationToken ct = default)
    {
        if (ValidarFecha(fecha, nameof(fecha), out var dia) is { } errorFecha) return errorFecha;
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var perfil = datos!.Perfil;

        var recordatorio = await Db.RecordatoriosAgua.AsNoTracking().FirstOrDefaultAsync(r => r.PerfilId == perfil.Id, ct)
            ?? NuevoRecordatorio(perfil.Id);
        var registros = await Db.RegistrosAgua.AsNoTracking()
            .Where(r => r.PerfilId == perfil.Id && r.Fecha == dia)
            .ToListAsync(ct);
        registros = registros.OrderBy(r => r.FechaHoraConsumo).ThenBy(r => r.Id).ToList();

        var meta = Hidratacion.Meta(perfil.Sexo, (double)perfil.FactorActividad, perfil.MetaAguaMl, NivelActividad(perfil));
        int consumido = registros.Where(r => r.Estado == EstadoRegistroAgua.Confirmado).Sum(r => r.CantidadMl ?? 0);
        int edad = CalculadoraRequerimiento.EdadActual(perfil.Edad, perfil.EdadRegistradaEn, Hoy);
        var tomas = Hidratacion.TomasAntesDeComer(perfil.Objetivo, edad, meta.Ml, recordatorio.HorasComida());

        var avisos = new List<AvisoSalud>();
        var ahora = TimeOnly.FromDateTime(Reloj.GetLocalNow().DateTime);
        if (Hidratacion.AvisoPocaAgua(consumido, meta.Ml, dia == Hoy, ahora, recordatorio.HoraInicio, recordatorio.HoraFin)
            is { } pocaAgua)
            avisos.Add(pocaAgua);
        avisos.AddRange(CondicionesSinRegla.AvisosAgua(await CargarCondiciones(perfil.Id, ct), perfil.MetaAguaMl is not null));

        return Ok(new AguaDiaRespuesta(dia,
            new MetaAguaRespuesta(meta.Ml, meta.Origen, meta.BaseMl, meta.FactorActividad, meta.Explicacion),
            consumido, Math.Round(100.0 * consumido / meta.Ml, 1, MidpointRounding.AwayFromZero),
            Math.Max(0, meta.Ml - consumido),
            registros.Select(Mapear).ToList(),
            tomas.Select(t => new TomaAguaRespuesta(t.Comida, t.Hora, t.Ml, t.Texto)).ToList(),
            Mapear(avisos)));
    }

    /// <summary>Registra agua que tomaste (manual: queda confirmada y suma al día).</summary>
    [HttpPost]
    [ProducesResponseType<RegistroAguaRespuesta>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Registrar(RegistroAguaSolicitud s, CancellationToken ct = default)
    {
        var ahora = Reloj.GetUtcNow();
        var cuando = s.FechaHora ?? ahora;
        if (cuando > ahora.AddMinutes(1))   // 1 minuto de margen por relojes desfasados
            ModelState.AddModelError(nameof(s.FechaHora), "La hora no puede ser futura.");
        var dia = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(cuando, Reloj.LocalTimeZone).DateTime);
        if (dia < Hoy.AddDays(-DiasHaciaAtras))
            ModelState.AddModelError(nameof(s.FechaHora), $"La fecha no puede ser de hace más de {DiasHaciaAtras} días.");
        // ACT-19: la foto tiene que ser de hoy (una foto vieja de la galería no cuenta)
        if (s.Foto?.FechaToma is { } tomada)
        {
            var diaFoto = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(tomada, Reloj.LocalTimeZone).DateTime);
            if (diaFoto != Hoy || tomada > ahora.AddMinutes(5))
                ModelState.AddModelError("Foto", "Esa foto no es de hoy. Toma una foto nueva de tu vaso con agua.");
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;

        byte[]? sha = s.Foto is null ? null : Convert.FromHexString(s.Foto.Sha256!);
        if (s.Foto is not null && await FotoRepetida(datos!.Perfil.Id, sha!, s.Foto, ct))
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Foto repetida",
                detail: "Ya usaste esta foto para registrar agua. Toma una foto nueva de tu vaso con agua.");

        var r = new RegistroAgua
        {
            PerfilId = datos!.Perfil.Id, FechaHoraConsumo = cuando.UtcDateTime, Fecha = dia, CantidadMl = s.CantidadMl,
            Origen = s.VerificadoConFoto == true ? OrigenAgua.Foto : OrigenAgua.Manual,
            Estado = EstadoRegistroAgua.Confirmado, CreadoEn = ahora.UtcDateTime,
        };
        if (s.Foto is { } f)
        {
            r.Origen = OrigenAgua.Foto;
            r.Foto = new FotoAgua
            {
                PerfilId = datos!.Perfil.Id, HashSha256 = sha!, HashPerceptual = f.HashPerceptual ?? 0,
                // Sin EXIF (capturas): la hora de llegada; así se cumple el índice único (perfil, fecha de toma)
                FechaTomaExif = (f.FechaToma ?? ahora).UtcDateTime,
                MarcaDispositivo = f.Marca, ModeloDispositivo = f.Modelo,
                AnchoPx = f.AnchoPx, AltoPx = f.AltoPx, TamanoBytes = f.TamanoBytes, RecibidaEn = ahora.UtcDateTime,
                EsAgua = true, Confianza = f.Confianza is { } c ? Math.Round(c, 2) : null,
                ModeloAnalisis = f.ModeloAnalisis, AnalizadaEn = ahora.UtcDateTime,
            };
        }
        Db.RegistrosAgua.Add(r);
        await Db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Dia), new { fecha = dia.ToString("yyyy-MM-dd") }, Mapear(r));
    }

    /// <summary>Distancia máxima (bits distintos de 64) para considerar dos fotos sin EXIF la misma imagen.</summary>
    internal const int DistanciaMaximaPerceptual = 4;

    /// <summary>
    /// ACT-19 · ¿Esta persona ya usó esta foto? El mismo archivo (SHA-256), otra foto con la misma fecha de toma del
    /// EXIF, o, si la foto no trae fecha (captura o imagen guardada otra vez), una imagen casi igual (hash perceptual).
    /// El hash perceptual solo se compara sin EXIF: dos fotos reales del mismo vaso en la misma mesa se parecen mucho
    /// y no deben rechazarse.
    /// </summary>
    private async Task<bool> FotoRepetida(int perfilId, byte[] sha, HuellaFotoSolicitud f, CancellationToken ct)
    {
        var previas = await Db.FotosAgua.AsNoTracking().Where(x => x.PerfilId == perfilId)
            .Select(x => new { x.HashSha256, x.HashPerceptual, x.FechaTomaExif }).ToListAsync(ct);
        var fecha = f.FechaToma?.UtcDateTime;
        foreach (var p in previas)
        {
            if (p.HashSha256.SequenceEqual(sha))
                return true;
            if (fecha is { } d && p.FechaTomaExif == d)
                return true;
            if (fecha is null && f.HashPerceptual is { } h && h != 0 && p.HashPerceptual != 0 &&
                System.Numerics.BitOperations.PopCount((ulong)(h ^ p.HashPerceptual)) <= DistanciaMaximaPerceptual)
                return true;
        }
        return false;
    }

    /// <summary>Borra un registro de agua propio (si tenía foto, la foto también).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Borrar(int id, CancellationToken ct = default)
    {
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var r = await Db.RegistrosAgua.FirstOrDefaultAsync(x => x.Id == id && x.PerfilId == datos!.Perfil.Id, ct);
        if (r is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "No existe ese registro de agua");
        Db.RegistrosAgua.Remove(r);
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Meta de agua que indicó tu médico (por ejemplo, con hipotensión o restricción de líquidos). Manda sobre la
    /// meta general. Envía metaMl = null para volver a la general.
    /// </summary>
    [HttpPut("meta")]
    [ProducesResponseType<MetaAguaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CambiarMeta(MetaAguaSolicitud s, CancellationToken ct = default)
    {
        var perfil = await PerfilParaModificar(ct);
        if (perfil is null) return PerfilNoExiste();
        perfil.MetaAguaMl = s.MetaMl;
        perfil.ActualizadoEn = Reloj.GetUtcNow().UtcDateTime;
        await Db.SaveChangesAsync(ct);
        var m = Hidratacion.Meta(perfil.Sexo, (double)perfil.FactorActividad, perfil.MetaAguaMl, NivelActividad(perfil));
        return Ok(new MetaAguaRespuesta(m.Ml, m.Origen, m.BaseMl, m.FactorActividad, m.Explicacion));
    }

    /// <summary>Recordatorios de agua y horas de tus comidas (si no los configuraste, los valores iniciales).</summary>
    [HttpGet("recordatorios")]
    [ProducesResponseType<RecordatorioAguaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Recordatorios(CancellationToken ct = default)
    {
        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var guardado = await Db.RecordatoriosAgua.AsNoTracking().FirstOrDefaultAsync(r => r.PerfilId == datos!.Perfil.Id, ct);
        return Ok(Mapear(guardado ?? NuevoRecordatorio(datos!.Perfil.Id), guardado is not null));
    }

    /// <summary>
    /// Guarda los recordatorios y las horas habituales de tus comidas (las tomas antes de comer son 30 minutos
    /// antes). Las comidas van en orden: desayuno, almuerzo, cena.
    /// </summary>
    [HttpPut("recordatorios")]
    [ProducesResponseType<RecordatorioAguaRespuesta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GuardarRecordatorios(RecordatorioAguaSolicitud s, CancellationToken ct = default)
    {
        if (s.HoraFin <= s.HoraInicio)
            ModelState.AddModelError(nameof(s.HoraFin), "La hora de fin debe ser posterior a la de inicio.");
        if (!(s.HoraDesayuno < s.HoraAlmuerzo && s.HoraAlmuerzo < s.HoraCena))
            ModelState.AddModelError(nameof(s.HoraAlmuerzo), "Las comidas van en orden: desayuno, almuerzo y cena.");
        if (s.HoraDesayuno < HoraMinimaComida)
            ModelState.AddModelError(nameof(s.HoraDesayuno), "El desayuno debe ser a partir de las 03:00.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (datos, error) = await CargarPerfil(ct);
        if (error is not null) return error;
        var r = await Db.RecordatoriosAgua.FirstOrDefaultAsync(x => x.PerfilId == datos!.Perfil.Id, ct);
        if (r is null)
        {
            r = NuevoRecordatorio(datos!.Perfil.Id);
            Db.RecordatoriosAgua.Add(r);
        }
        r.Activo = s.Activo;
        r.HoraInicio = s.HoraInicio!.Value;
        r.HoraFin = s.HoraFin!.Value;
        r.IntervaloMin = s.IntervaloMin;
        r.HoraDesayuno = s.HoraDesayuno!.Value;
        r.HoraAlmuerzo = s.HoraAlmuerzo!.Value;
        r.HoraCena = s.HoraCena!.Value;
        r.ActualizadoEn = Reloj.GetUtcNow().UtcDateTime;
        await Db.SaveChangesAsync(ct);
        return Ok(Mapear(r, true));
    }

    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Antes de las 03:00 la base pondría la hora por defecto al crear la fila (un TimeOnly 00:00 es el "sin valor"
    /// de EF), y además no es una hora de desayuno.
    /// </summary>
    private static readonly TimeOnly HoraMinimaComida = new(3, 0);

    private RecordatorioAgua NuevoRecordatorio(int perfilId) => new()
    {
        PerfilId = perfilId,
        HoraInicio = P.RecordatorioInicio,
        HoraFin = P.RecordatorioFin,
        HoraDesayuno = P.HorasComida["desayuno"],
        HoraAlmuerzo = P.HorasComida["almuerzo"],
        HoraCena = P.HorasComida["cena"],
        ActualizadoEn = Reloj.GetUtcNow().UtcDateTime,
    };

    private Task<PerfilUsuario?> PerfilParaModificar(CancellationToken ct)
    {
        var id = User.IdUsuario();
        return Db.PerfilesUsuario.FirstOrDefaultAsync(p => p.UsuarioId == id, ct);
    }

    private ObjectResult PerfilNoExiste() => Problem(statusCode: StatusCodes.Status404NotFound,
        title: "Aún no tienes perfil", detail: "Créalo con POST /api/perfil.");

    private static string NivelActividad(PerfilUsuario p) => ParametrosMotor.Predeterminados.NivelesActividad
        .MinBy(n => Math.Abs(n.Factor - (double)p.FactorActividad))!.Clave;

    private static RegistroAguaRespuesta Mapear(RegistroAgua r) =>
        new(r.Id, r.FechaHoraConsumo, r.CantidadMl, r.Origen, r.Estado);

    private static RecordatorioAguaRespuesta Mapear(RecordatorioAgua r, bool guardado) =>
        new(r.Activo, r.HoraInicio, r.HoraFin, r.IntervaloMin, r.HoraDesayuno, r.HoraAlmuerzo, r.HoraCena, guardado);
}
