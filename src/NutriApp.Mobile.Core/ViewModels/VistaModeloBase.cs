using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Lo común de las pantallas: indicador de carga, mensaje de error general y parámetros de navegación.</summary>
public abstract class VistaModeloBase : ObservableObject
{
    private bool _cargando;
    private string _mensajeError = "";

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
    protected void MostrarFalla(Exception _) =>
        MensajeError = "Ocurrió un error inesperado. Intenta de nuevo.";

    protected static string Texto(IDictionary<string, object> p, string clave) =>
        p.TryGetValue(clave, out var v) ? Uri.UnescapeDataString(v?.ToString() ?? "") : "";

    protected static bool Si(IDictionary<string, object> p, string clave) =>
        p.TryGetValue(clave, out var v) && (v is true || string.Equals(v?.ToString(), "true", StringComparison.OrdinalIgnoreCase));
}
