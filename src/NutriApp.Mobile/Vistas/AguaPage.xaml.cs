using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-18 · Pestaña del centro (Agua). Al llegar a ella tocando la pestaña se abre la cámara de una vez; al volver de
/// la cámara no se vuelve a abrir (solo cuando se sale de la pestaña y se regresa). También se puede tomar otra foto o
/// elegir una de la galería con los botones.
/// </summary>
public partial class AguaPage : PaginaBase
{
    private bool _abrirCamaraAlAparecer = true;

    public AguaPage() : base(CrearVm())
    {
        InitializeComponent();
    }

    private static RegistrarViewModel CrearVm()
    {
        var vm = Servicio<RegistrarViewModel>();
        vm.Modo = RegistrarViewModel.ModoAgua;
        return vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_abrirCamaraAlAparecer)
            return;
        _abrirCamaraAlAparecer = false;
        try
        {
            await Task.Delay(250);   // que la pestaña termine de mostrarse
            var vm = (RegistrarViewModel)BindingContext;
            if (vm.TomarFotoAguaComando.CanExecute(null))
                vm.TomarFotoAguaComando.Execute(null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo abrir la cámara: {ex}");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _abrirCamaraAlAparecer = true;   // la próxima vez que toque la pestaña, otra foto
    }
}
