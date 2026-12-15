using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Contratos;
using NutriApp.Api.Seguridad;
using NutriApp.Domain.Entidades;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-23 · Avisos para la persona: los que están activos, dentro de sus fechas, que ella todavía no respondió y para
/// los que ya cumple los días de uso pedidos. La app muestra el primero en una ventana; al tocar un botón se guarda la
/// respuesta y ese aviso ya no vuelve a salir.
/// </summary>
[ApiController]
[Route("api/avisos")]
[Authorize]
[Produces("application/json")]
public sealed class AvisosController(NutriAppDbContext db, TimeProvider reloj) : ControllerBase
{
    /// <summary>Los avisos pendientes para la persona del token (del más antiguo al más nuevo).</summary>
    [HttpGet]
    [ProducesResponseType<List<AvisoParaUsuario>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Pendientes(CancellationToken ct)
    {
        var usuario = User.IdUsuario();
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var respondidos = db.AvisosRespuestas.Where(r => r.UsuarioId == usuario).Select(r => r.AvisoId);
        var avisos = await db.Avisos.AsNoTracking()
            .Where(a => a.Activo && a.Tipo == TiposAviso.Normal && (a.Desde == null || a.Desde <= ahora) && (a.Hasta == null || a.Hasta >= ahora)
                        && !respondidos.Contains(a.Id))
            .OrderBy(a => a.CreadoEn)
            .ToListAsync(ct);
        if (avisos.Count == 0)
            return Ok(new List<AvisoParaUsuario>());

        var dias = avisos.Any(a => a.DiasMinimosUso > 0) ? await BotonesAviso.DiasDeUsoAsync(db, usuario, ct) : 0;
        // ACT-23.1: los avisos para correos específicos solo le salen a esas cuentas
        var correo = avisos.Any(a => a.Correos is not null)
            ? BotonesAviso.Normalizar(await db.Users.Where(u => u.Id == usuario).Select(u => u.Email).FirstOrDefaultAsync(ct))
            : null;
        return Ok(avisos.Where(a => a.DiasMinimosUso <= dias && BotonesAviso.EsPara(a.Correos, correo))
            .Select(a => new AvisoParaUsuario(a.Id, a.Titulo, a.Mensaje, BotonesAviso.Leer(a.BotonesJson), a.UnaSolaVez))
            .ToList());
    }

    /// <summary>Guarda qué botón tocó la persona. Desde ahí el aviso ya no se le muestra.</summary>
    [HttpPost("{id:int}/respuesta")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Responder(int id, RespuestaAvisoSolicitud s, CancellationToken ct)
    {
        var usuario = User.IdUsuario();
        var aviso = await db.Avisos.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (aviso is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ese aviso no existe");
        var botones = BotonesAviso.Leer(aviso.BotonesJson);
        if (s.Boton >= botones.Count)
        {
            ModelState.AddModelError(nameof(s.Boton), "Ese botón no existe en el aviso.");
            return ValidationProblem(ModelState);
        }
        var fila = await db.AvisosRespuestas.FirstOrDefaultAsync(r => r.AvisoId == id && r.UsuarioId == usuario, ct);
        if (fila is { Boton: not null })
            return NoContent();   // ya respondió (por ejemplo, tocó dos veces): no pasa nada
        if (fila is null)
        {
            fila = new AvisoRespuesta { AvisoId = id, UsuarioId = usuario };
            db.AvisosRespuestas.Add(fila);
        }
        // Si ya estaba como «visto» (aviso de una sola vez), se completa con el botón que tocó
        fila.Boton = s.Boton;
        fila.Accion = botones[s.Boton].Accion;
        fila.RespondidoEn = reloj.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// La app avisa que mostró un aviso de una sola vez: desde ahí ya no sale aunque la persona no toque nada.
    /// En los avisos «hasta que toque un botón» no hace nada.
    /// </summary>
    [HttpPost("{id:int}/visto")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Visto(int id, CancellationToken ct)
    {
        var usuario = User.IdUsuario();
        var aviso = await db.Avisos.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (aviso is null)
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ese aviso no existe");
        if (!aviso.UnaSolaVez || await db.AvisosRespuestas.AnyAsync(r => r.AvisoId == id && r.UsuarioId == usuario, ct))
            return NoContent();
        db.AvisosRespuestas.Add(new AvisoRespuesta
        {
            AvisoId = id, UsuarioId = usuario, Boton = null, Accion = "visto", RespondidoEn = reloj.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

/// <summary>
/// ACT-23 · Administración de avisos desde la página /admin/avisos.html. No usa el token de una persona: pide la clave
/// de administración en la cabecera <c>X-Clave-Admin</c>, que vive solo en la variable de entorno <c>Admin__Clave</c>
/// del servidor. Sin esa variable, estos endpoints no existen (404).
/// </summary>
[ApiController]
[Route("api/admin/avisos")]
[AllowAnonymous]
[EnableRateLimiting(ConfiguracionSeguridad.PoliticaAutenticacion)]   // frena a quien intente adivinar la clave
[Produces("application/json")]
public sealed class AdminAvisosController(NutriAppDbContext db, IConfiguration configuracion, TimeProvider reloj) : ControllerBase
{
    public const string Cabecera = "X-Clave-Admin";

    /// <summary>Todos los avisos, del más nuevo al más antiguo, con cuántas personas respondieron y qué botón tocaron.</summary>
    [HttpGet]
    [ProducesResponseType<List<AvisoAdministracion>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Lista(CancellationToken ct)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        var avisos = await db.Avisos.AsNoTracking().OrderByDescending(a => a.CreadoEn).ToListAsync(ct);
        var respuestas = await db.AvisosRespuestas.AsNoTracking()
            .Select(r => new { r.AvisoId, r.Boton })
            .ToListAsync(ct);
        var cuentas = await CuentasAsync(ct);
        return Ok(avisos.Select(a =>
        {
            var suyas = respuestas.Where(r => r.AvisoId == a.Id).ToList();
            return Mapear(a, suyas.Count, suyas.Where(r => r.Boton is not null)
                .GroupBy(r => r.Boton!.Value).ToDictionary(g => g.Key, g => g.Count()), cuentas);
        }).ToList());
    }

    /// <summary>ACT-23.1 · Los correos de las cuentas registradas, para elegir a quién mandar un aviso.</summary>
    [HttpGet("participantes")]
    [ProducesResponseType<List<string>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Participantes(CancellationToken ct)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        return Ok((await CuentasAsync(ct)).Order(StringComparer.Ordinal).ToList());
    }

    private async Task<HashSet<string>> CuentasAsync(CancellationToken ct) =>
        (await db.Users.AsNoTracking().Select(u => u.Email).ToListAsync(ct))
            .Select(BotonesAviso.Normalizar).OfType<string>().ToHashSet(StringComparer.Ordinal);

    [HttpPost]
    [ProducesResponseType<AvisoAdministracion>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Crear(AvisoSolicitud s, CancellationToken ct)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        if (!BotonesAviso.Validar(s, ModelState, out var botones) | !BotonesAviso.ValidarCorreos(s, ModelState, out var correos))
            return ValidationProblem(ModelState);
        if (await DemasiadosBloqueosAsync(s, null, ct) is { } lleno) return lleno;
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var aviso = new Aviso { CreadoEn = ahora };
        Copiar(s, botones, correos, aviso, ahora);
        db.Avisos.Add(aviso);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, Mapear(aviso, 0, new Dictionary<int, int>(), await CuentasAsync(ct)));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<AvisoAdministracion>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Editar(int id, AvisoSolicitud s, CancellationToken ct)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        var aviso = await db.Avisos.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (aviso is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ese aviso no existe");
        if (!BotonesAviso.Validar(s, ModelState, out var botones) | !BotonesAviso.ValidarCorreos(s, ModelState, out var correos))
            return ValidationProblem(ModelState);
        if (await DemasiadosBloqueosAsync(s, id, ct) is { } lleno) return lleno;
        Copiar(s, botones, correos, aviso, reloj.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return Ok(Mapear(aviso, 0, new Dictionary<int, int>(), await CuentasAsync(ct)));
    }

    /// <summary>Borra el aviso y sus respuestas. Para dejar de mostrarlo sin perder las respuestas, mejor apágalo.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Borrar(int id, CancellationToken ct)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        var aviso = await db.Avisos.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (aviso is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Ese aviso no existe");
        db.AvisosRespuestas.RemoveRange(db.AvisosRespuestas.Where(r => r.AvisoId == id));
        db.Avisos.Remove(aviso);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>ACT-23.1 · Como máximo 2 avisos de bloqueo activos (y sin terminar) a la vez.</summary>
    private async Task<IActionResult?> DemasiadosBloqueosAsync(AvisoSolicitud s, int? id, CancellationToken ct)
    {
        if (!s.Activo || !TiposAviso.Bloquea(BotonesAviso.TipoDe(s)))
            return null;
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var otros = await db.Avisos.CountAsync(a => a.Id != id && a.Activo && a.Tipo != TiposAviso.Normal
                                                    && (a.Hasta == null || a.Hasta > ahora), ct);
        if (otros < BotonesAviso.MaxBloqueos)
            return null;
        ModelState.AddModelError(nameof(s.Tipo),
            $"Ya hay {BotonesAviso.MaxBloqueos} avisos de mantenimiento o fin del servicio activos. Apaga o borra uno antes de crear otro.");
        return ValidationProblem(ModelState);
    }

    private IActionResult? Autorizar()
    {
        var clave = configuracion["Admin:Clave"];
        if (!ClaveServidor.Configurada(clave))
            return NotFound();
        return ClaveServidor.Coincide(clave!, Request.Headers[Cabecera].ToString())
            ? null
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Clave de administración incorrecta");
    }

    private static void Copiar(AvisoSolicitud s, List<BotonAvisoDatos> botones, List<string> correos, Aviso a, DateTime ahora)
    {
        a.Tipo = BotonesAviso.TipoDe(s);   // ACT-23.1
        a.Titulo = s.Titulo.Trim();
        a.Mensaje = s.Mensaje.Trim();
        a.BotonesJson = JsonSerializer.Serialize(botones, BotonesAviso.Json);
        a.Desde = s.Desde?.UtcDateTime;
        a.Hasta = s.Hasta?.UtcDateTime;
        a.DiasMinimosUso = s.DiasMinimosUso;
        a.Correos = correos.Count == 0 ? null : string.Join('\n', correos);   // ACT-23.1
        a.UnaSolaVez = s.UnaSolaVez;
        a.Activo = s.Activo;
        a.ActualizadoEn = ahora;
        if (TiposAviso.Bloquea(a.Tipo))
        {
            // Un aviso de bloqueo es para todos y sale siempre (no se responde ni se cierra)
            a.DiasMinimosUso = 0;
            a.Correos = null;
            a.UnaSolaVez = false;
        }
    }

    /// <param name="vistos">Personas a las que ya se les mostró (con o sin botón)</param>
    /// <param name="cuentas">Correos de las cuentas registradas (para avisar cuáles no existen)</param>
    private AvisoAdministracion Mapear(Aviso a, int vistos, Dictionary<int, int> porBoton, IReadOnlySet<string> cuentas)
    {
        var botones = BotonesAviso.Leer(a.BotonesJson);
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var correos = BotonesAviso.LeerCorreos(a.Correos);
        var estado = !a.Activo ? "apagado"
                   : a.Desde is { } d && d > ahora ? "programado"
                   : a.Hasta is { } h && h < ahora ? "terminado"
                   : "activo";
        return new AvisoAdministracion(a.Id, a.Tipo, a.Titulo, a.Mensaje, botones,
            Utc(a.Desde), Utc(a.Hasta), a.DiasMinimosUso, a.UnaSolaVez, a.Activo, estado,
            new DateTimeOffset(DateTime.SpecifyKind(a.CreadoEn, DateTimeKind.Utc)),
            vistos, porBoton.Values.Sum(), Enumerable.Range(0, botones.Count).Select(i => porBoton.GetValueOrDefault(i)).ToList(),
            correos, correos.Where(c => !cuentas.Contains(c)).ToList());
    }

    private static DateTimeOffset? Utc(DateTime? d) =>
        d is { } x ? new DateTimeOffset(DateTime.SpecifyKind(x, DateTimeKind.Utc)) : null;
}

/// <summary>ACT-23 · Botones de los avisos: leerlos del JSON, validarlos y contar los días de uso de una persona.</summary>
public static class BotonesAviso
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly IReadOnlySet<string> Acciones = new HashSet<string> { "cerrar", "enlace", "pestana" };
    public static readonly IReadOnlySet<string> Pestanas = new HashSet<string> { "hoy", "registrar", "agua", "progreso", "miperfil" };
    public static readonly IReadOnlySet<string> Estilos = new HashSet<string> { "principal", "secundario" };

    public const int MaxBloqueos = 2;

    /// <summary>ACT-23.1 · El tipo pedido, limpio ("normal" si no viene).</summary>
    public static string TipoDe(AvisoSolicitud s) =>
        string.IsNullOrWhiteSpace(s.Tipo) ? TiposAviso.Normal : s.Tipo.Trim().ToLowerInvariant();

    public static List<BotonAvisoDatos> Leer(string json)
    {
        try { return JsonSerializer.Deserialize<List<BotonAvisoDatos>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>Valida el aviso y deja los botones limpios (sin espacios de más, en minúsculas).</summary>
    public static bool Validar(AvisoSolicitud s, ModelStateDictionary estado, out List<BotonAvisoDatos> botones)
    {
        botones = [];
        // ACT-23.1: de 0 a 3 botones. Sin botones, un aviso normal se muestra una sola vez (se cierra con la ×).
        // Uno de bloqueo (mantenimiento / fin) no se puede cerrar: solo admite botones que abren un enlace.
        var tipo = TipoDe(s);
        var bloquea = TiposAviso.Bloquea(tipo);
        if (!TiposAviso.Todos.Contains(tipo))
            estado.AddModelError(nameof(s.Tipo), "El tipo debe ser normal, mantenimiento o fin.");
        if (s.Botones.Count > 3)
            estado.AddModelError(nameof(s.Botones), "El aviso puede tener hasta 3 botones.");
        if (s.Botones.Count == 0 && !bloquea && !s.UnaSolaVez)
            estado.AddModelError(nameof(s.Botones),
                "Sin botones, el aviso se muestra una sola vez: elige «Una sola vez» o agrega un botón.");
        for (var i = 0; i < s.Botones.Count && i < 3; i++)
        {
            var b = s.Botones[i];
            var campo = $"{nameof(s.Botones)}[{i}]";
            var texto = b.Texto?.Trim() ?? "";
            var accion = b.Accion?.Trim().ToLowerInvariant() ?? "";
            var valor = b.Valor?.Trim() ?? "";
            var estilo = string.IsNullOrWhiteSpace(b.Estilo) ? "principal" : b.Estilo.Trim().ToLowerInvariant();
            if (texto.Length is < 1 or > 30)
                estado.AddModelError(campo, $"El texto del botón {i + 1} debe tener de 1 a 30 caracteres.");
            if (bloquea && accion != "enlace")
                estado.AddModelError(campo, $"Un aviso de mantenimiento o fin del servicio no se puede cerrar: el botón {i + 1} solo puede abrir un enlace.");
            else if (!Acciones.Contains(accion))
                estado.AddModelError(campo, $"La acción del botón {i + 1} debe ser cerrar, enlace o pestana.");
            else if (accion == "enlace" && !(Uri.TryCreate(valor, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
                estado.AddModelError(campo, $"El botón {i + 1} abre un enlace: escribe una dirección que empiece con https://.");
            else if (accion == "pestana" && !Pestanas.Contains(valor.ToLowerInvariant()))
                estado.AddModelError(campo, $"El botón {i + 1} va a una pestaña: hoy, registrar, agua, progreso o miperfil.");
            if (!Estilos.Contains(estilo))
                estado.AddModelError(campo, $"El estilo del botón {i + 1} debe ser principal o secundario.");
            botones.Add(new BotonAvisoDatos(texto, accion, accion switch
            {
                "enlace" => valor,
                "pestana" => valor.ToLowerInvariant(),
                _ => null,
            }, estilo));
        }
        if (s.Desde is { } d && s.Hasta is { } h && d >= h)
            estado.AddModelError(nameof(s.Hasta), "«Hasta» debe ser después de «Desde».");
        return estado.IsValid;
    }

    public const int MaxCorreos = 20;

    /// <summary>ACT-23.1 · Un correo sin espacios y en minúsculas (null si viene vacío).</summary>
    public static string? Normalizar(string? correo) =>
        string.IsNullOrWhiteSpace(correo) ? null : correo.Trim().ToLowerInvariant();

    public static List<string> LeerCorreos(string? guardados) =>
        string.IsNullOrWhiteSpace(guardados)
            ? []
            : guardados.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>ACT-23.1 · ¿El aviso es para esta cuenta? Sin lista de correos, es para todos.</summary>
    public static bool EsPara(string? correosGuardados, string? correoCuenta) =>
        correosGuardados is null || (correoCuenta is not null && LeerCorreos(correosGuardados).Contains(correoCuenta));

    /// <summary>ACT-23.1 · Valida la lista de correos y la deja limpia: en minúsculas, sin repetidos y sin vacíos.</summary>
    public static bool ValidarCorreos(AvisoSolicitud s, ModelStateDictionary estado, out List<string> correos)
    {
        correos = (s.Correos ?? []).Select(Normalizar).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        var valido = true;
        if (correos.Count > MaxCorreos)
        {
            estado.AddModelError(nameof(s.Correos), $"Puedes poner hasta {MaxCorreos} correos.");
            valido = false;
        }
        foreach (var c in correos.Where(c => !EsCorreo(c)))
        {
            estado.AddModelError(nameof(s.Correos), $"«{(c.Length > 40 ? c[..40] + "…" : c)}» no es un correo válido.");
            valido = false;
        }
        return valido;
    }

    private static bool EsCorreo(string c) =>
        c.Length <= 128 && System.Net.Mail.MailAddress.TryCreate(c, out var m) && m.Address == c
        && c.IndexOf('@') is var arroba and > 0 && c.IndexOf('.', arroba) > arroba + 1 && !c.EndsWith('.');

    /// <summary>Días distintos en que la persona registró algo: comida, agua verificada o peso.</summary>
    public static async Task<int> DiasDeUsoAsync(NutriAppDbContext db, string usuarioId, CancellationToken ct)
    {
        var perfilId = await db.PerfilesUsuario.Where(p => p.UsuarioId == usuarioId).Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
        if (perfilId is not int id)
            return 0;
        var comida = await db.RegistrosComida.Where(r => r.PerfilId == id).Select(r => r.Fecha).Distinct().ToListAsync(ct);
        var agua = await db.RegistrosAgua.Where(r => r.PerfilId == id && r.Estado == EstadoRegistroAgua.Confirmado)
            .Select(r => r.Fecha).Distinct().ToListAsync(ct);
        var peso = await db.HistorialesPeso.Where(h => h.PerfilId == id).Select(h => h.Fecha).Distinct().ToListAsync(ct);
        return comida.Concat(agua).Concat(peso).Distinct().Count();
    }
}
