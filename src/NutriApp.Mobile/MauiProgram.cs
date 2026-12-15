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
            .ConfigureMauiHandlers(manejadores =>
            {
#if ANDROID
                // ACT-20: tocar la pestaña en la que ya estás vuelve a su inicio (por ejemplo, de Opciones a Hoy)
                manejadores.AddHandler(typeof(Shell), typeof(ShellNutriApp));
#endif
            })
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
        // ACT-20: la guía de la primera vez es una sola para toda la app (la ven todas las pestañas)
        servicios.AddSingleton<GuiaViewModel>(sp => new GuiaViewModel(sp.GetRequiredService<IAlmacenSeguro>(),
            sp.GetRequiredService<SesionUsuario>(), sp.GetRequiredService<INavegacion>()));
        servicios.AddSingleton<GuiaEnPantalla>();
        // ACT-23: avisos del equipo (ventana encima de todo)
        servicios.AddSingleton<NutriApp.Mobile.Core.Avisos.IAbrirEnlace, AbrirEnlaceMaui>();
        // ACT-23.1: mantenimiento / fin del servicio (pantalla que no se cierra, incluso antes de iniciar sesión)
        servicios.AddSingleton<NutriApp.Mobile.Core.Avisos.EstadoServicio>(sp => new NutriApp.Mobile.Core.Avisos.EstadoServicio(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<IAlmacenSeguro>()));   // se guarda: sale aun sin internet
        servicios.AddSingleton<PresentadorBloqueo>();
        servicios.AddSingleton<NutriApp.Mobile.Core.Avisos.CentroAvisos>(sp => new NutriApp.Mobile.Core.Avisos.CentroAvisos(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<GuiaViewModel>(),
            sp.GetRequiredService<NutriApp.Mobile.Core.Avisos.EstadoServicio>()));
        servicios.AddSingleton<PresentadorAvisos>();   // la capa que oscurece la pantalla e ilumina cada paso
        servicios.AddTransient<AyudaViewModel>();
        servicios.AddTransient<MenuDiaViewModel>(sp => new MenuDiaViewModel(
            sp.GetRequiredService<ClienteNutriApp>(), sp.GetRequiredService<INavegacion>(), null,
            sp.GetRequiredService<GuiaViewModel>(), sp.GetRequiredService<NutriApp.Mobile.Core.Avisos.CentroAvisos>()));
        servicios.AddTransient<ComidaMenuViewModel>();
        // ACT-18: agua verificada con foto (ML Kit en Android; en otras plataformas se avisa que no está disponible)
        servicios.AddSingleton<ICamaraAgua, CamaraAgua>();
#if ANDROID
        servicios.AddSingleton<IReconocedorEnvase, ReconocedorEnvaseMlKit>();
        servicios.AddSingleton<IAvisosAgua, AvisosAguaAndroid>();   // ACT-19: recordatorios de agua
        servicios.AddSingleton<NutriApp.Mobile.Core.Comidas.IAvisosComida, AvisosComidaAndroid>();   // ACT-21: de comidas
        servicios.AddSingleton<IHuellaFoto, HuellaFotoAndroid>();   // ACT-19: la misma foto no cuenta dos veces
#else
        servicios.AddSingleton<IReconocedorEnvase, ReconocedorNoDisponible>();
        servicios.AddSingleton<IAvisosAgua, AvisosNoDisponibles>();
        servicios.AddSingleton<NutriApp.Mobile.Core.Comidas.IAvisosComida, AvisosComidaNoDisponibles>();
        servicios.AddSingleton<IHuellaFoto, HuellaBasica>();
#endif
        servicios.AddTransient<RecordatoriosComidaViewModel>(sp => new RecordatoriosComidaViewModel(
            sp.GetRequiredService<NutriApp.Mobile.Core.Comidas.IAvisosComida>()));   // ACT-21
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
        servicios.AddTransient<AyudaPage>();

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
