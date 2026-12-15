using NutriApp.Mobile.Core.Avisos;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-23.1 · Pantalla de mantenimiento o de fin del servicio. No se puede cerrar: «atrás» no hace nada. Mientras está
/// visible, revisa sola cada minuto si ya terminó o pasó su fecha «Hasta» (si terminó, PresentadorBloqueo la quita).
/// </summary>
public partial class BloqueoPage : ContentPage
{
    private readonly BloqueoViewModel _vm;
    private bool _visible;

    public BloqueoPage(BloqueoViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        Dispatcher.StartTimer(TimeSpan.FromMinutes(1), () =>
        {
            if (!_visible)
                return false;
            if (_vm.ComprobarComando.CanExecute(null))
                _vm.ComprobarComando.Execute(null);
            return true;
        });
        try
        {
            Contenido.Opacity = 0;
            Contenido.TranslationY = 12;
            await Task.WhenAll(Contenido.FadeTo(1, 260, Easing.CubicOut), Contenido.TranslateTo(0, 0, 260, Easing.CubicOut));
        }
        catch (Exception)
        {
            Contenido.Opacity = 1;
            Contenido.TranslationY = 0;
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _visible = false;
    }

    /// <summary>No se puede salir de esta pantalla.</summary>
    protected override bool OnBackButtonPressed() => true;
}
