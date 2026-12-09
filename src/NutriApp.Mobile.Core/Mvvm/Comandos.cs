using System.Windows.Input;

namespace NutriApp.Mobile.Core.Mvvm;

/// <summary>Comando síncrono para botones (ICommand), con o sin parámetro.</summary>
public sealed class Comando(Action<object?> ejecutar, Func<object?, bool>? puede = null) : ICommand
{
    public Comando(Action ejecutar, Func<bool>? puede = null)
        : this(_ => ejecutar(), puede is null ? null : _ => puede()) { }

    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parametro) => puede?.Invoke(parametro) ?? true;
    public void Execute(object? parametro)
    {
        if (CanExecute(parametro))
            ejecutar(parametro);
    }
    public void NotificarCambio() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Comando asíncrono: mientras se ejecuta queda deshabilitado (evita el doble toque que crearía dos cuentas
/// o dos perfiles). Las excepciones no se pierden: se pasan a <paramref name="alFallar"/>.
/// </summary>
public sealed class ComandoAsync(Func<object?, Task> ejecutar, Func<object?, bool>? puede = null,
    Action<Exception>? alFallar = null) : ICommand
{
    public ComandoAsync(Func<Task> ejecutar, Func<bool>? puede = null, Action<Exception>? alFallar = null)
        : this(_ => ejecutar(), puede is null ? null : _ => puede(), alFallar) { }

    private bool _ejecutando;

    public event EventHandler? CanExecuteChanged;

    public bool Ejecutando => _ejecutando;

    public bool CanExecute(object? parametro) => !_ejecutando && (puede?.Invoke(parametro) ?? true);

    public async void Execute(object? parametro) => await EjecutarAsync(parametro);

    /// <summary>Para las pruebas y para encadenar: espera a que termine.</summary>
    public async Task EjecutarAsync(object? parametro = null)
    {
        if (!CanExecute(parametro))
            return;
        _ejecutando = true;
        NotificarCambio();
        try
        {
            await ejecutar(parametro);
        }
        catch (Exception ex) when (alFallar is not null)
        {
            alFallar(ex);
        }
        finally
        {
            _ejecutando = false;
            NotificarCambio();
        }
    }

    public void NotificarCambio() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
