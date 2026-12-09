using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Mobile.Core.Api;

/// <summary>
/// ACT-13 · Cliente HTTP de la API. Pone el token en cada petición protegida, convierte los errores
/// (ProblemDetails) en mensajes para la persona y avisa con <see cref="SesionExpirada"/> cuando el token ya no sirve.
/// Nunca lanza excepciones por errores de red o de la API: devuelve un <see cref="ResultadoApi{T}"/>.
/// </summary>
public sealed class ClienteNutriApp(HttpClient http, SesionUsuario sesion)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string MensajeSinConexion =
        "No se pudo conectar con NutriApp. Revisa tu conexión a internet e intenta de nuevo.";
    public const string MensajeSesionTerminada = "Tu sesión terminó. Vuelve a iniciar sesión.";
    public const string MensajeDemasiadosIntentos = "Hiciste muchos intentos seguidos. Espera un minuto y vuelve a intentar.";
    public const string MensajeErrorServidor = "Algo falló en el servidor. Intenta de nuevo en unos minutos.";
    public const string MensajeRevisaDatos = "Revisa los datos marcados.";

    /// <summary>El token venció o fue rechazado: hay que volver a iniciar sesión.</summary>
    public event EventHandler? SesionExpirada;

    // ---------------------------------------------------------------- Autenticación (sin token)

    public Task<ResultadoApi<bool>> RegistrarAsync(RegistroSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Post, "api/auth/registro", s with { Correo = s.Correo.Trim() }, false, ct, sinCuerpo: true);

    /// <summary>Inicia sesión y, si sale bien, guarda el token.</summary>
    public async Task<ResultadoApi<TokenEmitido>> IniciarSesionAsync(LoginSolicitud s, CancellationToken ct = default)
    {
        var correo = s.Correo.Trim();
        var r = await EnviarAsync<TokenEmitido>(HttpMethod.Post, "api/auth/login", s with { Correo = correo }, false, ct);
        if (r.Exito && r.Datos is not null)
            await sesion.IniciarAsync(r.Datos, correo);
        return r;
    }

    // ---------------------------------------------------------------- Perfil (con token)

    public Task<ResultadoApi<PerfilRespuesta>> ObtenerPerfilAsync(CancellationToken ct = default) =>
        EnviarAsync<PerfilRespuesta>(HttpMethod.Get, "api/perfil", null, true, ct);

    public Task<ResultadoApi<PerfilRespuesta>> CrearPerfilAsync(PerfilSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<PerfilRespuesta>(HttpMethod.Post, "api/perfil", s, true, ct);

    public Task<ResultadoApi<PerfilRespuesta>> ActualizarPerfilAsync(PerfilSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<PerfilRespuesta>(HttpMethod.Put, "api/perfil", s, true, ct);

    public Task<ResultadoApi<RequerimientoResumen>> ObtenerRequerimientoAsync(CancellationToken ct = default) =>
        EnviarAsync<RequerimientoResumen>(HttpMethod.Get, "api/perfil/requerimiento", null, true, ct);

    public Task<ResultadoApi<List<CondicionRespuesta>>> ObtenerCondicionesAsync(CancellationToken ct = default) =>
        EnviarAsync<List<CondicionRespuesta>>(HttpMethod.Get, "api/condiciones", null, true, ct);

    // ---------------------------------------------------------------- Menú del día (ACT-15)

    /// <summary>GET /api/recomendaciones/menu (sin fecha: hoy).</summary>
    public Task<ResultadoApi<MenuRespuesta>> ObtenerMenuAsync(DateOnly? fecha = null, CancellationToken ct = default) =>
        EnviarAsync<MenuRespuesta>(HttpMethod.Get,
            "api/recomendaciones/menu" + (fecha is DateOnly f ? $"?fecha={f:yyyy-MM-dd}" : ""), null, true, ct);

    /// <summary>Botón «Elegir»: guarda la alternativa y la registra como comida.</summary>
    public Task<ResultadoApi<ElegirRespuesta>> ElegirAsync(ElegirSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<ElegirRespuesta>(HttpMethod.Post, "api/recomendaciones/elegir", s, true, ct);

    // ---------------------------------------------------------------- Envío común

    private async Task<ResultadoApi<T>> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo, bool conToken,
        CancellationToken ct, bool sinCuerpo = false)
    {
        if (conToken && !sesion.EstaActiva)
            return SesionTerminada<T>();

        using var peticion = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null)
            peticion.Content = JsonContent.Create(cuerpo, cuerpo.GetType(), options: Json);
        if (conToken)
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sesion.Token);
        peticion.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await http.SendAsync(peticion, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;   // lo canceló la pantalla: no es un error de red
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            return ResultadoApi<T>.Fallo(0, MensajeSinConexion);
        }

        using (respuesta)
        {
            var estado = (int)respuesta.StatusCode;
            if (respuesta.IsSuccessStatusCode)
            {
                if (sinCuerpo || typeof(T) == typeof(bool))
                    return ResultadoApi<T>.Bien((T)(object)true, estado);
                try
                {
                    var datos = await respuesta.Content.ReadFromJsonAsync<T>(Json, ct);
                    return datos is null
                        ? ResultadoApi<T>.Fallo(estado, MensajeErrorServidor)
                        : ResultadoApi<T>.Bien(datos, estado);
                }
                catch (JsonException)
                {
                    return ResultadoApi<T>.Fallo(estado, MensajeErrorServidor);
                }
            }

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized && conToken)
                return SesionTerminada<T>();

            var problema = await LeerProblemaAsync(respuesta, ct);
            return ResultadoApi<T>.Fallo(estado, MensajeDe(respuesta.StatusCode, problema), ErroresDe(problema));
        }
    }

    private ResultadoApi<T> SesionTerminada<T>()
    {
        sesion.Cerrar(conservarCorreo: true);
        SesionExpirada?.Invoke(this, EventArgs.Empty);
        return ResultadoApi<T>.Fallo(401, MensajeSesionTerminada);
    }

    private static async Task<ProblemaApi?> LeerProblemaAsync(HttpResponseMessage r, CancellationToken ct)
    {
        try
        {
            return await r.Content.ReadFromJsonAsync<ProblemaApi>(Json, ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return null;   // respuesta sin cuerpo o que no es JSON
        }
    }

    /// <summary>Mensaje general. Los errores por campo se muestran junto a cada campo.</summary>
    internal static string MensajeDe(HttpStatusCode codigo, ProblemaApi? p)
    {
        if (codigo == HttpStatusCode.TooManyRequests)
            return MensajeDemasiadosIntentos;
        if ((int)codigo >= 500)
            return MensajeErrorServidor;
        if (p?.Errors is { Count: > 0 })
            return MensajeRevisaDatos;
        return !string.IsNullOrWhiteSpace(p?.Detail) ? p!.Detail!
             : !string.IsNullOrWhiteSpace(p?.Title) ? p!.Title!
             : "No se pudo completar la acción.";
    }

    /// <summary>
    /// Errores por campo con la clave en minúsculas y sin prefijos ("$.edad", "Edad" y "s.Edad" → "edad").
    /// Se queda con el primer mensaje de cada campo.
    /// </summary>
    internal static IReadOnlyDictionary<string, string> ErroresDe(ProblemaApi? p)
    {
        var d = new Dictionary<string, string>();
        if (p?.Errors is null)
            return d;
        foreach (var (clave, mensajes) in p.Errors)
        {
            var c = clave.TrimStart('$', '.');
            var punto = c.LastIndexOf('.');
            if (punto >= 0)
                c = c[(punto + 1)..];
            var corchete = c.IndexOf('[');
            if (corchete >= 0)
                c = c[..corchete];
            c = c.ToLowerInvariant();
            if (c.Length > 0 && mensajes.Length > 0 && !d.ContainsKey(c))
                d[c] = mensajes[0];
        }
        return d;
    }
}
