using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class MiPerfilPage : PaginaBase
{
    // Raíz de Shell (//inicio): se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    private readonly RecordatoriosComidaViewModel _comidas = Servicio<RecordatoriosComidaViewModel>();

    public MiPerfilPage() : base(Servicio<MiPerfilViewModel>())
    {
        InitializeComponent();
        TarjetaComidas.BindingContext = _comidas;   // ACT-21
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _comidas.AlAparecerAsync();   // ACT-21: lee los recordatorios de comidas guardados en el celular
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudieron leer los recordatorios de comidas: {ex}");
        }
    }
}
