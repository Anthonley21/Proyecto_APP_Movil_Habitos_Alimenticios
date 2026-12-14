namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-22 · Movimiento suave en toda la app (antes todo aparecía de golpe):
/// <list type="bullet">
/// <item><c>vistas:Suave.Aparecer="True"</c>: cuando algo pasa de oculto a visible (una confirmación, el «¿Por qué?»,
/// una sección de Ayuda) aparece con un fundido y bajando un poco. Ya va en los estilos de tarjetas y mensajes.</item>
/// <item><c>vistas:Suave.Progreso="{Binding …}"</c> en lugar de <c>Progress</c>: la barra se llena de a poco.</item>
/// <item><see cref="Entrar"/>: cada pantalla entra con un fundido corto (lo llama PaginaBase).</item>
/// </list>
/// Si la persona apagó las animaciones del celular (accesibilidad), Android las salta y todo queda en su lugar
/// (WCAG 2.3.3).
/// </summary>
public static class Suave
{
    /// <summary>Duración de los movimientos: cortos para que no hagan esperar.</summary>
    public const uint Duracion = 220;

    // ------------------------------------------------------------------ Aparecer

    public static readonly BindableProperty AparecerProperty = BindableProperty.CreateAttached(
        "Aparecer", typeof(bool), typeof(Suave), false, propertyChanged: AlCambiarAparecer);

    public static bool GetAparecer(BindableObject b) => (bool)b.GetValue(AparecerProperty);
    public static void SetAparecer(BindableObject b, bool valor) => b.SetValue(AparecerProperty, valor);

    private static void AlCambiarAparecer(BindableObject b, object viejo, object nuevo)
    {
        if (b is not VisualElement v)
            return;
        v.PropertyChanged -= AlCambiarPropiedad;
        if ((bool)nuevo)
            v.PropertyChanged += AlCambiarPropiedad;
    }

    private static void AlCambiarPropiedad(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VisualElement.IsVisible) && sender is VisualElement { IsVisible: true } v)
            _ = AparecerAsync(v);
    }

    private static async Task AparecerAsync(VisualElement v)
    {
        try
        {
            v.CancelAnimations();
            v.Opacity = 0;
            v.TranslationY = -8;
            await Task.WhenAll(v.FadeTo(1, Duracion, Easing.CubicOut), v.TranslateTo(0, 0, Duracion, Easing.CubicOut));
        }
        catch (Exception)
        {
            v.Opacity = 1;
            v.TranslationY = 0;
        }
    }

    // ------------------------------------------------------------------ Progreso

    public static readonly BindableProperty ProgresoProperty = BindableProperty.CreateAttached(
        "Progreso", typeof(double), typeof(Suave), 0d, propertyChanged: AlCambiarProgreso);

    public static double GetProgreso(BindableObject b) => (double)b.GetValue(ProgresoProperty);
    public static void SetProgreso(BindableObject b, double valor) => b.SetValue(ProgresoProperty, valor);

    private static void AlCambiarProgreso(BindableObject b, object viejo, object nuevo)
    {
        if (b is not ProgressBar barra)
            return;
        var valor = Math.Clamp((double)nuevo, 0, 1);
        barra.AbortAnimation("Progress");
        _ = barra.ProgressTo(valor, 600, Easing.CubicOut);
    }

    // ------------------------------------------------------------------ pantallas

    /// <summary>La pantalla entra con un fundido y subiendo un poco.</summary>
    public static async Task Entrar(View? contenido)
    {
        if (contenido is null)
            return;
        try
        {
            contenido.Opacity = 0;
            contenido.TranslationY = 12;
            await Task.WhenAll(contenido.FadeTo(1, 250, Easing.CubicOut), contenido.TranslateTo(0, 0, 250, Easing.CubicOut));
        }
        catch (Exception)
        {
            contenido.Opacity = 1;
            contenido.TranslationY = 0;
        }
    }
}
