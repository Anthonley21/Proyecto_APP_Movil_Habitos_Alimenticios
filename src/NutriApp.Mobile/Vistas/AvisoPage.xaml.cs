using NutriApp.Mobile.Core.Avisos;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-23 · Ventana de un aviso. La tarjeta entra con un fundido y creciendo un poco.
/// ACT-23.1 · La tarjeta mide lo que mide su contenido; el mensaje se desplaza solo si es muy largo. Los botones se
/// arman aquí: con 2 van lado a lado (como un diálogo normal) y con 1 o 3, uno debajo del otro.
/// </summary>
public partial class AvisoPage : ContentPage
{
    private readonly AvisoViewModel _vm;

    public AvisoPage(AvisoViewModel vm)
    {
        _vm = vm;
        InitializeComponent();
        BindingContext = vm;
        ArmarBotones();
        SizeChanged += (_, _) => AjustarAlto();
    }

    private void ArmarBotones()
    {
        var botones = _vm.Botones;
        // ACT-23.1: sin botones, se cierra con la × o tocando fuera de la tarjeta
        if (botones.Count == 0)
        {
            BotonCerrar.IsVisible = true;
            BotonCerrar.Clicked += (_, _) => _ = _vm.CerrarSinResponderAsync();
            var toque = new TapGestureRecognizer();
            toque.Tapped += (_, e) =>
            {
                if (e.GetPosition(Tarjeta) is { } p && p.X >= 0 && p.Y >= 0 && p.X <= Tarjeta.Width && p.Y <= Tarjeta.Height)
                    return;   // el toque fue dentro de la tarjeta
                _ = _vm.CerrarSinResponderAsync();
            };
            Fondo.GestureRecognizers.Add(toque);
            ZonaBotones.IsVisible = false;
            return;
        }
        var lado = botones.Count == 2;
        ZonaBotones.ColumnDefinitions.Clear();
        ZonaBotones.RowDefinitions.Clear();
        for (var i = 0; i < (lado ? 2 : 1); i++)
            ZonaBotones.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (var i = 0; i < (lado ? 1 : botones.Count); i++)
            ZonaBotones.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var i = 0; i < botones.Count; i++)
        {
            var b = botones[i];
            var boton = new Button { Text = b.Texto, Command = b.Comando, LineBreakMode = LineBreakMode.TailTruncation };
            if (Application.Current?.Resources.TryGetValue(b.EsPrincipal ? "BotonPrincipal" : "BotonSecundario", out var estilo) == true && estilo is Style s)
                boton.Style = s;
            if (lado)
            {
                boton.FontSize = 15;
                boton.Padding = new Thickness(8, 0);
            }
            // Con 2 botones, el principal va a la derecha (como en los diálogos de Android)
            var columna = lado ? (b.EsPrincipal && !botones[1 - i].EsPrincipal ? 1 : !b.EsPrincipal && botones[1 - i].EsPrincipal ? 0 : i) : 0;
            Grid.SetColumn(boton, columna);
            Grid.SetRow(boton, lado ? 0 : i);
            ZonaBotones.Children.Add(boton);
        }
    }

    /// <summary>El mensaje puede usar hasta ~la mitad de la pantalla (algo más en horizontal, donde hay menos alto).</summary>
    private void AjustarAlto()
    {
        if (Height <= 0)
            return;
        var proporcion = Width > Height ? 0.38 : 0.5;
        ZonaMensaje.MaximumHeightRequest = Math.Max(90, Height * proporcion);
        Fondo.Padding = Width > Height ? new Thickness(28, 12) : new Thickness(28, 24);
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
