using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NutriApp.Api.Seguridad;
using NutriApp.Domain.Entidades;
using NutriApp.Domain.Motor;
using NutriApp.Infrastructure.Persistencia;

namespace NutriApp.Api.Controllers;

/// <summary>
/// ACT-21 · Datos para la evaluación con usuarios (14 días): exporta, en CSV, cada día de cada participante y un
/// resumen por participante (cumplimiento energético con el margen de ±10 %, agua y peso).
/// No usa el token de una persona: pide la clave del estudio en la cabecera <c>X-Clave-Estudio</c>, que vive solo en
/// la variable de entorno <c>Estudio__Clave</c> del servidor (nunca en el repo). Sin esa variable, el endpoint no existe
/// (404). Los participantes salen con un código (P + número de perfil); el correo solo con <c>conCorreo=true</c>.
/// </summary>
[ApiController]
[Route("api/estudio")]
[AllowAnonymous]
[EnableRateLimiting(ConfiguracionSeguridad.PoliticaAutenticacion)]   // frena a quien intente adivinar la clave
public sealed class EstudioController(NutriAppDbContext db, IConfiguration configuracion, TimeProvider reloj) : ControllerBase
{
    public const string Cabecera = "X-Clave-Estudio";
    /// <summary>Días máximos de un periodo.</summary>
    private const int MaxDias = 92;
    /// <summary>Días del estudio (sin «desde», se exportan los últimos 14).</summary>
    private const int DiasEstudio = 14;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Un día de cada participante: meta, lo consumido, si quedó dentro de ±10 %, comidas, vasos y peso.</summary>
    /// <param name="desde">Opcional (sin valor: 13 días antes de «hasta»)</param>
    /// <param name="hasta">Opcional (sin valor: hoy)</param>
    /// <param name="conCorreo">true para incluir el correo de cada participante</param>
    [HttpGet("dias.csv")]
    public async Task<IActionResult> Dias([FromQuery] DateOnly? desde = null, [FromQuery] DateOnly? hasta = null,
        [FromQuery] bool conCorreo = false, CancellationToken ct = default)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        if (Periodo(desde, hasta, out var inicio, out var fin) is { } error) return error;
        var datos = await CargarAsync(inicio, fin, conCorreo, ct);

