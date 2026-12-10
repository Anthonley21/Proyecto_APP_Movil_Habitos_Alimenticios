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

    private readonly RecordatoriosAguaViewModel _recordatorios = Servicio<RecordatoriosAguaViewModel>();

    public AguaPage() : base(CrearVm())
    {
        InitializeComponent();
        TarjetaRecordatorios.BindingContext = _recordatorios;   // ACT-19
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
        try
        {
            await _recordatorios.AlAparecerAsync();   // ACT-19: lee la configuración guardada (una vez)
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudieron leer los recordatorios: {ex}");
        }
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
