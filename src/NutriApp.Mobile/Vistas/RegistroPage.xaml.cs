using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class RegistroPage : PaginaBase
{
    private readonly RegistroViewModel _vm;

    public RegistroPage(RegistroViewModel vm) : base(vm)
    {
        _vm = vm;
        InitializeComponent();
    }

    /// <summary>El texto del consentimiento también marca la casilla (objetivo táctil más grande).</summary>
    private void AlTocarConsentimiento(object? sender, TappedEventArgs e) => _vm.AceptaDatos = !_vm.AceptaDatos;

    /// <summary>ACT-21 · El texto de «Mantener mi sesión iniciada» también marca la casilla.</summary>
    private void AlTocarRecordar(object? sender, TappedEventArgs e) => _vm.Recordar = !_vm.Recordar;

    /// <summary>ACT-19.1 · «Siguiente» en el teclado del correo pasa a la contraseña.</summary>
    private void AlTerminarCorreo(object? sender, EventArgs e) => CampoContrasena.Focus();
}
