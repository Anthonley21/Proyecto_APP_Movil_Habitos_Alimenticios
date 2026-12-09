using System.Windows.Input;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Pantalla 01 del prototipo: qué hace NutriApp y los dos caminos (crear cuenta o iniciar sesión).</summary>
public sealed class BienvenidaViewModel : VistaModeloBase
{
    public BienvenidaViewModel(INavegacion navegacion)
    {
        CrearCuentaComando = new ComandoAsync(() => navegacion.IrAAsync(Rutas.Registro), alFallar: MostrarFalla);
        IniciarSesionComando = new ComandoAsync(() => navegacion.IrAAsync(Rutas.Login), alFallar: MostrarFalla);
    }

    public ICommand CrearCuentaComando { get; }
    public ICommand IniciarSesionComando { get; }
}
