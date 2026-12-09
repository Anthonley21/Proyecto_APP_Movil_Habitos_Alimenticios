using System.Net;
using System.Text;
using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Tests.Movil;

/// <summary>Servidor falso: responde según método y ruta, y guarda lo que recibió.</summary>
public sealed class ServidorFalso : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, string?, HttpResponseMessage>> _rutas = new();

    public List<(string Metodo, string Ruta, string? Cuerpo, string? Token)> Peticiones { get; } = [];
    public bool SinRed { get; set; }
    /// <summary>ACT-16 · Las consultas (?buscar=…) de cada petición, en orden.</summary>
    public List<string> Consultas { get; } = [];

    public ServidorFalso Responder(string metodo, string ruta, HttpStatusCode estado, object? cuerpo = null)
    {
        _rutas[metodo + " " + ruta] = (_, _) => Respuesta(estado, cuerpo);
        return this;
    }

    public ServidorFalso Responder(string metodo, string ruta, Func<string?, (HttpStatusCode, object?)> f)
    {
        _rutas[metodo + " " + ruta] = (_, c) => { var (e, o) = f(c); return Respuesta(e, o); };
        return this;
    }

    public static HttpResponseMessage Respuesta(HttpStatusCode estado, object? cuerpo)
    {
        var r = new HttpResponseMessage(estado);
        if (cuerpo is not null)
            r.Content = new StringContent(cuerpo is string s ? s : JsonSerializer.Serialize(cuerpo, ClienteNutriApp.Json),
                Encoding.UTF8, estado is HttpStatusCode.OK or HttpStatusCode.Created ? "application/json" : "application/problem+json");
        return r;
    }

    public static object Problema(int estado, string titulo, string? detalle = null, Dictionary<string, string[]>? errores = null) =>
        new { type = "about:blank", title = titulo, status = estado, detail = detalle, errors = errores };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage p, CancellationToken ct)
    {
        if (SinRed)
            throw new HttpRequestException("sin red");
        var cuerpo = p.Content is null ? null : await p.Content.ReadAsStringAsync(ct);
        var ruta = p.RequestUri!.AbsolutePath.TrimStart('/');
        Peticiones.Add((p.Method.Method, ruta, cuerpo, p.Headers.Authorization?.Parameter));
        Consultas.Add(Uri.UnescapeDataString(p.RequestUri.Query));
        return _rutas.TryGetValue(p.Method.Method + " " + ruta, out var f)
            ? f(p, cuerpo)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

public sealed class NavegacionFalsa : INavegacion
{
    public List<(string Ruta, IDictionary<string, object>? Parametros)> Visitas { get; } = [];
    public string? Ultima => Visitas.Count == 0 ? null : Visitas[^1].Ruta;

    public Task IrAAsync(string ruta, IDictionary<string, object>? parametros = null)
    {
        Visitas.Add((ruta, parametros));
        return Task.CompletedTask;
    }
}

public sealed class AlmacenFalso : IAlmacenSeguro
{
    public Dictionary<string, string> Datos { get; } = new();
    public Task<string?> LeerAsync(string clave) => Task.FromResult(Datos.TryGetValue(clave, out var v) ? v : null);
    public Task GuardarAsync(string clave, string valor) { Datos[clave] = valor; return Task.CompletedTask; }
    public void Borrar(string clave) => Datos.Remove(clave);
}

public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public DateTimeOffset Ahora { get; set; } = ahora;
    public override DateTimeOffset GetUtcNow() => Ahora;
}

/// <summary>Arma cliente + sesión + navegación de prueba.</summary>
public sealed class Entorno
{
    public static readonly DateTimeOffset Hoy = new(2026, 12, 8, 15, 0, 0, TimeSpan.Zero);

    public ServidorFalso Servidor { get; } = new();
    public AlmacenFalso Almacen { get; } = new();
    public RelojFijo Reloj { get; } = new(Hoy);
    public NavegacionFalsa Navegacion { get; } = new();
    public SesionUsuario Sesion { get; }
    public ClienteNutriApp Api { get; }
    public int SesionesExpiradas { get; private set; }

    public Entorno()
    {
        Sesion = new SesionUsuario(Almacen, Reloj);
        Api = new ClienteNutriApp(new HttpClient(Servidor) { BaseAddress = new Uri("http://api.prueba/") }, Sesion);
        Api.SesionExpirada += (_, _) => SesionesExpiradas++;
    }

    public async Task<Entorno> ConSesionAsync()
    {
        await Sesion.IniciarAsync(new TokenEmitido("token-valido", Hoy.AddMinutes(30)), "ana@ejemplo.com");
        return this;
    }

    public static PerfilRespuesta PerfilAna() => new("F", 30, 160m, 70.5m, "ligero", 1.375m, "bajar", false, false,
        [new AlergenoRespuesta(2, "lácteos")], new DateTime(2026, 12, 8, 15, 0, 0, DateTimeKind.Utc),
        [new CondicionPerfilRespuesta(1, "hipoglucemia", "Hipoglucemia", "Comer cada 3 horas", new DateOnly(2026, 12, 8))]);

    public static List<CondicionRespuesta> CatalogoCondiciones() =>
        [new(1, "hipoglucemia", "Hipoglucemia", "Azúcar baja", false), new(2, "hipotension", "Hipotensión", "Presión baja", false)];
}
