using NutriApp.Mobile.Core.Avisos;

namespace NutriApp.Mobile.Vistas;

/// <summary>ACT-23 · Ventana de un aviso. La tarjeta entra con un fundido y creciendo un poco.</summary>
public partial class AvisoPage : ContentPage
{
    private readonly AvisoViewModel _vm;

    public AvisoPage(AvisoViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            Tarjeta.Opacity = 0;
            Tarjeta.Scale = 0.94;
            await Task.WhenAll(Tarjeta.FadeTo(1, 220, Easing.CubicOut), Tarjeta.ScaleTo(1, 220, Easing.CubicOut));
        }
        catch (Exception)
        {
            Tarjeta.Opacity = 1;
            Tarjeta.Scale = 1;
        }
    }

    /// <summary>«Atrás» del teléfono: cierra la ventana sin responder.</summary>
    protected override bool OnBackButtonPressed()
    {
        _ = _vm.CerrarSinResponderAsync();
        return true;
    }
}
