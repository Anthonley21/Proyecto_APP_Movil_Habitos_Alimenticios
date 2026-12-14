using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Catalogos;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;
using NutriApp.Mobile.Core.Validacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una condición guardada, para mostrarla en el resumen.</summary>
public sealed record CondicionResumen(string Nombre, string Indicacion)
{
    public bool TieneIndicacion => Indicacion.Length > 0;
}

/// <summary>
/// Pantalla 12 · Perfil (resumen). Es la raíz con sesión iniciada (//inicio). Si la persona todavía no tiene
/// perfil, la lleva una vez al formulario. Muestra la energía diaria (GET /api/perfil/requerimiento) y permite
/// editar el perfil y cerrar la sesión.
/// </summary>
public sealed class MiPerfilViewModel : VistaModeloBase
{
    private static readonly CultureInfo Ec = CultureInfo.GetCultureInfo("es-EC");

    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly SesionUsuario _sesion;
    private bool _yaEnvioAlFormulario;

    private bool _tienePerfil, _sinPerfil;
    private string _inicial = "", _correo = "", _sexo = "", _edad = "", _estatura = "", _peso = "";
    private string _actividad = "", _actividadDetalle = "", _objetivo = "", _salud = "", _alergias = "";
    private string _kcal = "", _detalleKcal = "", _avisoKcal = "";
    private bool _confirmandoEliminar;
    private string _contrasenaEliminar = "", _errorEliminar = "";

    public MiPerfilViewModel(ClienteNutriApp api, INavegacion navegacion, SesionUsuario sesion)
    {
        _api = api;
        _navegacion = navegacion;
        _sesion = sesion;
        EditarComando = new ComandoAsync(() => _navegacion.IrAAsync(Rutas.Perfil,
            new Dictionary<string, object> { [Rutas.ParamModo] = Rutas.ModoEditar }), alFallar: MostrarFalla);
        CompletarComando = new ComandoAsync(() => _navegacion.IrAAsync(Rutas.Perfil), alFallar: MostrarFalla);
        CerrarSesionComando = new ComandoAsync(CerrarSesionAsync, alFallar: MostrarFalla);
        AyudaComando = new ComandoAsync(() => _navegacion.IrAAsync(Rutas.Ayuda), alFallar: MostrarFalla);   // ACT-20
        ReintentarComando = new ComandoAsync(CargarAsync, alFallar: MostrarFalla);
        PedirEliminarComando = new Comando(() => { ConfirmandoEliminar = !ConfirmandoEliminar; ContrasenaEliminar = ""; ErrorEliminar = ""; });
        _eliminar = new ComandoAsync(EliminarCuentaAsync, () => ContrasenaEliminar.Length > 0 && !Cargando, MostrarFalla);
    }

    private readonly ComandoAsync _eliminar;

    public bool TienePerfil { get => _tienePerfil; private set => SetProperty(ref _tienePerfil, value); }
    public bool SinPerfil { get => _sinPerfil; private set => SetProperty(ref _sinPerfil, value); }

    public string Inicial { get => _inicial; private set => SetProperty(ref _inicial, value); }
    public string Correo { get => _correo; private set => SetProperty(ref _correo, value); }
    public string Sexo { get => _sexo; private set => SetProperty(ref _sexo, value); }
    public string Edad { get => _edad; private set => SetProperty(ref _edad, value); }
    public string Estatura { get => _estatura; private set => SetProperty(ref _estatura, value); }
    public string Peso { get => _peso; private set => SetProperty(ref _peso, value); }
    public string Actividad { get => _actividad; private set => SetProperty(ref _actividad, value); }
    public string ActividadDetalle { get => _actividadDetalle; private set => SetProperty(ref _actividadDetalle, value); }
    public string Objetivo { get => _objetivo; private set => SetProperty(ref _objetivo, value); }
    public string Salud { get => _salud; private set => SetProperty(ref _salud, value); }
    public string Alergias { get => _alergias; private set => SetProperty(ref _alergias, value); }
    public ObservableCollection<CondicionResumen> Condiciones { get; } = [];
    public bool HayCondiciones => Condiciones.Count > 0;

    /// <summary>Energía diaria recomendada, por ejemplo "1 410".</summary>
    public string KcalDia { get => _kcal; private set { if (SetProperty(ref _kcal, value)) OnPropertyChanged(nameof(HayKcal)); } }
    public bool HayKcal => KcalDia.Length > 0;
    public string DetalleKcal { get => _detalleKcal; private set => SetProperty(ref _detalleKcal, value); }
    /// <summary>Aviso cuando no se pudo calcular (por ejemplo, edad fuera de rango con el paso de los años).</summary>
    public string AvisoKcal { get => _avisoKcal; private set => SetProperty(ref _avisoKcal, value); }

    public ICommand EditarComando { get; }
    public ICommand CompletarComando { get; }
    public ICommand CerrarSesionComando { get; }
    /// <summary>ACT-20 · Abre la ayuda de cada pantalla (desde ahí se puede ver la guía otra vez).</summary>
    public ICommand AyudaComando { get; }
    public ICommand ReintentarComando { get; }

    // ---------------------------------------------------------------- ACT-19.1 · Eliminar la cuenta
    // Al crear la cuenta se promete «Puedo verlos o borrarlos cuando quiera» (LOPDP); la API lo permitía desde
    // ACT-09 (POST api/cuenta/eliminar con la contraseña), pero la app no tenía cómo.

