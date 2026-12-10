using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Catalogos;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Validacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// Pantallas 04–06 · Perfil en 3 pasos (divulgación progresiva): 1 datos del cuerpo, 2 actividad y objetivo,
/// 3 salud y alergias. Sirve para crearlo (POST /api/perfil) y para editarlo (PUT, con «modo=editar»).
/// Cada paso se valida antes de avanzar con las mismas reglas de la API; si la API rechaza algo, vuelve al paso
/// del campo con su mensaje.
/// </summary>
public sealed class PerfilViewModel : VistaModeloBase
{
    public const int TotalPasos = 3;

    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly ComandoAsync _continuar;
    private bool _cargado;

    private int _paso = 1;
    private bool _esEdicion;
    private string _edad = "", _estatura = "", _peso = "";
    private bool _tieneDiabetes, _tieneHipertension;
    private string _errorSexo = "", _errorEdad = "", _errorEstatura = "", _errorPeso = "";
    private string _errorActividad = "", _errorObjetivo = "", _errorSalud = "";

    public PerfilViewModel(ClienteNutriApp api, INavegacion navegacion)
    {
        _api = api;
        _navegacion = navegacion;
        Sexos = [new("F", "Mujer"), new("M", "Hombre")];
        NivelesActividad = [.. Catalogos.Catalogos.NivelesActividad.Select(n => new OpcionSeleccionable(n.Clave, n.Titulo, n.Descripcion))];
        Objetivos = [.. Catalogos.Catalogos.Objetivos.Select(o => new OpcionSeleccionable(o.Clave, o.Titulo, o.Descripcion))];
        Alergenos = [.. Catalogos.Catalogos.Alergenos.Select(a => new OpcionSeleccionable(a.Id.ToString(), a.Nombre))];

        ElegirSexoComando = new Comando(o => Elegir(Sexos, o, () => ErrorSexo = ""));
        ElegirNivelComando = new Comando(o => Elegir(NivelesActividad, o, () => ErrorActividad = ""));
        ElegirObjetivoComando = new Comando(o => Elegir(Objetivos, o, () => ErrorObjetivo = ""));
        AlternarAlergenoComando = new Comando(o => { if (o is OpcionSeleccionable a) a.Seleccionada = !a.Seleccionada; });
        // ACT-19.1: se marca tocando toda la tarjeta, no solo la casilla
        AlternarDiabetesComando = new Comando(() => TieneDiabetes = !TieneDiabetes);
        AlternarHipertensionComando = new Comando(() => TieneHipertension = !TieneHipertension);
        AlternarCondicionComando = new Comando(o => { if (o is CondicionOpcion c) c.Seleccionada = !c.Seleccionada; });
        _continuar = new ComandoAsync(ContinuarAsync, () => !Cargando, MostrarFalla);
        AtrasComando = new ComandoAsync(AtrasAsync, alFallar: MostrarFalla);
    }

    // ---------------------------------------------------------------- Pasos

    public int Paso
    {
        get => _paso;
        private set
        {
            if (SetProperty(ref _paso, Math.Clamp(value, 1, TotalPasos)))
                OnPropertiesChanged(nameof(EsPaso1), nameof(EsPaso2), nameof(EsPaso3), nameof(TextoPaso),
                    nameof(TituloPaso), nameof(Progreso), nameof(TextoBoton));
        }
    }

    public bool EsPaso1 => Paso == 1;
    public bool EsPaso2 => Paso == 2;
    public bool EsPaso3 => Paso == 3;
    public string TextoPaso => $"Paso {Paso} de {TotalPasos}";
    public double Progreso => (double)Paso / TotalPasos;
    public string TituloPaso => Paso switch { 1 => "Tus datos", 2 => "Actividad y objetivo", _ => "Salud y alergias" };
    public string TextoBoton => Paso < TotalPasos ? "Continuar" : EsEdicion ? "Guardar cambios" : "Guardar mi perfil";
    public string TituloPantalla => EsEdicion ? "Editar perfil" : "Tu perfil";

