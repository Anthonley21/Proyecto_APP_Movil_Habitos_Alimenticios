using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Vistas;

namespace NutriApp.Mobile;

public partial class AppShell : Shell
{
    private readonly SesionUsuario _sesion;
    private readonly ClienteNutriApp _api;
    private bool _revisado;

    // ACT-23: PresentadorAvisos se pide aquí para que exista desde el inicio (escucha cuándo hay un aviso)
    public AppShell(SesionUsuario sesion, ClienteNutriApp api, Servicios.PresentadorAvisos avisos)
    {
        _sesion = sesion;
        _api = api;
        InitializeComponent();
        Routing.RegisterRoute(Rutas.Registro, typeof(RegistroPage));
        Routing.RegisterRoute(Rutas.Login, typeof(LoginPage));
        Routing.RegisterRoute(Rutas.Perfil, typeof(PerfilPage));
        Routing.RegisterRoute(Rutas.Comida, typeof(ComidaMenuPage));
        Routing.RegisterRoute(Rutas.Ayuda, typeof(AyudaPage));   // ACT-20
        Loaded += AlCargar;
    }

    /// <summary>Si hay una sesión guardada y vigente, entra directo a //inicio.</summary>
    private async void AlCargar(object? sender, EventArgs e)
    {
        if (_revisado)
            return;
        _revisado = true;
        try
        {
            await _sesion.CargarAsync();
            if (_sesion.EstaActiva)
            {
                // ACT-21: «Mantener mi sesión iniciada» — si al token le queda poco, se pide uno nuevo (sin esperar)
                if (_sesion.DebeRenovar)
                    _ = _api.RenovarSesionAsync();
                await GoToAsync(Rutas.Inicio);
            }
        }
        catch (Exception ex)
        {
            // Si no se puede leer la sesión guardada, simplemente se queda en la bienvenida.
            System.Diagnostics.Debug.WriteLine($"No se pudo recuperar la sesión: {ex.Message}");
        }
    }
}
