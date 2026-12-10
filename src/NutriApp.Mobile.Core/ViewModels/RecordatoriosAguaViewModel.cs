using System.Windows.Input;
using NutriApp.Mobile.Core.Agua;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// ACT-19 · Tarjeta «Recordarme tomar agua» de la pestaña Agua. La configuración (encendido, de qué hora a qué hora y
/// cada cuánto) se guarda en la cuenta con PUT api/agua/recordatorios (la API ya existía desde ACT-12); los avisos los
/// programa el celular (<see cref="IAvisosAgua"/>), así llegan aunque la app esté cerrada.
/// </summary>
public sealed class RecordatoriosAguaViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly IAvisosAgua? _avisos;

    private bool _activo, _cargado;
    private TimeSpan? _horaInicio = new TimeSpan(8, 0, 0), _horaFin = new TimeSpan(20, 0, 0);
    private int _indiceIntervalo = 3;   // 2 horas
    private string _confirmacion = "", _error = "";
    // Las horas de las comidas van en el mismo PUT: se devuelven tal como llegaron
    private TimeOnly _desayuno = new(7, 0), _almuerzo = new(12, 30), _cena = new(19, 0);

    public RecordatoriosAguaViewModel(ClienteNutriApp api, IAvisosAgua? avisos = null)
    {
        _api = api;
        _avisos = avisos;
        GuardarComando = new ComandoAsync(GuardarAsync, alFallar: MostrarFalla);
    }

    public bool Disponible => _avisos?.Disponible == true;
    public bool NoDisponible => !Disponible;

    public bool Activo
    {
        get => _activo;
        set
        {
            if (SetProperty(ref _activo, value))
                Confirmacion = "";
        }
    }

    // TimeSpan? porque así es TimePicker.Time en .NET 10 (null = sin elegir: se usa la hora por defecto)
    public TimeSpan? HoraInicio { get => _horaInicio; set { if (SetProperty(ref _horaInicio, value)) AlCambiar(); } }
    public TimeSpan? HoraFin { get => _horaFin; set { if (SetProperty(ref _horaFin, value)) AlCambiar(); } }

    public IReadOnlyList<string> Intervalos { get; } = RecordatorioAgua.Intervalos.Select(RecordatorioAgua.TextoIntervalo).ToList();

    public int IndiceIntervalo
    {
        get => _indiceIntervalo;
        set { if (SetProperty(ref _indiceIntervalo, Math.Clamp(value, 0, RecordatorioAgua.Intervalos.Count - 1))) AlCambiar(); }
    }

    public int IntervaloMin => RecordatorioAgua.Intervalos[IndiceIntervalo];

    public string Confirmacion
    {
        get => _confirmacion;
        private set { if (SetProperty(ref _confirmacion, value)) OnPropertyChanged(nameof(HayConfirmacion)); }
    }
    public bool HayConfirmacion => Confirmacion.Length > 0;

    public string Error { get => _error; private set => SetProperty(ref _error, value); }

    public ICommand GuardarComando { get; }

    private void AlCambiar() => Confirmacion = "";

    public override async Task AlAparecerAsync()
    {
        if (_cargado)
            return;
        var r = await _api.ObtenerRecordatoriosAguaAsync();
        if (!r.Exito)
            return;   // sin perfil (404) o sin conexión: la tarjeta queda con los valores por defecto
        _cargado = true;
        var d = r.Datos!;
        _desayuno = d.HoraDesayuno;
        _almuerzo = d.HoraAlmuerzo;
        _cena = d.HoraCena;
        HoraInicio = d.HoraInicio.ToTimeSpan();
        HoraFin = d.HoraFin.ToTimeSpan();
        var i = RecordatorioAgua.Intervalos.ToList().IndexOf(d.IntervaloMin);
        IndiceIntervalo = i >= 0 ? i : 3;
        // Si estaban encendidos en la cuenta, se vuelven a programar en este celular (por ejemplo tras reinstalar)
        Activo = d.Guardado && d.Activo && Disponible;
        if (Activo)
            _avisos!.Programar(Inicio, Fin, IntervaloMin);
        Confirmacion = "";
    }

    private TimeOnly Inicio => TimeOnly.FromTimeSpan(HoraInicio ?? new TimeSpan(8, 0, 0));
    private TimeOnly Fin => TimeOnly.FromTimeSpan(HoraFin ?? new TimeSpan(20, 0, 0));

    private async Task GuardarAsync()
    {
        Error = "";
        Confirmacion = "";
        if (!Disponible)
        {
            Error = "Los recordatorios solo funcionan en la app de Android.";
            return;
        }
        if (Activo && Fin <= Inicio)
        {
            Error = "La hora de fin debe ser después de la de inicio.";
            return;
        }
        if (Activo && !await _avisos!.PedirPermisoAsync())
        {
            Activo = false;
            Error = "Sin permiso de notificaciones no podemos recordarte. Actívalo en Ajustes del celular › Apps › NutriApp › Notificaciones.";
            return;
        }

        var r = await _api.GuardarRecordatoriosAguaAsync(new RecordatorioAguaSolicitud(
            Activo, Inicio, Activo ? Fin : (Fin <= Inicio ? Inicio.AddHours(1) : Fin), IntervaloMin, _desayuno, _almuerzo, _cena));
        if (r.Estado == 401)
            return;
        if (!r.Exito)
        {
            Error = r.Estado == 404 ? "Primero completa tu perfil en la pestaña Perfil."
                  : r.Errores.Count > 0 ? string.Join(" ", r.Errores.Values) : r.Mensaje;
            return;
        }

        if (Activo)
        {
            _avisos!.Programar(Inicio, Fin, IntervaloMin);
            var n = RecordatorioAgua.AvisosPorDia(Inicio, Fin, IntervaloMin);
            Confirmacion = $"Listo: te recordaremos tomar agua {RecordatorioAgua.TextoIntervalo(IntervaloMin).ToLowerInvariant()}, " +
                           $"de {Inicio:HH\\:mm} a {Fin:HH\\:mm} ({n} {(n == 1 ? "aviso" : "avisos")} al día).";
        }
        else
        {
            _avisos!.Cancelar();
            Confirmacion = "Recordatorios apagados.";
        }
    }
}
