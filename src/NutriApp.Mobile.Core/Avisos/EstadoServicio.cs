using System.Text.Json;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Mobile.Core.Avisos;

/// <summary>
/// ACT-23.1 · ¿El servicio está en mantenimiento o terminó? Lo revisa la app apenas se abre (antes de iniciar sesión) y
/// cada vez que vuelve al frente. Si el servidor manda un aviso de bloqueo, la app lo muestra en una pantalla que no se
/// puede cerrar; cuando el servidor ya no lo manda, la pantalla se quita sola.
/// <para>El aviso se <b>guarda en el celular</b>: si después la persona abre la app sin internet, le sigue saliendo
/// (hasta que la app pueda volver a preguntar y el servidor diga que terminó, o hasta su fecha «Hasta»).</para>
/// <para>Si la app nunca recibió un aviso y no hay internet, NO se bloquea (se queda como estaba).</para>
/// </summary>
public sealed class EstadoServicio(ClienteNutriApp api, IAlmacenSeguro? almacen = null, TimeProvider? reloj = null)
{
    public const string ClaveGuardado = "nutriapp_bloqueo";

    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    private AvisoBloqueoRespuesta? _bloqueo;

    /// <summary>El aviso de bloqueo vigente (null si no hay, o si ya pasó su fecha «Hasta»).</summary>
    public AvisoBloqueoRespuesta? Bloqueo => _bloqueo is { Hasta: { } h } && h < _reloj.GetUtcNow() ? null : _bloqueo;

    public bool Bloqueado => Bloqueo is not null;

    /// <summary>Empezó, cambió o terminó el bloqueo.</summary>
    public event EventHandler? Cambio;

    /// <summary>Lee el aviso guardado (al abrir la app, antes de preguntar al servidor: así sale aunque no haya internet).</summary>
    public async Task CargarGuardadoAsync()
    {
        if (almacen is null)
            return;
        try
        {
            var json = await almacen.LeerAsync(ClaveGuardado);
            if (string.IsNullOrEmpty(json))
                return;
            var guardado = JsonSerializer.Deserialize<AvisoBloqueoRespuesta>(json, ClienteNutriApp.Json);
            if (guardado is null || (guardado.Hasta is { } h && h < _reloj.GetUtcNow()))
            {
                almacen.Borrar(ClaveGuardado);   // ya terminó
                return;
            }
            Cambiar(guardado);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo leer el aviso de bloqueo guardado: {ex.Message}");
        }
    }

    /// <returns>true si pudo preguntarle al servidor</returns>
    public async Task<bool> RevisarAsync(CancellationToken ct = default)
    {
        // Si el guardado ya pasó su fecha «Hasta», se quita aunque no haya internet
        if (_bloqueo is not null && Bloqueo is null)
        {
            _bloqueo = null;
            almacen?.Borrar(ClaveGuardado);
            Cambio?.Invoke(this, EventArgs.Empty);
        }
        ResultadoApi<List<AvisoBloqueoRespuesta>> r;
        try
        {
            r = await api.ObtenerBloqueosAsync(ct);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo revisar el estado del servicio: {ex.Message}");
            return false;
        }
        if (!r.Exito || r.Datos is null)
            return false;   // sin respuesta: se queda como estaba (con o sin bloqueo)
        var nuevo = r.Datos.FirstOrDefault();
        try
        {
            if (nuevo is null)
                almacen?.Borrar(ClaveGuardado);
            else if (almacen is not null)
                await almacen.GuardarAsync(ClaveGuardado, JsonSerializer.Serialize(nuevo, ClienteNutriApp.Json));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo guardar el aviso de bloqueo: {ex.Message}");
        }
        Cambiar(nuevo);
        return true;
    }

    private void Cambiar(AvisoBloqueoRespuesta? nuevo)
    {
        var antes = Bloqueo;
        _bloqueo = nuevo;
        if (!Igual(antes, Bloqueo))
            Cambio?.Invoke(this, EventArgs.Empty);
    }

    private static bool Igual(AvisoBloqueoRespuesta? a, AvisoBloqueoRespuesta? b) =>
        a is null ? b is null
        : b is not null && a.Id == b.Id && a.Tipo == b.Tipo && a.Titulo == b.Titulo && a.Mensaje == b.Mensaje
          && a.Hasta == b.Hasta && a.Botones.SequenceEqual(b.Botones);
}

/// <summary>
/// ACT-23.1 · La pantalla de bloqueo: ícono según el tipo, título, mensaje, botones que solo abren enlaces y, en
/// mantenimiento, «Volver a comprobar» (que la quita solo si el servidor ya no manda el aviso).
/// </summary>
public sealed class BloqueoViewModel : ObservableObject
{
    private readonly EstadoServicio _estado;
    private readonly IAbrirEnlace _enlaces;
    private bool _comprobando;
    private string _resultado = "";

    public BloqueoViewModel(EstadoServicio estado, IAbrirEnlace enlaces)
    {
        _estado = estado;
        _enlaces = enlaces;
        ComprobarComando = new ComandoAsync(ComprobarAsync);
        _estado.Cambio += (_, _) => Actualizar();
        Actualizar();
    }

    public string Tipo => _estado.Bloqueo?.Tipo ?? "mantenimiento";
    public bool EsMantenimiento => Tipo != "fin";
    public string Icono => EsMantenimiento ? "🛠️" : "👋";
    public string Titulo => _estado.Bloqueo?.Titulo ?? "";
    public string Mensaje => _estado.Bloqueo?.Mensaje ?? "";
    public IReadOnlyList<BotonAvisoItem> Botones { get; private set; } = [];

    public ComandoAsync ComprobarComando { get; }
    public bool Comprobando { get => _comprobando; private set => SetProperty(ref _comprobando, value); }
    public string Resultado { get => _resultado; private set { if (SetProperty(ref _resultado, value)) OnPropertyChanged(nameof(HayResultado)); } }
    public bool HayResultado => Resultado.Length > 0;

    private void Actualizar()
    {
        Botones = (_estado.Bloqueo?.Botones ?? [])
            .Where(b => b.Accion == "enlace")
            .Select(b => new BotonAvisoItem(b.Texto, b.Estilo != "secundario", new ComandoAsync(() => AbrirAsync(b.Valor))))
            .ToList();
        foreach (var p in new[] { nameof(Tipo), nameof(EsMantenimiento), nameof(Icono), nameof(Titulo), nameof(Mensaje), nameof(Botones) })
            OnPropertyChanged(p);
    }

    private async Task AbrirAsync(string? enlace)
    {
        if (Uri.TryCreate(enlace, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            await _enlaces.AbrirAsync(uri);
    }

    private async Task ComprobarAsync()
    {
        Comprobando = true;
        Resultado = "";
        try
        {
            var pudo = await _estado.RevisarAsync();
            if (_estado.Bloqueado && EsMantenimiento)
                Resultado = pudo ? "Todavía no termina. Vuelve a intentarlo en unos minutos." : "No pudimos comprobarlo. Revisa tu conexión.";
        }
        finally
        {
            Comprobando = false;
        }
    }
}
