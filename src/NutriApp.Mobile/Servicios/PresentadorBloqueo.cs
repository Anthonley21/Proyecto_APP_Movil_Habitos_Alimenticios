using NutriApp.Mobile.Core.Avisos;
using NutriApp.Mobile.Vistas;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-23.1 · Pone la pantalla de bloqueo (mantenimiento / fin del servicio) encima de todo cuando
/// <see cref="EstadoServicio"/> dice que hay un bloqueo, y la quita cuando ya no. Si una navegación la saca de la pila
/// (por ejemplo, volver al inicio de sesión), la vuelve a poner.
/// </summary>
public sealed class PresentadorBloqueo
{
    private readonly EstadoServicio _estado;
    private readonly IAbrirEnlace _enlaces;
    private BloqueoPage? _pagina;
    private bool _ocupado;
    private bool _escuchandoShell;
    private bool _cargado;

    public PresentadorBloqueo(EstadoServicio estado, IAbrirEnlace enlaces)
    {
        _estado = estado;
        _enlaces = enlaces;
        _estado.Cambio += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await AplicarAsync());
    }

    /// <summary>
    /// La primera vez muestra el aviso guardado en el celular (si lo hay: así sale aunque no haya internet) y luego
    /// pregunta al servidor, sin hacer esperar a la app.
    /// </summary>
    public void Revisar() => _ = RevisarAsync();

    private async Task RevisarAsync()
    {
        try
        {
            if (!_cargado)
            {
                _cargado = true;
                await _estado.CargarGuardadoAsync();
            }
            await _estado.RevisarAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo revisar el bloqueo: {ex.Message}");
        }
    }

    private async Task AplicarAsync()
    {
        if (_ocupado || Shell.Current is not { } shell)
            return;
        _ocupado = true;
        try
        {
            if (!_escuchandoShell)
            {
                _escuchandoShell = true;
                shell.Navigated += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await AplicarAsync());
            }
            var visible = _pagina is not null && shell.Navigation.ModalStack.Contains(_pagina);
            if (_estado.Bloqueado && !visible)
            {
                _pagina ??= new BloqueoPage(new BloqueoViewModel(_estado, _enlaces));
                await shell.Navigation.PushModalAsync(_pagina, false);
            }
            else if (!_estado.Bloqueado && visible)
            {
                // Siempre queda arriba (con un bloqueo no se abren otros avisos encima)
                if (shell.Navigation.ModalStack.LastOrDefault() == _pagina)
                {
                    await shell.Navigation.PopModalAsync(false);
                    _pagina = null;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo mostrar/quitar la pantalla de bloqueo: {ex.Message}");
        }
        finally
        {
            _ocupado = false;
        }
    }
}
