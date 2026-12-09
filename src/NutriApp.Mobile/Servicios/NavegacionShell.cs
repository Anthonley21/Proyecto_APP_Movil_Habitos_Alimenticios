using Microsoft.Maui.ApplicationModel;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Servicios;

/// <summary>Navegación de los ViewModels con Shell (siempre en el hilo de la interfaz).</summary>
public sealed class NavegacionShell : INavegacion
{
    public Task IrAAsync(string ruta, IDictionary<string, object>? parametros = null) =>
        MainThread.InvokeOnMainThreadAsync(() =>
            parametros is null
                ? Shell.Current.GoToAsync(ruta)
                : Shell.Current.GoToAsync(ruta, parametros));
}
