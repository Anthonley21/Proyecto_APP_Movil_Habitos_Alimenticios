using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class RegistrarPage : PaginaBase
{
    // Raíz de Shell (pestaña Registrar): se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public RegistrarPage() : base(Servicio<RegistrarViewModel>())
    {
        InitializeComponent();
    }
}
