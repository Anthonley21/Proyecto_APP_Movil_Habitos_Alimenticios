using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

public partial class PerfilPage : PaginaBase
{
    private readonly PerfilViewModel _vm;

    public PerfilPage(PerfilViewModel vm) : base(vm)
    {
        _vm = vm;
        InitializeComponent();
    }

    private bool? _horizontal;

    // ACT-19.3 · En horizontal el encabezado y el botón ocupaban casi todo el alto y el formulario quedaba en una franja.
    // Ahora: a la izquierda el encabezado (volver, paso, avance, título) con el botón abajo; a la derecha el formulario.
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
        var superficie = Recurso("Superficie", Colors.White);
        var fondo = Recurso("Fondo", Color.FromArgb("#F5F6F1"));

        if (horizontal)
        {
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(2, GridUnitType.Star)));
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Ubicar(Encabezado, fila: 0, columna: 0);
            Ubicar(Pie, fila: 1, columna: 0);
            Ubicar(ZonaPasos, fila: 0, columna: 1, filas: 2);
            Pie.BackgroundColor = superficie;   // la columna izquierda queda toda blanca
            Pie.Padding = new Thickness(20, 4, 20, 12);
        }
        else
        {
            Raiz.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            Raiz.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Ubicar(Encabezado, fila: 0, columna: 0);
            Ubicar(ZonaPasos, fila: 1, columna: 0);
            Ubicar(Pie, fila: 2, columna: 0);
            Pie.BackgroundColor = fondo;
            Pie.Padding = new Thickness(20, 8, 20, 20);
        }
    }

    private static Color Recurso(string clave, Color siFalta) =>
        Application.Current?.Resources.TryGetValue(clave, out var valor) == true && valor is Color color ? color : siFalta;

    private static void Ubicar(BindableObject vista, int fila, int columna, int filas = 1, int columnas = 1)
    {
        Grid.SetRow(vista, fila);
        Grid.SetColumn(vista, columna);
        Grid.SetRowSpan(vista, filas);
        Grid.SetColumnSpan(vista, columnas);
    }

    /// <summary>El botón «atrás» del teléfono vuelve un paso sin perder lo escrito (Nielsen 3).</summary>
    protected override bool OnBackButtonPressed() => _vm.ManejarAtras() || base.OnBackButtonPressed();
}
