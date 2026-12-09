using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class LoginPage : PaginaBase
{
    public LoginPage(LoginViewModel vm) : base(vm)
    {
        InitializeComponent();
    }
}
