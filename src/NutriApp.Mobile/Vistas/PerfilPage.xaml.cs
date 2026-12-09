using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class PerfilPage : PaginaBase
{
    private readonly PerfilViewModel _vm;

    public PerfilPage(PerfilViewModel vm) : base(vm)
    {
        _vm = vm;
        InitializeComponent();
    }

    /// <summary>El botón «atrás» del teléfono vuelve un paso sin perder lo escrito (Nielsen 3).</summary>
    protected override bool OnBackButtonPressed() => _vm.ManejarAtras() || base.OnBackButtonPressed();
}
