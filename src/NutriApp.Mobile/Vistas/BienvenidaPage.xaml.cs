using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class BienvenidaPage : PaginaBase
{
    private bool? _horizontal;

    // Raíz de Shell: se crea con ContentTemplate, sin inyección; el ViewModel se pide al contenedor.
    public BienvenidaPage() : base(Servicio<BienvenidaViewModel>())
    {
        InitializeComponent();
    }

    // ACT-19.3 · Al girar el celular cambia la distribución: en horizontal la cabecera verde va a la izquierda y los
    // beneficios con los botones a la derecha; así no quedan los botones ocupando casi toda la pantalla.
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0)
            return;

        var horizontal = width > height;
        if (_horizontal == horizontal)
            return;
        _horizontal = horizontal;

        Raiz.RowDefinitions.Clear();
        Raiz.ColumnDefinitions.Clear();
        Botones.ColumnDefinitions.Clear();

        if (horizontal)
        {
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(2, GridUnitType.Star)));
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Ubicar(Cabecera, fila: 0, columna: 0, filas: 2);
            Ubicar(ZonaBeneficios, fila: 0, columna: 1);
            Ubicar(Botones, fila: 1, columna: 1);
            Cabecera.VerticalOptions = LayoutOptions.Fill;
            Cabecera.Padding = new Thickness(28, 24);

            Botones.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Botones.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Ubicar(BotonCrear, fila: 0, columna: 0);
            Ubicar(BotonEntrar, fila: 0, columna: 1);
            Ubicar(TextoEdad, fila: 1, columna: 0, columnas: 2);
            Botones.Padding = new Thickness(24, 4, 24, 12);
        }
        else
        {
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Ubicar(Cabecera, fila: 0, columna: 0);
            Ubicar(ZonaBeneficios, fila: 1, columna: 0);
            Ubicar(Botones, fila: 2, columna: 0);
            Cabecera.Padding = new Thickness(24, 32, 24, 28);

            Botones.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Ubicar(BotonCrear, fila: 0, columna: 0);
            Ubicar(BotonEntrar, fila: 1, columna: 0);
            Ubicar(TextoEdad, fila: 2, columna: 0);
            Botones.Padding = new Thickness(24, 8, 24, 24);
        }
    }

    private static void Ubicar(BindableObject vista, int fila, int columna, int filas = 1, int columnas = 1)
    {
        Grid.SetRow(vista, fila);
        Grid.SetColumn(vista, columna);
        Grid.SetRowSpan(vista, filas);
        Grid.SetColumnSpan(vista, columnas);
    }
}
