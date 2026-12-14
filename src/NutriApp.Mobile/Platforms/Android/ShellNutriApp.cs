using Microsoft.Maui.Controls.Handlers.Compatibility;   // ShellRenderer
using Microsoft.Maui.Controls.Platform.Compatibility;   // ShellItemRenderer, IShellContext

namespace NutriApp.Mobile;

/// <summary>
/// ACT-20 · En Android, tocar la pestaña en la que ya estás no hacía nada: si estabas en las opciones de una comida y
/// tocabas «Hoy», te quedabas ahí. Ahora vuelve al inicio de esa pestaña, como en la mayoría de apps.
/// </summary>
public sealed class ShellNutriApp : ShellRenderer
{
    protected override IShellItemRenderer CreateShellItemRenderer(ShellItem shellItem) => new PestanasNutriApp(this);

    private sealed class PestanasNutriApp(IShellContext contexto) : ShellItemRenderer(contexto)
    {
        protected override void OnTabReselected(ShellSection shellSection)
        {
            base.OnTabReselected(shellSection);
            if (shellSection.Navigation.NavigationStack.Count > 1)
                _ = VolverAlInicioAsync(shellSection);
        }

        private static async Task VolverAlInicioAsync(ShellSection seccion)
        {
            try
            {
                await seccion.Navigation.PopToRootAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo volver al inicio de la pestaña: {ex.Message}");
            }
        }
    }
}
