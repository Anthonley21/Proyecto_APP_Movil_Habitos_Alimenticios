using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class MiPerfilPage : PaginaBase
{
    // Raíz de Shell (//inicio): se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public MiPerfilPage() : base(Servicio<MiPerfilViewModel>())
    {
        InitializeComponent();
    }
}
