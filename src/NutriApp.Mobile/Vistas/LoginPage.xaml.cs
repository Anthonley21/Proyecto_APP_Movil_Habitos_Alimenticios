using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class LoginPage : PaginaBase
{
    public LoginPage(LoginViewModel vm) : base(vm)
    {
        InitializeComponent();
    }

    /// <summary>ACT-19.1 · «Siguiente» en el teclado del correo pasa a la contraseña.</summary>
    private void AlTerminarCorreo(object? sender, EventArgs e) => CampoContrasena.Focus();
}