    /// <summary>Muestra u oculta la confirmación (contraseña) para eliminar la cuenta.</summary>
    public bool ConfirmandoEliminar
    {
        get => _confirmandoEliminar;
        private set { if (SetProperty(ref _confirmandoEliminar, value)) OnPropertyChanged(nameof(TextoPedirEliminar)); }
    }
    public string TextoPedirEliminar => ConfirmandoEliminar ? "No, conservar mi cuenta" : "Eliminar mi cuenta";

    public string ContrasenaEliminar
    {
        get => _contrasenaEliminar;
        set { if (SetProperty(ref _contrasenaEliminar, value ?? "")) { ErrorEliminar = ""; _eliminar.NotificarCambio(); } }
    }
    public string ErrorEliminar { get => _errorEliminar; private set => SetProperty(ref _errorEliminar, value); }

    public ICommand PedirEliminarComando { get; }
    public ICommand EliminarCuentaComando => _eliminar;

    public async Task EliminarCuentaAsync()
    {
        if (ContrasenaEliminar.Length == 0)
            return;
        Cargando = true;
        ErrorEliminar = "";
        try
        {
            var r = await _api.EliminarCuentaAsync(ContrasenaEliminar);
            ContrasenaEliminar = "";
            if (!r.Exito)
            {
                ErrorEliminar = r.Estado == 401 ? "La contraseña no es correcta." : r.Mensaje;
                return;
            }
            ConfirmandoEliminar = false;
            _sesion.Cerrar(conservarCorreo: false);
            _yaEnvioAlFormulario = false;
            await _navegacion.IrAAsync(Rutas.Bienvenida);
        }
        finally
        {
            Cargando = false;
        }
    }

    public override Task AlAparecerAsync() => CargarAsync();

    public async Task CargarAsync()
    {
        Cargando = true;
        MensajeError = "";
        try
        {
            Correo = _sesion.Correo ?? "";
            Inicial = Correo.Length > 0 ? Correo[..1].ToUpperInvariant() : "?";

            var r = await _api.ObtenerPerfilAsync();
            if (r.Estado == 401)
                return;   // la app ya volvió al inicio de sesión
            if (r.Estado == 404)
            {
                TienePerfil = false;
                SinPerfil = true;
                if (!_yaEnvioAlFormulario)
                {
                    _yaEnvioAlFormulario = true;   // solo una vez: si vuelve atrás, ve el botón «Completar mi perfil»
                    await _navegacion.IrAAsync(Rutas.Perfil);
                }
                return;
            }
            if (!r.Exito)
            {
                MensajeError = r.Mensaje;
                return;
            }

            Mostrar(r.Datos!);
            TienePerfil = true;
            SinPerfil = false;
            await CargarRequerimientoAsync();
        }
        finally
        {
            Cargando = false;
        }
    }

    /// <summary>Convierte el perfil en textos para la pantalla.</summary>
    public void Mostrar(PerfilRespuesta p)
    {
        Sexo = p.Sexo.Equals("F", StringComparison.OrdinalIgnoreCase) ? "Mujer" : "Hombre";
        Edad = p.Edad.ToString(Ec);
        Estatura = Validaciones.Mostrar(p.EstaturaCm);
        Peso = Validaciones.Mostrar(p.PesoKg);
        Actividad = Catalogos.Catalogos.TituloNivel(p.NivelActividad);
        ActividadDetalle = Catalogos.Catalogos.DescripcionNivel(p.NivelActividad);
        Objetivo = Catalogos.Catalogos.TextoObjetivo(p.Objetivo);
        Salud = (p.TieneDiabetes, p.TieneHipertension) switch
        {
            (true, true) => "Diabetes e hipertensión",
            (true, false) => "Diabetes",
            (false, true) => "Hipertensión",
            _ => "Sin diabetes ni hipertensión",
        };
        Alergias = p.Alergenos.Count == 0 ? "Ninguna" : string.Join(", ", p.Alergenos.Select(a => a.Nombre));
        Condiciones.Clear();
        foreach (var c in p.Condiciones)
            Condiciones.Add(new CondicionResumen(c.Nombre, c.IndicacionMedica ?? ""));
        OnPropertyChanged(nameof(HayCondiciones));
    }

    private async Task CargarRequerimientoAsync()
    {
        var r = await _api.ObtenerRequerimientoAsync();
        if (r.Exito)
        {
            var q = r.Datos!;
            KcalDia = TextosMenu.Entero(q.KcalDia).ToString("#,0", Ec);
            var ajuste = q.AjusteObjetivoKcal switch
            {
                < 0 => $" − {Math.Abs(TextosMenu.Entero(q.AjusteObjetivoKcal)).ToString("#,0", Ec)} por bajar de peso",
                > 0 => $" + {TextosMenu.Entero(q.AjusteObjetivoKcal).ToString("#,0", Ec)} por subir de peso",
                _ => "",
            };
            DetalleKcal = $"Gasto diario {TextosMenu.Entero(q.GastoTotalKcal).ToString("#,0", Ec)} kcal{ajuste}."
                + (q.SeAplicoMinimo ? " Se aplicó el mínimo seguro." : "");
            AvisoKcal = "";
        }
        else
        {
            KcalDia = "";
            DetalleKcal = "";
            AvisoKcal = r.Mensaje;
        }
    }

    private async Task CerrarSesionAsync()
    {
        _sesion.Cerrar(conservarCorreo: true);
        _yaEnvioAlFormulario = false;
        await _navegacion.IrAAsync(Rutas.Bienvenida);
    }
}