    public bool EsEdicion
    {
        get => _esEdicion;
        private set
        {
            if (SetProperty(ref _esEdicion, value))
                OnPropertiesChanged(nameof(TextoBoton), nameof(TituloPantalla));
        }
    }

    public override void AplicarParametros(IDictionary<string, object> p) =>
        EsEdicion = Texto(p, Rutas.ParamModo) == Rutas.ModoEditar;

    // ---------------------------------------------------------------- Paso 1

    public ObservableCollection<OpcionSeleccionable> Sexos { get; }

    public string EdadTexto { get => _edad; set { if (SetProperty(ref _edad, value ?? "")) ErrorEdad = ""; } }
    public string EstaturaTexto { get => _estatura; set { if (SetProperty(ref _estatura, value ?? "")) ErrorEstatura = ""; } }
    public string PesoTexto { get => _peso; set { if (SetProperty(ref _peso, value ?? "")) ErrorPeso = ""; } }

    public string ErrorSexo { get => _errorSexo; private set => SetProperty(ref _errorSexo, value); }
    public string ErrorEdad { get => _errorEdad; private set => SetProperty(ref _errorEdad, value); }
    public string ErrorEstatura { get => _errorEstatura; private set => SetProperty(ref _errorEstatura, value); }
    public string ErrorPeso { get => _errorPeso; private set => SetProperty(ref _errorPeso, value); }

    // ---------------------------------------------------------------- Paso 2

    public ObservableCollection<OpcionSeleccionable> NivelesActividad { get; }
    public ObservableCollection<OpcionSeleccionable> Objetivos { get; }
    public string ErrorActividad { get => _errorActividad; private set => SetProperty(ref _errorActividad, value); }
    public string ErrorObjetivo { get => _errorObjetivo; private set => SetProperty(ref _errorObjetivo, value); }

    // ---------------------------------------------------------------- Paso 3

    public bool TieneDiabetes { get => _tieneDiabetes; set => SetProperty(ref _tieneDiabetes, value); }

    public bool TieneHipertension
    {
        get => _tieneHipertension;
        set
        {
            if (SetProperty(ref _tieneHipertension, value))
                RevisarSalud();
        }
    }

    public ObservableCollection<OpcionSeleccionable> Alergenos { get; }

    /// <summary>Condiciones sin regla (GET /api/condiciones). Se registran y dan avisos; no cambian el menú.</summary>
    public ObservableCollection<CondicionOpcion> Condiciones { get; } = [];
    public bool HayCondiciones => Condiciones.Count > 0;

    public string ErrorSalud { get => _errorSalud; private set => SetProperty(ref _errorSalud, value); }

    // ---------------------------------------------------------------- Comandos

    public ICommand ElegirSexoComando { get; }
    public ICommand ElegirNivelComando { get; }
    public ICommand ElegirObjetivoComando { get; }
    public ICommand AlternarAlergenoComando { get; }
    public ICommand AlternarDiabetesComando { get; }
    public ICommand AlternarHipertensionComando { get; }
    public ICommand AlternarCondicionComando { get; }
    public ICommand ContinuarComando => _continuar;
    public ICommand AtrasComando { get; }

    protected override void AlCambiarCargando() => _continuar.NotificarCambio();

    private static void Elegir(IEnumerable<OpcionSeleccionable> lista, object? elegida, Action limpiarError)
    {
        if (elegida is not OpcionSeleccionable o)
            return;
        foreach (var x in lista)
            x.Seleccionada = ReferenceEquals(x, o);
        limpiarError();
    }

    private static string? Clave(IEnumerable<OpcionSeleccionable> lista) => lista.FirstOrDefault(x => x.Seleccionada)?.Clave;

