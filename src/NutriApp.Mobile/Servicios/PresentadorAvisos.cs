using System.ComponentModel;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Avisos;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.ViewModels;
using NutriApp.Mobile.Vistas;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-23 · Muestra la ventana cuando <see cref="CentroAvisos"/> avisa que hay un aviso, y vuelve a revisar cuando
/// termina la guía de la primera vez (los avisos nunca salen encima de la guía).
/// </summary>
public sealed class PresentadorAvisos
{
    private readonly CentroAvisos _centro;
    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly IAbrirEnlace _enlaces;

    public PresentadorAvisos(CentroAvisos centro, ClienteNutriApp api, INavegacion navegacion, IAbrirEnlace enlaces, GuiaViewModel guia)
    {
        _centro = centro;
        _api = api;
        _navegacion = navegacion;
        _enlaces = enlaces;
        _centro.Mostrar += AlHaberAviso;
        guia.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(GuiaViewModel.Activa) && !guia.Activa)
                _ = RevisarAsync();
        };
    }

    private async Task RevisarAsync()
    {
        try
        {
            await Task.Delay(600);   // que la guía termine de desvanecerse
            await _centro.RevisarAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudieron revisar los avisos: {ex.Message}");
        }
    }

    private void AlHaberAviso(object? sender, AvisoRespuesta aviso) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        try
        {
            if (Shell.Current is not { } shell)
            {
                _centro.Cerrado();
                return;
            }
            AvisoPage? pagina = null;
            var vm = new AvisoViewModel(aviso, _api, _navegacion, _enlaces, async () =>
            {
                if (pagina is not null && shell.Navigation.ModalStack.Contains(pagina))
                    await shell.Navigation.PopModalAsync(false);
                _centro.Cerrado();
            });
            pagina = new AvisoPage(vm);
            await shell.Navigation.PushModalAsync(pagina, false);
        }
        catch (Exception ex)
        {
            _centro.Cerrado();
            System.Diagnostics.Debug.WriteLine($"No se pudo mostrar el aviso: {ex}");
        }
    });
}

/// <summary>ACT-23 · Abre los enlaces de los avisos en el navegador del celular.</summary>
public sealed class AbrirEnlaceMaui : IAbrirEnlace
{
    public Task AbrirAsync(Uri enlace) =>
        MainThread.InvokeOnMainThreadAsync(() => Browser.Default.OpenAsync(enlace, BrowserLaunchMode.SystemPreferred));
}
