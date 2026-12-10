using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-18 · Pestaña del centro (Agua): foto del vaso, los vasos de hoy y los recordatorios.
/// ACT-19.1 · La cámara ya NO se abre sola al tocar la pestaña: así se podía ver cuántos vasos llevas o cambiar los
/// recordatorios sin tener que cerrar la cámara primero. Se abre sola solo cuando la persona toca un recordatorio
/// («Es hora de un vaso de agua»), porque ahí sí viene a tomar la foto.
/// </summary>
public partial class AguaPage : PaginaBase
{
    private static AguaPage? _visible;
    private static bool _camaraPendiente;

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

    /// <summary>Lo llama MainActivity al tocar el recordatorio: abre la cámara ahora o al llegar a la pestaña.</summary>
    public static void AbrirCamaraDesdeRecordatorio()
    {
        if (_visible is { } pagina)
            pagina.AbrirCamara();
        else
            _camaraPendiente = true;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = this;
        try
        {
            await _recordatorios.AlAparecerAsync();   // ACT-19: lee la configuración guardada (una vez)
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudieron leer los recordatorios: {ex}");
        }
        if (_camaraPendiente)
        {
            _camaraPendiente = false;
            AbrirCamara();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (ReferenceEquals(_visible, this))
            _visible = null;
    }

    private async void AbrirCamara()
    {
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
}
