using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class LoginPage : PaginaBase
{
    private readonly LoginViewModel _vm;

    public LoginPage(LoginViewModel vm) : base(vm)
    {
        _vm = vm;
        InitializeComponent();
    }

    /// <summary>ACT-21 · El texto de «Mantener mi sesión iniciada» también marca la casilla.</summary>
    private void AlTocarRecordar(object? sender, TappedEventArgs e) => _vm.Recordar = !_vm.Recordar;

    /// <summary>ACT-19.1 · «Siguiente» en el teclado del correo pasa a la contraseña.</summary>
    private void AlTerminarCorreo(object? sender, EventArgs e) => CampoContrasena.Focus();
}
