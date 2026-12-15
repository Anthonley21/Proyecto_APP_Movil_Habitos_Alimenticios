using Microsoft.Extensions.DependencyInjection;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile;

public partial class App : Application
{
    private readonly IServiceProvider _servicios;
    private bool _volviendoAlLogin;

    public App(IServiceProvider servicios, ClienteNutriApp api, INavegacion navegacion)
    {
        _servicios = servicios;
        InitializeComponent();
        // El prototipo y los contrastes verificados (WCAG) son del tema claro.
        UserAppTheme = AppTheme.Light;

        // ACT-13 · Si el token vence o la API lo rechaza, se vuelve al inicio de sesión con un aviso.
        api.SesionExpirada += async (_, _) =>
        {
            // Varias peticiones pueden recibir el 401 a la vez: se navega una sola vez.
            if (_volviendoAlLogin)
                return;
            _volviendoAlLogin = true;
            try
            {
                await navegacion.IrAAsync(Rutas.LoginDesdeCero,
                    new Dictionary<string, object> { [Rutas.ParamSesionVencida] = true });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo volver al inicio de sesión: {ex.Message}");
            }
            finally
            {
                _volviendoAlLogin = false;
            }
        };
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var ventana = new Window(_servicios.GetRequiredService<AppShell>()) { Title = "NutriApp" };
        // ACT-23.1: al volver a la app se revisa otra vez si hay mantenimiento o si ya terminó
        ventana.Resumed += (_, _) => _servicios.GetRequiredService<Servicios.PresentadorBloqueo>().Revisar();
        return ventana;
    }
}