        var csv = new StringBuilder();
        csv.AppendLine("participante,correo,fecha,kcal_meta,kcal_consumidas,porcentaje_meta,estado,dentro_meta,registros_comida,vasos_agua,peso_kg");
        foreach (var p in datos)
        {
            foreach (var d in p.Progreso?.Dias ?? [])
            {
                csv.AppendLine(string.Join(',',
                    p.Codigo, Celda(p.Correo), d.Fecha.ToString("yyyy-MM-dd", Inv), N(d.KcalObjetivo), N(d.KcalConsumidas),
                    N(d.Porcentaje), d.Estado, d.Estado == EstadoMeta.Dentro ? "1" : "0",
                    p.RegistrosPorDia.GetValueOrDefault(d.Fecha).ToString(Inv),
                    p.VasosPorDia.GetValueOrDefault(d.Fecha).ToString(Inv),
                    p.PesoPorDia.TryGetValue(d.Fecha, out var kg) ? kg.ToString(Inv) : ""));
            }
        }
        return Archivo(csv, $"nutriapp_dias_{inicio:yyyyMMdd}_{fin:yyyyMMdd}.csv");
    }

    /// <summary>
    /// Una fila por participante: días con uso, días dentro de la meta y % de cumplimiento (días dentro ÷ días con
    /// registros de comida), promedio de kcal, vasos de agua y peso al inicio y al final del periodo.
    /// </summary>
    [HttpGet("resumen.csv")]
    public async Task<IActionResult> Resumen([FromQuery] DateOnly? desde = null, [FromQuery] DateOnly? hasta = null,
        [FromQuery] bool conCorreo = false, CancellationToken ct = default)
    {
        if (Autorizar() is { } rechazo) return rechazo;
        if (Periodo(desde, hasta, out var inicio, out var fin) is { } error) return error;
        var datos = await CargarAsync(inicio, fin, conCorreo, ct);

        var csv = new StringBuilder();
        csv.AppendLine("participante,correo,sexo,edad,objetivo,diabetes,hipertension,kcal_meta,dias_con_uso,primer_dia_uso,ultimo_dia_uso," +
                       "dias_con_registros_comida,dias_dentro_meta,porcentaje_cumplimiento,promedio_kcal,vasos_agua_total,peso_inicial_kg,peso_final_kg");
        foreach (var p in datos)
        {
            var uso = p.RegistrosPorDia.Keys.Concat(p.VasosPorDia.Keys).Concat(p.PesoPorDia.Keys).Distinct().Order().ToList();
            var pesos = p.PesoPorDia.OrderBy(x => x.Key).Select(x => x.Value).ToList();
            csv.AppendLine(string.Join(',',
                p.Codigo, Celda(p.Correo), p.Perfil.Sexo, p.Perfil.Edad.ToString(Inv), p.Perfil.Objetivo,
                p.Perfil.TieneDiabetes ? "1" : "0", p.Perfil.TieneHipertension ? "1" : "0",
                p.KcalMeta is double meta ? N(meta) : "",
                uso.Count.ToString(Inv),
                uso.Count > 0 ? uso[0].ToString("yyyy-MM-dd", Inv) : "",
                uso.Count > 0 ? uso[^1].ToString("yyyy-MM-dd", Inv) : "",
                (p.Progreso?.DiasConRegistros ?? 0).ToString(Inv),
                (p.Progreso?.DiasDentroMeta ?? 0).ToString(Inv),
                p.Progreso?.PorcentajeCumplimiento is double pct ? N(pct) : "",
                p.Progreso?.PromedioKcal is double prom ? N(prom) : "",
                p.VasosPorDia.Values.Sum().ToString(Inv),
                pesos.Count > 0 ? pesos[0].ToString(Inv) : "",
                pesos.Count > 0 ? pesos[^1].ToString(Inv) : ""));
        }
        return Archivo(csv, $"nutriapp_resumen_{inicio:yyyyMMdd}_{fin:yyyyMMdd}.csv");
    }

    // ------------------------------------------------------------------ datos

    private sealed record Participante(
        string Codigo, string? Correo, PerfilUsuario Perfil, double? KcalMeta, ProgresoPeriodo? Progreso,
        Dictionary<DateOnly, int> RegistrosPorDia, Dictionary<DateOnly, int> VasosPorDia, Dictionary<DateOnly, decimal> PesoPorDia);

    private async Task<List<Participante>> CargarAsync(DateOnly inicio, DateOnly fin, bool conCorreo, CancellationToken ct)
    {
        var perfiles = await db.PerfilesUsuario.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct);
        var ids = perfiles.Select(p => p.Id).ToList();

        // Consultas simples por periodo; se agrupa en C#
        var comidas = await db.RegistrosComida.AsNoTracking()
            .Where(r => ids.Contains(r.PerfilId) && r.Fecha >= inicio && r.Fecha <= fin)
            .Select(r => new { r.PerfilId, r.Fecha, r.Kcal })
            .ToListAsync(ct);
        var agua = await db.RegistrosAgua.AsNoTracking()
            .Where(r => ids.Contains(r.PerfilId) && r.Fecha >= inicio && r.Fecha <= fin && r.Estado == EstadoRegistroAgua.Confirmado)
            .Select(r => new { r.PerfilId, r.Fecha })
            .ToListAsync(ct);
        var pesos = await db.HistorialesPeso.AsNoTracking()
            .Where(h => ids.Contains(h.PerfilId) && h.Fecha >= inicio && h.Fecha <= fin)
            .Select(h => new { h.PerfilId, h.Fecha, h.PesoKg })
            .ToListAsync(ct);

        Dictionary<string, string?> correos = [];
        if (conCorreo)
        {
            var usuarioIds = perfiles.Select(p => p.UsuarioId).ToList();
            correos = await db.Users.AsNoTracking().Where(u => usuarioIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        }

        var hoy = DateOnly.FromDateTime(reloj.GetLocalNow().DateTime);
        var lista = new List<Participante>();
        foreach (var perfil in perfiles)
        {
            // La meta es la del perfil ACTUAL (igual que en Progreso). Si la edad quedó fuera de 18 a 80, va sin meta.
            double? meta = null;
            try { meta = CalculadoraRequerimiento.Calcular(perfil, hoy).KcalDia; }
            catch (ArgumentOutOfRangeException) { }

            var suyas = comidas.Where(c => c.PerfilId == perfil.Id).ToList();
            var kcalPorDia = suyas.GroupBy(c => c.Fecha).ToDictionary(g => g.Key, g => (double)g.Sum(x => x.Kcal));
            lista.Add(new Participante(
                "P" + perfil.Id.ToString(Inv),
                conCorreo ? correos.GetValueOrDefault(perfil.UsuarioId) : null,
                perfil, meta,
                meta is double m ? CalculadoraProgreso.Periodo(inicio, fin, m, kcalPorDia) : null,
                suyas.GroupBy(c => c.Fecha).ToDictionary(g => g.Key, g => g.Count()),
                agua.Where(a => a.PerfilId == perfil.Id).GroupBy(a => a.Fecha).ToDictionary(g => g.Key, g => g.Count()),
                pesos.Where(h => h.PerfilId == perfil.Id).GroupBy(h => h.Fecha)
                    .ToDictionary(g => g.Key, g => g.Last().PesoKg)));
        }
        return lista;
    }

    // ------------------------------------------------------------------ ayudas

    /// <summary>404 si el estudio no está configurado en el servidor; 401 si la clave no coincide.</summary>
    private IActionResult? Autorizar()
    {
        var clave = configuracion["Estudio:Clave"];
        if (string.IsNullOrWhiteSpace(clave) || clave.Length < 24)
            return NotFound();
        var enviada = Request.Headers[Cabecera].ToString();
        var a = Encoding.UTF8.GetBytes(clave);
        var b = Encoding.UTF8.GetBytes(enviada);
        // Comparación en tiempo constante (no se puede adivinar la clave midiendo cuánto tarda)
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b)
            ? null
            : Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Clave del estudio incorrecta");
    }

    private IActionResult? Periodo(DateOnly? desde, DateOnly? hasta, out DateOnly inicio, out DateOnly fin)
    {
        fin = hasta ?? DateOnly.FromDateTime(reloj.GetLocalNow().DateTime);
        inicio = desde ?? fin.AddDays(-(DiasEstudio - 1));
        if (inicio > fin)
            ModelState.AddModelError(nameof(desde), "«desde» no puede ser posterior a «hasta».");
        else if (fin.DayNumber - inicio.DayNumber + 1 > MaxDias)
            ModelState.AddModelError(nameof(desde), $"El periodo puede tener hasta {MaxDias} días.");
        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }

    /// <summary>CSV en UTF-8 con BOM (Excel muestra bien las tildes), separado por comas y con punto decimal.</summary>
    private FileContentResult Archivo(StringBuilder csv, string nombre) =>
        File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", nombre);

    private static string N(double x) => x.ToString("0.#", Inv);

    /// <summary>Texto entre comillas si trae comas o comillas.</summary>
    private static string Celda(string? texto) =>
        string.IsNullOrEmpty(texto) ? ""
        : texto.IndexOfAny([',', '"', '\n']) >= 0 ? "\"" + texto.Replace("\"", "\"\"") + "\"" : texto;
}
