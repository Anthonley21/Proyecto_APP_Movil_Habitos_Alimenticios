using NutriApp.Mobile.Core.ViewModels;

namespace NutriApp.Mobile.Vistas;

/// <summary>
/// ACT-18 · Pestaña del centro (Agua): foto del vaso, los vasos de hoy y los recordatorios.
/// ACT-19.1 · La cámara ya NO se abre sola al tocar la pestaña: así se podía ver cuántos vasos llevas o cambiar los
/// recordatorios sin tener que cerrar la cámara primero. Se abre sola solo cuando la persona toca un recordatorio
/// («Es hora de un vaso de agua»), porque ahí sí viene a tomar la foto.
/// </summary>
public partial class AguaPage : PaginaBase
{
    private static AguaPage? _visible;
    private static bool _camaraPendiente;

    private readonly RecordatoriosAguaViewModel _recordatorios = Servicio<RecordatoriosAguaViewModel>();

    private int _vasosAntes = -1;

    // ACT-23.1: los vasos y el anillo se dibujan a mano (DibujoAgua.cs)
    private readonly VasosDibujo _vasos = new();
    private readonly AnilloAguaDibujo _anillo = new();

    public AguaPage() : base(CrearVm())
    {
        InitializeComponent();
        TarjetaRecordatorios.BindingContext = _recordatorios;   // ACT-19
        DibujoVasos.Drawable = _vasos;
        Anillo.Drawable = _anillo;
        DibujoVasos.SizeChanged += (_, _) => AjustarAltoVasos();
        var vm = (RegistrarViewModel)BindingContext;
        vm.PropertyChanged += AlCambiarVasos;   // ACT-22
        Poner(vm);
    }

    private static float ProgresoDe(RegistrarViewModel vm) =>
        vm.VasosMeta <= 0 ? 0f : Math.Min(1f, vm.VasosLlenos / (float)vm.VasosMeta);

    /// <summary>Dibuja los vasos y el anillo tal como están, sin animación.</summary>
    private void Poner(RegistrarViewModel vm)
    {
        _vasos.Poner(vm.VasosLlenos, vm.VasosMeta, vm.Vasos.Count);
        _anillo.Progreso = ProgresoDe(vm);
        AjustarAltoVasos();
        DibujoVasos.Invalidate();
        Anillo.Invalidate();
    }

    private void AjustarAltoVasos()
    {
        if (DibujoVasos.Width <= 0)
            return;
        var alto = _vasos.AltoPara(DibujoVasos.Width);
        if (Math.Abs(DibujoVasos.HeightRequest - alto) > 0.5)
            DibujoVasos.HeightRequest = alto;
        DibujoVasos.Invalidate();
    }

    /// <summary>
    /// ACT-22 · Cuando se suma un vaso, el agua del vaso nuevo sube desde abajo y el anillo avanza (solo si la persona ya
    /// estaba viendo la pestaña: al abrirla, los vasos ya tomados aparecen llenos sin animación).
    /// ACT-23.1 · Ahora se anima el nivel del vaso en el dibujo (antes se movía un Path).
    /// </summary>
    private void AlCambiarVasos(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not RegistrarViewModel vm)
            return;
        if (e.PropertyName == nameof(RegistrarViewModel.VasosMeta))
        {
            Dispatcher.Dispatch(() => Poner(vm));
            return;
        }
        if (e.PropertyName != nameof(RegistrarViewModel.VasosLlenos))
            return;

        var antes = _vasosAntes;
        _vasosAntes = vm.VasosLlenos;
        var llenos = vm.VasosLlenos;
        Dispatcher.Dispatch(() =>
        {
            try
            {
                if (antes < 0 || llenos <= antes)
                {
                    Poner(vm);
                    return;
                }
                // Parte de cómo estaba y llena los vasos nuevos
                _vasos.Poner(antes, vm.VasosMeta, vm.Vasos.Count);
                AjustarAltoVasos();
                var progresoAntes = vm.VasosMeta <= 0 ? 0f : Math.Min(1f, antes / (float)vm.VasosMeta);
                var progresoDespues = ProgresoDe(vm);
                this.AbortAnimation("vasoAgua");
                new Animation(v =>
                {
                    for (var i = antes; i < llenos; i++)
                        _vasos.Nivel(i, (float)v);
                    _anillo.Progreso = progresoAntes + (progresoDespues - progresoAntes) * (float)v;
                    DibujoVasos.Invalidate();
                    Anillo.Invalidate();
                }, 0, 1).Commit(this, "vasoAgua", 16, 900, Easing.CubicOut);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo animar el vaso: {ex.Message}");
                Poner(vm);
            }
        });
    }

    private static RegistrarViewModel CrearVm()
    {
        var vm = Servicio<RegistrarViewModel>();
        vm.Modo = RegistrarViewModel.ModoAgua;
        return vm;
    }

    /// <summary>Lo llama MainActivity al tocar el recordatorio: abre la cámara ahora o al llegar a la pestaña.</summary>
    public static void AbrirCamaraDesdeRecordatorio()
    {
        if (_visible is { } pagina)
            pagina.AbrirCamara();
        else
            _camaraPendiente = true;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = this;
        try
        {
            await _recordatorios.AlAparecerAsync();   // ACT-19: lee la configuración guardada (una vez)
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudieron leer los recordatorios: {ex}");
        }
        if (_camaraPendiente)
        {
            _camaraPendiente = false;
            AbrirCamara();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (ReferenceEquals(_visible, this))
            _visible = null;
    }

    private async void AbrirCamara()
    {
        try
        {
            await Task.Delay(250);   // que la pestaña termine de mostrarse
            var vm = (RegistrarViewModel)BindingContext;
            if (vm.TomarFotoAguaComando.CanExecute(null))
                vm.TomarFotoAguaComando.Execute(null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"No se pudo abrir la cámara: {ex}");
        }
    }
}
