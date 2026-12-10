using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NutriApp.Mobile.Core.Agua;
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
        // ACT-18: agua verificada con foto (ML Kit en Android; en otras plataformas se avisa que no está disponible)
        servicios.AddSingleton<ICamaraAgua, CamaraAgua>();
#if ANDROID
        servicios.AddSingleton<IReconocedorEnvase, ReconocedorEnvaseMlKit>();
        servicios.AddSingleton<IAvisosAgua, AvisosAguaAndroid>();   // ACT-19: recordatorios de agua
        servicios.AddSingleton<IHuellaFoto, HuellaFotoAndroid>();   // ACT-19: la misma foto no cuenta dos veces
#else
        servicios.AddSingleton<IReconocedorEnvase, ReconocedorNoDisponible>();
        servicios.AddSingleton<IAvisosAgua, AvisosNoDisponibles>();
        servicios.AddSingleton<IHuellaFoto, HuellaBasica>();
#endif
        servicios.AddTransient<RecordatoriosAguaViewModel>(sp => new RecordatoriosAguaViewModel(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<IAvisosAgua>()));
        servicios.AddTransient<RegistrarViewModel>(sp => new RegistrarViewModel(sp.GetRequiredService<ClienteNutriApp>(), null,
            sp.GetRequiredService<IReconocedorEnvase>(), sp.GetRequiredService<ICamaraAgua>(), sp.GetRequiredService<IHuellaFoto>()));
        servicios.AddTransient<ProgresoViewModel>(sp => new ProgresoViewModel(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<INavegacion>()));   // ACT-19.1: «Anotar mi peso»
        servicios.AddTransient<RegistroPage>();
        servicios.AddTransient<LoginPage>();
        servicios.AddTransient<PerfilPage>();
        servicios.AddTransient<ComidaMenuPage>();

#if ANDROID
        // ACT-18 (issue #20): el teclado numérico de Android solo dejaba escribir el punto (según el idioma del
        // teléfono), pero los ejemplos dicen «69,5». Los campos numéricos aceptan coma y punto; la app lee los dos.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(IEntry.Keyboard), (h, v) =>
        {
            if (v.Keyboard != Keyboard.Numeric) return;
            h.PlatformView.KeyListener = global::Android.Text.Method.DigitsKeyListener.GetInstance("0123456789.,");
            h.PlatformView.SetRawInputType(global::Android.Text.InputTypes.ClassNumber | global::Android.Text.InputTypes.NumberFlagDecimal);
        });
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
