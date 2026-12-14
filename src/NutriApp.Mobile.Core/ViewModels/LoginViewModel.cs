using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// Pantalla 03 · Iniciar sesión. El error de la API es el mismo para correo inexistente y contraseña incorrecta
/// (no revela qué correos existen) y avisa del bloqueo tras 5 intentos. Con sesión iniciada va a //inicio.
/// </summary>
public sealed class LoginViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly ComandoAsync _ingresar;

    private string _correo = "";
    private string _contrasena = "";
    private bool _mostrarContrasena;
    private string _aviso = "";
    private bool _recordar;

    public LoginViewModel(ClienteNutriApp api, INavegacion navegacion, SesionUsuario sesion)
    {
        _api = api;
        _navegacion = navegacion;
        _correo = sesion.Correo ?? "";   // la última cuenta usada en este teléfono
        _ingresar = new ComandoAsync(IngresarAsync, () => PuedeIngresar, MostrarFalla);
        AlternarContrasenaComando = new Comando(() => MostrarContrasena = !MostrarContrasena);
        IrARegistroComando = new ComandoAsync(() => _navegacion.IrAAsync("../" + Rutas.Registro), alFallar: MostrarFalla);
    }

    public override void AplicarParametros(IDictionary<string, object> p)
    {
        var correo = Texto(p, Rutas.ParamCorreo);
        if (correo != "")
            Correo = correo;
        Aviso = Si(p, Rutas.ParamCuentaCreada) ? "Cuenta creada. Ahora inicia sesión."
              : Si(p, Rutas.ParamSesionVencida) ? ClienteNutriApp.MensajeSesionTerminada
              : "";
    }

    public string Correo
    {
        get => _correo;
        set
        {
            if (SetProperty(ref _correo, value ?? ""))
                Actualizar();
        }
    }

    public string Contrasena
    {
        get => _contrasena;
        set
        {
            if (SetProperty(ref _contrasena, value ?? ""))
                Actualizar();
        }
    }

    public bool MostrarContrasena
    {
        get => _mostrarContrasena;
        set
        {
            if (SetProperty(ref _mostrarContrasena, value))
                OnPropertiesChanged(nameof(OcultarContrasena), nameof(TextoMostrar));
        }
    }

    public bool OcultarContrasena => !MostrarContrasena;
    public string TextoMostrar => MostrarContrasena ? "Ocultar" : "Mostrar";

    /// <summary>
    /// ACT-21 · «Mantener mi sesión iniciada en este celular». Sin marcar, la sesión dura 30 minutos; marcada, se
    /// mantiene mientras la persona abra la app de vez en cuando (la app renueva el token sola).
    /// </summary>
    public bool Recordar { get => _recordar; set => SetProperty(ref _recordar, value); }

    /// <summary>Aviso de estado (cuenta creada, sesión vencida). "" = ninguno.</summary>
    public string Aviso { get => _aviso; private set => SetProperty(ref _aviso, value); }

    public bool PuedeIngresar => !Cargando && Correo.Trim().Length > 0 && Contrasena.Length > 0;

    public ICommand IngresarComando => _ingresar;
    public ICommand AlternarContrasenaComando { get; }
    public ICommand IrARegistroComando { get; }

    protected override void AlCambiarCargando() => Actualizar();

    private void Actualizar()
    {
        OnPropertyChanged(nameof(PuedeIngresar));
        _ingresar.NotificarCambio();
    }

    public async Task IngresarAsync()
    {
        if (!PuedeIngresar)
            return;
        MensajeError = "";
        Aviso = "";
        Cargando = true;
        try
        {
            var r = await _api.IniciarSesionAsync(new LoginSolicitud(Correo.Trim(), Contrasena, Recordar));
            if (r.Exito)
            {
                Contrasena = "";
                await _navegacion.IrAAsync(Rutas.Inicio);
                return;
            }
            MensajeError = r.Mensaje;
        }
        finally
        {
            Cargando = false;
        }
    }
}
