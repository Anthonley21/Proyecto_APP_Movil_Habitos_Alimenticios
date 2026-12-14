using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Vistas;

namespace NutriApp.Mobile;

public partial class AppShell : Shell
{
    private readonly SesionUsuario _sesion;
    private bool _revisado;

    public AppShell(SesionUsuario sesion)
    {
        _sesion = sesion;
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
                await GoToAsync(Rutas.Inicio);
        }
        catch (Exception ex)
        {
            // Si no se puede leer la sesión guardada, simplemente se queda en la bienvenida.
            System.Diagnostics.Debug.WriteLine($"No se pudo recuperar la sesión: {ex.Message}");
        }
    }
}
