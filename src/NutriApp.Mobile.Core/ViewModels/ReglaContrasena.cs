using NutriApp.Mobile.Core.Mvvm;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una regla de la contraseña que se marca mientras la persona escribe.</summary>
public sealed class ReglaContrasena(string texto, Func<string?, bool> cumple) : ObservableObject
{
    private bool _cumple;

    public string Texto { get; } = texto;

    public bool Cumple
    {
        get => _cumple;
        private set
        {
            if (SetProperty(ref _cumple, value))
                OnPropertiesChanged(nameof(Icono), nameof(Estado));
        }
    }

    /// <summary>Marca visible además del color (WCAG 1.4.1).</summary>
    public string Icono => Cumple ? "✓" : "○";

    /// <summary>Para el lector de pantalla.</summary>
    public string Estado => Cumple ? "cumple" : "falta";

    public void Evaluar(string? contrasena) => Cumple = cumple(contrasena);
}
