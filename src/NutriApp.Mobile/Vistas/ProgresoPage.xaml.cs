using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class ProgresoPage : PaginaBase
{
    // Raíz de Shell (pestaña Progreso): se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public ProgresoPage() : base(Servicio<ProgresoViewModel>())
    {
        InitializeComponent();
    }
}
