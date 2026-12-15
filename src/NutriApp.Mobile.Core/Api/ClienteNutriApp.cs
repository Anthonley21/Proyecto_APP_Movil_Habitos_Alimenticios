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

    /// <summary>
    /// ACT-21 · Renueva una sesión de «Mantener mi sesión iniciada» (la app lo hace al abrirse si al token le quedan
    /// menos de 30 días). Si no se puede (sin internet), la sesión sigue con el token que tiene.
    /// </summary>
    public async Task<ResultadoApi<TokenEmitido>> RenovarSesionAsync(CancellationToken ct = default)
    {
        var correo = sesion.Correo;
        var r = await EnviarAsync<TokenEmitido>(HttpMethod.Post, "api/cuenta/renovar", null, true, ct);
        if (r.Exito && r.Datos is not null && correo is not null)
            await sesion.IniciarAsync(r.Datos, correo);
        return r;
    }

    // ---------------------------------------------------------------- Avisos (ACT-23)

    /// <summary>Los avisos pendientes para esta persona (activos, en fecha y que todavía no respondió).</summary>
    public Task<ResultadoApi<List<AvisoRespuesta>>> ObtenerAvisosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<AvisoRespuesta>>(HttpMethod.Get, "api/avisos", null, true, ct);

    /// <summary>Guarda qué botón tocó (0, 1 o 2): el aviso ya no vuelve a salir.</summary>
    public Task<ResultadoApi<bool>> ResponderAvisoAsync(int id, int boton, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Post, $"api/avisos/{id}/respuesta", new { boton }, true, ct, sinCuerpo: true);

    /// <summary>Avisos de una sola vez: se mostró, ya no vuelve a salir aunque no toque nada.</summary>
    public Task<ResultadoApi<bool>> MarcarAvisoVistoAsync(int id, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Post, $"api/avisos/{id}/visto", null, true, ct, sinCuerpo: true);

    /// <summary>ACT-23.1 · Avisos de mantenimiento o fin del servicio vigentes (sin sesión). Vacío = todo normal.</summary>
    public Task<ResultadoApi<List<AvisoBloqueoRespuesta>>> ObtenerBloqueosAsync(CancellationToken ct = default) =>
        EnviarAsync<List<AvisoBloqueoRespuesta>>(HttpMethod.Get, "api/estado", null, false, ct);

    // ---------------------------------------------------------------- Perfil (con token)

    /// <summary>ACT-19.1 · Borra la cuenta y todos sus datos (pide la contraseña). 204 = borrada.</summary>
    public Task<ResultadoApi<bool>> EliminarCuentaAsync(string contrasena, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Post, "api/cuenta/eliminar", new { contrasena }, true, ct, sinCuerpo: true,
            cerrarSesionSi401: false);   // aquí el 401 es «contraseña incorrecta», no sesión vencida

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

    // ---------------------------------------------------------------- Registro y progreso (ACT-16)

    private static string F(DateOnly d) => d.ToString("yyyy-MM-dd");

    /// <summary>Buscador de alimentos y platos (2 letras o más). Con <paramref name="comida"/>, solo los aptos para esa comida.</summary>
    public Task<ResultadoApi<BusquedaRespuesta>> BuscarAsync(string texto, string? comida = null, int tamano = 20,
        CancellationToken ct = default) =>
        EnviarAsync<BusquedaRespuesta>(HttpMethod.Get,
            $"api/alimentos?buscar={Uri.EscapeDataString(texto.Trim())}&tamano={tamano}"
            + (string.IsNullOrEmpty(comida) ? "" : $"&comida={Uri.EscapeDataString(comida)}"), null, true, ct);

    public Task<ResultadoApi<RegistroRespuesta>> RegistrarComidaAsync(RegistroComidaSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<RegistroRespuesta>(HttpMethod.Post, "api/registros", s, true, ct);

    public Task<ResultadoApi<RegistrosDiaRespuesta>> ObtenerRegistrosAsync(DateOnly? fecha = null, CancellationToken ct = default) =>
        EnviarAsync<RegistrosDiaRespuesta>(HttpMethod.Get, "api/registros" + (fecha is DateOnly f ? $"?fecha={F(f)}" : ""), null, true, ct);

    public Task<ResultadoApi<bool>> BorrarRegistroAsync(int id, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Delete, $"api/registros/{id}", null, true, ct, sinCuerpo: true);

    public Task<ResultadoApi<AguaDiaRespuesta>> ObtenerAguaAsync(DateOnly? fecha = null, CancellationToken ct = default) =>
        EnviarAsync<AguaDiaRespuesta>(HttpMethod.Get, "api/agua" + (fecha is DateOnly f ? $"?fecha={F(f)}" : ""), null, true, ct);

    public Task<ResultadoApi<RegistroAguaRespuesta>> RegistrarAguaAsync(int ml, CancellationToken ct = default) =>
        EnviarAsync<RegistroAguaRespuesta>(HttpMethod.Post, "api/agua", new RegistroAguaSolicitud(ml), true, ct);

    /// <summary>ACT-18 · Un vaso de agua verificado con foto (la app ya reconoció el envase en el teléfono).</summary>
    public Task<ResultadoApi<RegistroAguaRespuesta>> RegistrarAguaVerificadaAsync(int ml, HuellaFotoSolicitud? foto = null,
        CancellationToken ct = default) =>
        EnviarAsync<RegistroAguaRespuesta>(HttpMethod.Post, "api/agua", new RegistroAguaSolicitud(ml, null, true, foto), true, ct);

    // ACT-19: recordatorios de agua (la configuración se guarda en la cuenta; los avisos los programa el celular)
    public Task<ResultadoApi<RecordatorioAguaRespuesta>> ObtenerRecordatoriosAguaAsync(CancellationToken ct = default) =>
        EnviarAsync<RecordatorioAguaRespuesta>(HttpMethod.Get, "api/agua/recordatorios", null, true, ct);

    public Task<ResultadoApi<RecordatorioAguaRespuesta>> GuardarRecordatoriosAguaAsync(RecordatorioAguaSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<RecordatorioAguaRespuesta>(HttpMethod.Put, "api/agua/recordatorios", s, true, ct);

    public Task<ResultadoApi<bool>> BorrarAguaAsync(int id, CancellationToken ct = default) =>
        EnviarAsync<bool>(HttpMethod.Delete, $"api/agua/{id}", null, true, ct, sinCuerpo: true);

    public Task<ResultadoApi<RegistroPesoRespuesta>> RegistrarPesoAsync(decimal pesoKg, CancellationToken ct = default) =>
        EnviarAsync<RegistroPesoRespuesta>(HttpMethod.Post, "api/peso", new PesoSolicitud(pesoKg), true, ct);

    public Task<ResultadoApi<ProgresoDiaRespuesta>> ObtenerProgresoDiaAsync(DateOnly? fecha = null, CancellationToken ct = default) =>
        EnviarAsync<ProgresoDiaRespuesta>(HttpMethod.Get, "api/progreso/dia" + (fecha is DateOnly f ? $"?fecha={F(f)}" : ""), null, true, ct);

    /// <summary>Los últimos 7 días hasta <paramref name="hasta"/> (sin valor: hoy).</summary>
    public Task<ResultadoApi<ProgresoPeriodoRespuesta>> ObtenerProgresoSemanaAsync(DateOnly? hasta = null, CancellationToken ct = default) =>
        EnviarAsync<ProgresoPeriodoRespuesta>(HttpMethod.Get, "api/progreso" + (hasta is DateOnly f ? $"?hasta={F(f)}" : ""), null, true, ct);

    // ---------------------------------------------------------------- Envío común

    private async Task<ResultadoApi<T>> EnviarAsync<T>(HttpMethod metodo, string ruta, object? cuerpo, bool conToken,
        CancellationToken ct, bool sinCuerpo = false, bool cerrarSesionSi401 = true)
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

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized && conToken && cerrarSesionSi401)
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
