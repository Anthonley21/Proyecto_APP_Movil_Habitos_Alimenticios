using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class MenuDiaPage : PaginaBase
{
    // Raíz de Shell (pestaña Hoy): se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public MenuDiaPage() : base(Servicio<MenuDiaViewModel>())
    {
        InitializeComponent();
    }
}