    private static void Marcar(IEnumerable<OpcionSeleccionable> lista, string? clave)
    {
        foreach (var x in lista)
            x.Seleccionada = string.Equals(x.Clave, clave, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------- Carga

    public override async Task AlAparecerAsync()
    {
        if (_cargado)
            return;
        Cargando = true;
        MensajeError = "";
        try
        {
            var condiciones = await _api.ObtenerCondicionesAsync();
            if (!condiciones.Exito)
            {
                MensajeError = condiciones.Mensaje;
                return;
            }
            Condiciones.Clear();
            foreach (var c in condiciones.Datos!)
            {
                var o = new CondicionOpcion(c.Id, c.Clave, c.Nombre, c.Descripcion);
                o.PropertyChanged += AlCambiarCondicion;
                Condiciones.Add(o);
            }
            OnPropertyChanged(nameof(HayCondiciones));

            if (EsEdicion)
            {
                var perfil = await _api.ObtenerPerfilAsync();
                if (perfil.Exito)
                    Rellenar(perfil.Datos!);
                else if (perfil.Estado == 404)
                    EsEdicion = false;   // todavía no tiene perfil: se crea
                else
                {
                    MensajeError = perfil.Mensaje;
                    return;
                }
            }
            _cargado = true;
        }
        finally
        {
            Cargando = false;
        }
    }

    /// <summary>Pone en el formulario el perfil guardado (modo editar).</summary>
    public void Rellenar(PerfilRespuesta p)
    {
        Marcar(Sexos, p.Sexo);
        EdadTexto = p.Edad.ToString(System.Globalization.CultureInfo.InvariantCulture);
        EstaturaTexto = Validaciones.Mostrar(p.EstaturaCm);
        PesoTexto = Validaciones.Mostrar(p.PesoKg);
        Marcar(NivelesActividad, p.NivelActividad);
        Marcar(Objetivos, p.Objetivo);
        TieneDiabetes = p.TieneDiabetes;
        TieneHipertension = p.TieneHipertension;
        var ids = p.Alergenos.Select(a => a.Id.ToString()).ToHashSet();
        foreach (var a in Alergenos)
            a.Seleccionada = ids.Contains(a.Clave);
        foreach (var c in Condiciones)
        {
            var guardada = p.Condiciones.FirstOrDefault(x => x.Id == c.Id);
            c.Seleccionada = guardada is not null;
            c.Indicacion = guardada?.IndicacionMedica ?? "";
        }
    }

    private void AlCambiarCondicion(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CondicionOpcion.Seleccionada))
            RevisarSalud();
    }

    /// <summary>Misma regla de la API (ACT-09.2): hipertensión e hipotensión no van juntas.</summary>
    private void RevisarSalud() =>
        ErrorSalud = TieneHipertension && Condiciones.Any(c => c.Seleccionada && c.Clave == "hipotension")
            ? "No puedes marcar hipertensión e hipotensión a la vez. Revisa cuál te diagnosticó tu médico."
            : "";

    // ---------------------------------------------------------------- Validación por paso

    /// <summary>Valida el paso actual. Devuelve true si se puede avanzar.</summary>
    public bool ValidarPaso(int paso)
    {
        switch (paso)
        {
            case 1:
                ErrorSexo = Clave(Sexos) is null ? "Elige tu sexo." : "";
                ErrorEdad = Validaciones.ErrorEdad(EdadTexto);
                ErrorEstatura = Validaciones.ErrorEstatura(EstaturaTexto);
                ErrorPeso = Validaciones.ErrorPeso(PesoTexto);
                return ErrorSexo == "" && ErrorEdad == "" && ErrorEstatura == "" && ErrorPeso == "";
            case 2:
                ErrorActividad = Clave(NivelesActividad) is null ? "Elige cuánta actividad física haces." : "";
                ErrorObjetivo = Clave(Objetivos) is null ? "Elige tu objetivo." : "";
                return ErrorActividad == "" && ErrorObjetivo == "";
            default:
                RevisarSalud();
                if (ErrorSalud != "")
                    return false;
                if (Condiciones.Any(c => c.Seleccionada && c.Indicacion.Trim().Length > Validaciones.IndicacionMaxima))
                {
                    ErrorSalud = $"Lo que indicó tu médico no puede pasar de {Validaciones.IndicacionMaxima} caracteres.";
                    return false;
                }
                return true;
        }
    }

    // ---------------------------------------------------------------- Avanzar, volver y guardar

