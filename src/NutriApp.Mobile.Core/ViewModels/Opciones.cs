using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Opción que se marca con un toque (sexo, actividad, objetivo, alérgeno).</summary>
public sealed class OpcionSeleccionable(string clave, string titulo, string descripcion = "") : ObservableObject
{
    private bool _seleccionada;

    public string Clave { get; } = clave;
    public string Titulo { get; } = titulo;
    public string Descripcion { get; } = descripcion;
    public bool TieneDescripcion => Descripcion.Length > 0;

    public bool Seleccionada
    {
        get => _seleccionada;
        set
        {
            if (SetProperty(ref _seleccionada, value))
                OnPropertiesChanged(nameof(TituloConMarca), nameof(Estado));
        }
    }

    /// <summary>La marca ✓ acompaña al color (WCAG 1.4.1).</summary>
    public string TituloConMarca => Seleccionada ? "✓ " + Titulo : Titulo;

    /// <summary>Para el lector de pantalla.</summary>
    public string Estado => Seleccionada ? "seleccionada" : "no seleccionada";
}

/// <summary>ACT-09.2 · Condición de salud sin regla (hipoglucemia, hipotensión) con lo que indicó el médico.</summary>
public sealed class CondicionOpcion(int id, string clave, string nombre, string descripcion) : ObservableObject
{
    private bool _seleccionada;
    private string _indicacion = "";

    public int Id { get; } = id;
    public string Clave { get; } = clave;
    public string Nombre { get; } = nombre;
    public string Descripcion { get; } = descripcion;

    public bool Seleccionada
    {
        get => _seleccionada;
        set
        {
            if (SetProperty(ref _seleccionada, value))
                OnPropertyChanged(nameof(Estado));
        }
    }

    /// <summary>Lo que indicó el médico (opcional, máximo 300 caracteres).</summary>
    public string Indicacion { get => _indicacion; set => SetProperty(ref _indicacion, value ?? ""); }

    public string Estado => Seleccionada ? "marcada" : "sin marcar";
}
