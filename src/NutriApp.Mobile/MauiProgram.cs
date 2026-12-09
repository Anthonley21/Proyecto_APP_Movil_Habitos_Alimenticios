using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.ViewModels;
using NutriApp.Mobile.Servicios;
using NutriApp.Mobile.Vistas;

namespace NutriApp.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // ACT-13 · Servicios de la app: una sola sesión y un solo cliente HTTP mientras la app está abierta.
        var servicios = builder.Services;
        servicios.AddSingleton<IAlmacenSeguro, AlmacenSeguroMaui>();
        servicios.AddSingleton<SesionUsuario>(sp => new SesionUsuario(sp.GetRequiredService<IAlmacenSeguro>()));
        servicios.AddSingleton(_ => new HttpClient { BaseAddress = ConfiguracionApi.Direccion, Timeout = ConfiguracionApi.Espera });
        servicios.AddSingleton<ClienteNutriApp>();
        servicios.AddSingleton<INavegacion, NavegacionShell>();
        servicios.AddSingleton<AppShell>();

        // Pantallas y sus ViewModels: nuevos en cada visita (sin datos viejos de otra persona)
        servicios.AddTransient<BienvenidaViewModel>();
        servicios.AddTransient<RegistroViewModel>();
        servicios.AddTransient<LoginViewModel>();
        servicios.AddTransient<PerfilViewModel>();
        servicios.AddTransient<MiPerfilViewModel>();
        servicios.AddTransient<MenuDiaViewModel>(sp => new MenuDiaViewModel(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<INavegacion>()));
        servicios.AddTransient<ComidaMenuViewModel>();
        servicios.AddTransient<RegistrarViewModel>(sp => new RegistrarViewModel(sp.GetRequiredService<ClienteNutriApp>()));
        servicios.AddTransient<ProgresoViewModel>();
        servicios.AddTransient<RegistroPage>();
        servicios.AddTransient<LoginPage>();
        servicios.AddTransient<PerfilPage>();
        servicios.AddTransient<ComidaMenuPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