    public async Task ContinuarAsync()
    {
        MensajeError = "";
        if (!ValidarPaso(Paso))
            return;
        if (Paso < TotalPasos)
        {
            Paso++;
            return;
        }
        // Al guardar se revisan otra vez los 3 pasos (por si se cambió algo al volver atrás)
        for (var p = 1; p <= TotalPasos; p++)
            if (!ValidarPaso(p))
            {
                Paso = p;
                return;
            }
        await GuardarAsync();
    }

    /// <summary>Atrás dentro del formulario: paso anterior; en el paso 1 sale de la pantalla.</summary>
    public async Task AtrasAsync()
    {
        if (!ManejarAtras())
            await _navegacion.IrAAsync(Rutas.Atras);
    }

    /// <summary>Para el botón «atrás» del teléfono: true si se quedó en la pantalla (volvió un paso).</summary>
    public bool ManejarAtras()
    {
        if (Paso <= 1)
            return false;
        MensajeError = "";
        Paso--;
        return true;
    }

    public PerfilSolicitud ArmarSolicitud()
    {
        Validaciones.LeerEntero(EdadTexto, out var edad);
        Validaciones.LeerDecimal(EstaturaTexto, out var estatura);
        Validaciones.LeerDecimal(PesoTexto, out var peso);
        return new PerfilSolicitud(
            Sexo: Clave(Sexos) ?? "",
            Edad: edad,
            EstaturaCm: estatura,
            PesoKg: peso,
            NivelActividad: Clave(NivelesActividad) ?? "",
            Objetivo: Clave(Objetivos) ?? "",
            TieneDiabetes: TieneDiabetes,
            TieneHipertension: TieneHipertension,
            AlergenoIds: [.. Alergenos.Where(a => a.Seleccionada).Select(a => int.Parse(a.Clave, System.Globalization.CultureInfo.InvariantCulture))],
            Condiciones: [.. Condiciones.Where(c => c.Seleccionada)
                .Select(c => new CondicionSolicitud(c.Id, string.IsNullOrWhiteSpace(c.Indicacion) ? null : c.Indicacion.Trim()))]);
    }

    private async Task GuardarAsync()
    {
        Cargando = true;
        try
        {
            var s = ArmarSolicitud();
            var r = EsEdicion ? await _api.ActualizarPerfilAsync(s) : await _api.CrearPerfilAsync(s);
            if (!r.Exito && !EsEdicion && r.Estado == 409)
            {
                EsEdicion = true;   // ya tenía perfil (por ejemplo, desde otro teléfono): se actualiza
                r = await _api.ActualizarPerfilAsync(s);
            }
            if (r.Exito)
            {
                await _navegacion.IrAAsync(Rutas.Atras);
                return;
            }
            if (r.Estado == 401)
                return;   // la sesión venció: la app ya volvió al inicio de sesión
            MostrarErroresDeLaApi(r);
        }
        finally
        {
            Cargando = false;
        }
    }

    /// <summary>Pone cada error junto a su campo y vuelve al primer paso que tenga uno.</summary>
    private void MostrarErroresDeLaApi(ResultadoApi<PerfilRespuesta> r)
    {
        ErrorSexo = r.ErrorDe("sexo");
        ErrorEdad = r.ErrorDe("edad");
        ErrorEstatura = r.ErrorDe("estaturacm", "estatura");
        ErrorPeso = r.ErrorDe("pesokg", "peso");
        ErrorActividad = r.ErrorDe("nivelactividad", "factoractividad");
        ErrorObjetivo = r.ErrorDe("objetivo");
        ErrorSalud = r.ErrorDe("condiciones", "indicacionmedica", "condicionid", "tienehipertension", "alergenoids");

        if (ErrorSexo != "" || ErrorEdad != "" || ErrorEstatura != "" || ErrorPeso != "")
            Paso = 1;
        else if (ErrorActividad != "" || ErrorObjetivo != "")
            Paso = 2;
        else if (ErrorSalud != "")
            Paso = 3;

        var conocidos = new[] { ErrorSexo, ErrorEdad, ErrorEstatura, ErrorPeso, ErrorActividad, ErrorObjetivo, ErrorSalud };
        var otros = r.Errores.Values.Except(conocidos).FirstOrDefault();
        MensajeError = otros ?? r.Mensaje;
    }
}
