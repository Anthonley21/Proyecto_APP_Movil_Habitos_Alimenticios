using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

/// <summary>ACT-20 · Ayuda de cada pantalla (se apila encima de Perfil).</summary>
public partial class AyudaPage : PaginaBase
{
    public AyudaPage(AyudaViewModel vm) : base(vm)
    {
        InitializeComponent();
    }
}
