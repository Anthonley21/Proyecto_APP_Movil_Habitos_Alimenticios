using System.Windows.Input;
using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Lo común de las pantallas: indicador de carga, mensaje de error general y parámetros de navegación.</summary>
public abstract class VistaModeloBase : ObservableObject
{
    private bool _cargando, _refrescando;
    private string _mensajeError = "";

    protected VistaModeloBase()
    {
        RefrescarComando = new ComandoAsync(RefrescarAsync, alFallar: MostrarFalla);
    }

    /// <summary>
    /// ACT-16 · «Deslizar para recargar» (RefreshView). Va aparte de <see cref="Cargando"/>: si la RefreshView se ligara a
    /// Cargando, al abrir la pantalla lanzaría una segunda carga al mismo tiempo que la de OnAppearing.
    /// </summary>
    public bool Refrescando { get => _refrescando; set => SetProperty(ref _refrescando, value); }

    public ICommand RefrescarComando { get; }

    private async Task RefrescarAsync()
    {
        try
        {
            await AlAparecerAsync();
        }
        finally
        {
            Refrescando = false;
        }
    }

    public bool Cargando
    {
        get => _cargando;
        protected set
        {
            if (SetProperty(ref _cargando, value))
                AlCambiarCargando();
        }
    }

    /// <summary>Error general de la pantalla ("" = ninguno). La pantalla lo oculta cuando está vacío.</summary>
    public string MensajeError
    {
        get => _mensajeError;
        protected set => SetProperty(ref _mensajeError, value ?? "");
    }

    /// <summary>La pantalla lo llama en OnAppearing.</summary>
    public virtual Task AlAparecerAsync() => Task.CompletedTask;

    /// <summary>Parámetros de la navegación (Shell los entrega a la página, que los pasa aquí).</summary>
    public virtual void AplicarParametros(IDictionary<string, object> parametros) { }

    /// <summary>Para actualizar si los botones se pueden tocar.</summary>
    protected virtual void AlCambiarCargando() { }

    /// <summary>Error inesperado dentro de un comando: se muestra sin cerrar la app.</summary>
    protected void MostrarFalla(Exception ex)
    {
        System.Diagnostics.Debug.WriteLine($"Error en {GetType().Name}: {ex}");
        MensajeError = "Ocurrió un error inesperado. Intenta de nuevo.";
#if DEBUG
        // Solo al desarrollar: el detalle técnico, para saber qué falló sin depurar paso a paso.
        MensajeError += $" ({ex.GetType().Name}: {ex.Message})";
#endif
    }

    protected static string Texto(IDictionary<string, object> p, string clave) =>
        p.TryGetValue(clave, out var v) ? Uri.UnescapeDataString(v?.ToString() ?? "") : "";

    protected static bool Si(IDictionary<string, object> p, string clave) =>
        p.TryGetValue(clave, out var v) && (v is true || string.Equals(v?.ToString(), "true", StringComparison.OrdinalIgnoreCase));
}
