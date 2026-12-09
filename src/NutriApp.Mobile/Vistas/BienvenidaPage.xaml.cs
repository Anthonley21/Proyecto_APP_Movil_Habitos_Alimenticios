using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class BienvenidaPage : PaginaBase
{
    // Raíz de Shell: se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public BienvenidaPage() : base(Servicio<BienvenidaViewModel>())
    {
        InitializeComponent();
    }
}
