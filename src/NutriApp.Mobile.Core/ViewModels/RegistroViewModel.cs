using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Validacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// Pantalla 02 · Crear cuenta. Las reglas de la contraseña se marcan mientras se escribe y el botón se activa solo
/// cuando el correo, la contraseña y el consentimiento (LOPDP) están bien. Al crear la cuenta va al inicio de sesión
/// con el aviso «Cuenta creada» y el correo ya escrito.
/// </summary>
public sealed class RegistroViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly ComandoAsync _crear;

    private string _correo = "";
    private string _contrasena = "";
    private bool _mostrarContrasena;
    private bool _aceptaDatos;
    private bool _recordar;
    private string _errorCorreo = "";
    private string _errorContrasena = "";

    public RegistroViewModel(ClienteNutriApp api, INavegacion navegacion)
    {
        _api = api;
        _navegacion = navegacion;
        Reglas =
        [
            new("Al menos 10 caracteres", Validaciones.TieneLongitud),
            new("Una mayúscula", Validaciones.TieneMayuscula),
            new("Una minúscula", Validaciones.TieneMinuscula),
            new("Un número", Validaciones.TieneNumero),
            new("Al menos 4 caracteres distintos", Validaciones.TieneDistintos),
        ];
        _crear = new ComandoAsync(CrearCuentaAsync, () => PuedeCrear, MostrarFalla);
        AlternarContrasenaComando = new Comando(() => MostrarContrasena = !MostrarContrasena);
        IrALoginComando = new ComandoAsync(() => _navegacion.IrAAsync("../" + Rutas.Login), alFallar: MostrarFalla);
    }

    public IReadOnlyList<ReglaContrasena> Reglas { get; }

    public string Correo
    {
        get => _correo;
        set
        {
            if (SetProperty(ref _correo, value ?? ""))
            {
                ErrorCorreo = "";
                Actualizar();
            }
        }
    }

    public string Contrasena
    {
        get => _contrasena;
        set
        {
            if (SetProperty(ref _contrasena, value ?? ""))
            {
                foreach (var r in Reglas)
                    r.Evaluar(_contrasena);
                ErrorContrasena = "";
                Actualizar();
            }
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

    /// <summary>Consentimiento explícito para datos de salud (LOPDP). Empieza sin marcar.</summary>
    public bool AceptaDatos
    {
        get => _aceptaDatos;
        set
        {
            if (SetProperty(ref _aceptaDatos, value))
                Actualizar();
        }
    }

    /// <summary>
    /// ACT-21 · «Mantener mi sesión iniciada en este celular». Sin marcar, la sesión dura 30 minutos; marcada, se
    /// mantiene mientras la persona abra la app de vez en cuando (la app renueva el token sola).
    /// </summary>
    public bool Recordar { get => _recordar; set => SetProperty(ref _recordar, value); }

    public string ErrorCorreo { get => _errorCorreo; private set => SetProperty(ref _errorCorreo, value); }
    public string ErrorContrasena { get => _errorContrasena; private set => SetProperty(ref _errorContrasena, value); }

    public bool PuedeCrear => !Cargando && Validaciones.CorreoValido(Correo) && Validaciones.ContrasenaValida(Contrasena) && AceptaDatos;

    /// <summary>Qué falta para poder crear la cuenta ("" cuando ya se puede).</summary>
    public string QueFalta =>
        PuedeCrear || Cargando ? ""
        : !Validaciones.CorreoValido(Correo) ? "Escribe un correo válido, por ejemplo ana@ejemplo.com."
        : !Validaciones.ContrasenaValida(Contrasena) ? "La contraseña debe cumplir todas las reglas."
        : "Para continuar, acepta el uso de tus datos de salud.";

    public ICommand CrearCuentaComando => _crear;
    public ICommand AlternarContrasenaComando { get; }
    public ICommand IrALoginComando { get; }

    protected override void AlCambiarCargando() => Actualizar();

    private void Actualizar()
    {
        OnPropertiesChanged(nameof(PuedeCrear), nameof(QueFalta));
        _crear.NotificarCambio();
    }

    /// <summary>Público para las pruebas.</summary>
    public async Task CrearCuentaAsync()
    {
        if (!PuedeCrear)
            return;
        MensajeError = "";
        Cargando = true;
        try
        {
            var r = await _api.RegistrarAsync(new RegistroSolicitud(Correo.Trim(), Contrasena, AceptaDatos));
            if (r.Exito)
            {
                var correo = Correo.Trim();
                // ACT-19.1: se inicia sesión de una vez (antes había que volver a escribir correo y contraseña).
                // Sin perfil, la pestaña Hoy lleva sola al formulario del perfil.
                var login = await _api.IniciarSesionAsync(new LoginSolicitud(correo, Contrasena, Recordar));
                Contrasena = "";   // no se deja la contraseña en memoria más de lo necesario
                if (login.Exito)
                {
                    await _navegacion.IrAAsync(Rutas.Inicio);
                    return;
                }
                // Si el inicio automático falla (red), se va al login con el aviso, como antes
                await _navegacion.IrAAsync("../" + Rutas.Login, new Dictionary<string, object>
                {
                    [Rutas.ParamCuentaCreada] = true,
                    [Rutas.ParamCorreo] = correo,
                });
                return;
            }
            ErrorCorreo = r.ErrorDe("correo");
            ErrorContrasena = r.ErrorDe("contrasena");
            var consentimiento = r.ErrorDe("aceptatratamientodatos");
            MensajeError = consentimiento != "" ? consentimiento : r.Mensaje;
        }
        finally
        {
            Cargando = false;
        }
    }
}
