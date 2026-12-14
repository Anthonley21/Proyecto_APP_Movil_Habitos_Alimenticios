using Microsoft.Extensions.DependencyInjection;
using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-13 · Base de las pantallas: conecta la página con su ViewModel, le avisa cuando aparece y le pasa los
/// parámetros de la navegación de Shell (IQueryAttributable).
/// </summary>
public abstract class PaginaBase : ContentPage, IQueryAttributable
{
    protected PaginaBase(VistaModeloBase vm)
    {
        Vm = vm;
        BindingContext = vm;
    }

    /// <summary>Para las raíces de Shell (ContentTemplate no usa inyección de dependencias).</summary>
    protected static T Servicio<T>() where T : notnull =>
        IPlatformApplication.Current!.Services.GetRequiredService<T>();

    protected VistaModeloBase Vm { get; }


    /// <summary>
    /// ACT-20 · Si la guía de la primera vez está abierta, al aparecer una pantalla vuelve a buscar qué iluminar en
    /// ella (la capa de la guía cubre toda la ventana: <see cref="Servicios.GuiaEnPantalla"/>).
    /// </summary>
    private static void PrepararGuia()
    {
        if (Servicio<GuiaViewModel>().Activa)
            Servicio<Servicios.GuiaEnPantalla>().Refrescar();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _ = Suave.Entrar(Content);   // ACT-22: la pantalla entra con un fundido corto
        PrepararGuia();
        try
        {
            await Vm.AlAparecerAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error al abrir {GetType().Name}: {ex}");
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) => Vm.AplicarParametros(query);
}
