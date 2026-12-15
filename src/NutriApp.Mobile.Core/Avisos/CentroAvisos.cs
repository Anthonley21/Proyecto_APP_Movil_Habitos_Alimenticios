using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Core.Avisos;

/// <summary>ACT-23 · Abre un enlace en el navegador del celular (en la app: Browser de MAUI; en las pruebas, un registro).</summary>
public interface IAbrirEnlace
{
    Task AbrirAsync(Uri enlace);
}

/// <summary>
/// ACT-23 · Decide cuándo mostrar un aviso: al abrir Hoy (y al terminar la guía), nunca encima de la guía de la primera
/// vez ni de otro aviso, y cada aviso una sola vez por sesión (si la persona lo cierra con «atrás» sin tocar un botón,
/// vuelve a salir la próxima vez que abra la app). La ventana la dibuja la app al escuchar <see cref="Mostrar"/>.
/// </summary>
/// <remarks>ACT-23.1 · Tampoco sale si la app está bloqueada (mantenimiento o fin del servicio). Los avisos sin botones
/// se muestran igual (la ventana trae una × para cerrarlos; el servidor los obliga a ser «de una sola vez»).</remarks>
public sealed class CentroAvisos(ClienteNutriApp api, GuiaViewModel? guia = null, EstadoServicio? estado = null)
{
    private readonly HashSet<int> _mostradosEnSesion = [];
    private bool _abierto;

    /// <summary>Hay un aviso para mostrar ahora.</summary>
    public event EventHandler<AvisoRespuesta>? Mostrar;

    public bool Abierto => _abierto;

    public async Task RevisarAsync()
    {
        if (_abierto || guia?.Activa == true || estado?.Bloqueado == true || Mostrar is null)
            return;
        var r = await api.ObtenerAvisosAsync();
        if (!r.Exito || r.Datos is null || _abierto || guia?.Activa == true || estado?.Bloqueado == true)
            return;
        var aviso = r.Datos.FirstOrDefault(a => !_mostradosEnSesion.Contains(a.Id));
        if (aviso is null)
            return;
        _mostradosEnSesion.Add(aviso.Id);
        _abierto = true;
        if (aviso.UnaSolaVez)
            _ = api.MarcarAvisoVistoAsync(aviso.Id);   // ya no vuelve a salir aunque no toque nada
        Mostrar.Invoke(this, aviso);
    }

    /// <summary>La ventana se cerró.</summary>
    public void Cerrado() => _abierto = false;
}

/// <summary>Un botón de la ventana del aviso.</summary>
public sealed record BotonAvisoItem(string Texto, bool EsPrincipal, ICommand Comando)
{
    public bool EsSecundario => !EsPrincipal;
}

/// <summary>
/// ACT-23 · La ventana de un aviso: título, mensaje y sus botones. Al tocar uno se guarda la respuesta, se cierra la
/// ventana y se hace su acción (abrir el enlace o ir a la pestaña). La app no sabe de antemano qué avisos existen:
/// dibuja lo que manda el servidor.
/// </summary>
public sealed class AvisoViewModel : ObservableObject
{
    private static readonly IReadOnlySet<string> Pestanas = new HashSet<string> { "hoy", "registrar", "agua", "progreso", "miperfil" };

    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly IAbrirEnlace _enlaces;
    private readonly Func<Task> _cerrar;
    private bool _ocupado;

    public AvisoViewModel(AvisoRespuesta aviso, ClienteNutriApp api, INavegacion navegacion, IAbrirEnlace enlaces, Func<Task> cerrar)
    {
        Aviso = aviso;
        _api = api;
        _navegacion = navegacion;
        _enlaces = enlaces;
        _cerrar = cerrar;
        Botones = aviso.Botones.Select((b, i) => new BotonAvisoItem(b.Texto, b.Estilo != "secundario",
            new ComandoAsync(() => TocarAsync(i)))).ToList();
    }

    public AvisoRespuesta Aviso { get; }
    public string Titulo => Aviso.Titulo;
    public string Mensaje => Aviso.Mensaje;
    public IReadOnlyList<BotonAvisoItem> Botones { get; }

    /// <summary>Al tocar un botón: guarda la respuesta, cierra y hace la acción.</summary>
    public async Task TocarAsync(int indice)
    {
        if (_ocupado || indice < 0 || indice >= Aviso.Botones.Count)
            return;
        _ocupado = true;
        var boton = Aviso.Botones[indice];
        try
        {
            await _api.ResponderAvisoAsync(Aviso.Id, indice);   // si falla (sin internet), el aviso vuelve a salir otro día
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo guardar la respuesta del aviso: {ex.Message}");
        }
        await _cerrar();
        switch (boton.Accion)
        {
            case "enlace" when Uri.TryCreate(boton.Valor, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps:
                await _enlaces.AbrirAsync(uri);
                break;
            case "pestana" when boton.Valor is { } p && Pestanas.Contains(p):
                await _navegacion.IrAAsync("//inicio/" + p);
                break;
        }
    }

    /// <summary>«Atrás» del teléfono: cierra sin responder (vuelve a salir la próxima vez, salvo los de una sola vez).</summary>
    public Task CerrarSinResponderAsync() => _cerrar();
}
