using System.Collections.ObjectModel;
using System.Windows.Input;
using NutriApp.Mobile.Core.Comidas;
using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una fila de la tarjeta: la comida, si se avisa y a qué hora.</summary>
public sealed class FilaRecordatorioComida(string comida, TimeOnly hora, bool activa, Action alCambiar) : ObservableObject
{
    private bool _activa = activa;
    private TimeSpan? _hora = hora.ToTimeSpan();

    public string Comida { get; } = comida;
    public string Nombre => RecordatorioComida.Nombre(Comida);

    public bool Activa { get => _activa; set { if (SetProperty(ref _activa, value)) alCambiar(); } }

    // TimeSpan? porque así es TimePicker.Time en .NET 10
    public TimeSpan? Hora { get => _hora; set { if (SetProperty(ref _hora, value)) alCambiar(); } }

    public HorarioComida Horario(TimeOnly siFalta) =>
        new(Comida, Hora is TimeSpan h ? TimeOnly.FromTimeSpan(h) : siFalta, Activa);
}

/// <summary>
/// ACT-21 · Tarjeta «Recordarme mis comidas» (Perfil): un aviso a la hora de cada comida que la persona elija
/// («¿Ya elegiste tu almuerzo?»). Todo se guarda en el celular (<see cref="IAvisosComida"/>), sin pasar por la API.
/// </summary>
public sealed class RecordatoriosComidaViewModel : VistaModeloBase
{
    private readonly IAvisosComida? _avisos;
    private bool _activo, _cargado;
    private string _confirmacion = "", _error = "";

    public RecordatoriosComidaViewModel(IAvisosComida? avisos = null)
    {
        _avisos = avisos;
        GuardarComando = new ComandoAsync(GuardarAsync, alFallar: MostrarFalla);
        foreach (var h in RecordatorioComida.Predeterminados)
            Filas.Add(new FilaRecordatorioComida(h.Comida, h.Hora, h.Activa, AlCambiar));
    }

    public bool Disponible => _avisos?.Disponible == true;
    public bool NoDisponible => !Disponible;

    public bool Activo
    {
        get => _activo;
        set { if (SetProperty(ref _activo, value)) AlCambiar(); }
    }

    public ObservableCollection<FilaRecordatorioComida> Filas { get; } = [];

    public string Confirmacion
    {
        get => _confirmacion;
        private set { if (SetProperty(ref _confirmacion, value)) OnPropertyChanged(nameof(HayConfirmacion)); }
    }
    public bool HayConfirmacion => Confirmacion.Length > 0;

    public string Error { get => _error; private set => SetProperty(ref _error, value); }

    public ICommand GuardarComando { get; }

    private void AlCambiar() => Confirmacion = "";

    /// <summary>Lee lo guardado en el celular (una vez).</summary>
    public override Task AlAparecerAsync()
    {
        if (_cargado || _avisos is null)
            return Task.CompletedTask;
        _cargado = true;
        var c = _avisos.Leer();
        Filas.Clear();
        foreach (var h in c.Horarios)
            Filas.Add(new FilaRecordatorioComida(h.Comida, h.Hora, h.Activa, AlCambiar));
        Activo = c.Activo && Disponible;
        Confirmacion = "";
        return Task.CompletedTask;
    }

    private IReadOnlyList<HorarioComida> Horarios() =>
        Filas.Select(f => f.Horario(RecordatorioComida.Predeterminados.First(p => p.Comida == f.Comida).Hora)).ToList();

    private async Task GuardarAsync()
    {
        Error = "";
        Confirmacion = "";
        if (!Disponible)
        {
            Error = "Los recordatorios solo funcionan en la app de Android.";
            return;
        }
        if (!Activo)
        {
            _avisos!.Cancelar();
            Confirmacion = "Recordatorios de comidas apagados.";
            return;
        }
        var horarios = Horarios();
        var activos = horarios.Where(h => h.Activa).OrderBy(h => h.Hora).ToList();
        if (activos.Count == 0)
        {
            Error = "Marca al menos una comida.";
            return;
        }
        if (!await _avisos!.PedirPermisoAsync())
        {
            Activo = false;
            Error = "Sin permiso de notificaciones no podemos recordarte. Actívalo en Ajustes del celular › Apps › NutriApp › Notificaciones.";
            return;
        }
        _avisos.Programar(horarios);
        Confirmacion = "Listo: te avisaremos " + string.Join(", ", activos.Select(h => $"{h.Comida} a las {h.Hora:HH\\:mm}")) + ".";
    }
}
