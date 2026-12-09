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
}
