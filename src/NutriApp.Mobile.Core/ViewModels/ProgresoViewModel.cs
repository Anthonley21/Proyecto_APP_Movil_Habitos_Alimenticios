using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using NutriApp.Mobile.Core.Agua;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una barra de progreso con su texto ("Proteína · 40 de 70 g").</summary>
/// <param name="Progreso">0 a 1 para la barra (se corta en 1)</param>
/// <param name="Pasado">true si se pasó de la meta (la barra cambia de color)</param>
public sealed record BarraProgreso(string Titulo, string Valor, double Progreso, bool Pasado = false);

/// <summary>
/// ACT-16 · Pestaña Progreso (pantalla 12 del prototipo): energía del día frente a la meta, macronutrientes, sodio y
/// azúcares, cada comida, el agua, los últimos 7 días y el peso con su historial (el peso se registra en Registrar → Peso).
/// El plan pedía también «gasto frente al presupuesto»: se quitó con el presupuesto en dinero (no hay precios).
/// </summary>
public sealed class ProgresoViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly INavegacion? _navegacion;

    private bool _hayDatos, _sinPerfil;
    private string _consumidas = "", _objetivo = "", _porcentaje = "", _estado = "", _agua = "", _cumplimiento = "", _promedio = "";
    private string _pesoActual = "", _sodio = "", _azucares = "";
    private double _progresoKcal, _progresoAgua;
    private bool _pasado;

    public ProgresoViewModel(ClienteNutriApp api, INavegacion? navegacion = null)
    {
        _api = api;
        _navegacion = navegacion;
        // ACT-19.1: antes decía «Para anotar tu peso de hoy: Registrar → Peso»; ahora es un botón que lleva ahí
        AnotarPesoComando = new ComandoAsync(() => _navegacion is null ? Task.CompletedTask
            : _navegacion.IrAAsync(Rutas.RegistrarPeso, new Dictionary<string, object> { [Rutas.ParamModo] = RegistrarViewModel.ModoPeso }),
            alFallar: MostrarFalla);
        ReintentarComando = new ComandoAsync(CargarAsync, alFallar: MostrarFalla);
    }

    public bool HayDatos { get => _hayDatos; private set => SetProperty(ref _hayDatos, value); }
    public bool SinPerfil { get => _sinPerfil; private set => SetProperty(ref _sinPerfil, value); }

    // Hoy
    /// <summary>"1.050"</summary>
    public string KcalConsumidas { get => _consumidas; private set => SetProperty(ref _consumidas, value); }
    /// <summary>"de 1.410 kcal"</summary>
    public string KcalObjetivo { get => _objetivo; private set => SetProperty(ref _objetivo, value); }
    /// <summary>"74 %"</summary>
    public string Porcentaje { get => _porcentaje; private set => SetProperty(ref _porcentaje, value); }
    public double ProgresoKcal { get => _progresoKcal; private set => SetProperty(ref _progresoKcal, value); }
    public bool Pasado { get => _pasado; private set => SetProperty(ref _pasado, value); }
    /// <summary>"Te faltan 360 kcal", "¡Vas dentro de tu meta!"…</summary>
    public string Estado { get => _estado; private set => SetProperty(ref _estado, value); }
    public ObservableCollection<BarraProgreso> Macros { get; } = [];
    public ObservableCollection<BarraProgreso> Comidas { get; } = [];
    public string Sodio { get => _sodio; private set => SetProperty(ref _sodio, value); }
    public string Azucares { get => _azucares; private set => SetProperty(ref _azucares, value); }
    public ObservableCollection<string> Avisos { get; } = [];
    public bool HayAvisos => Avisos.Count > 0;

    // Agua
    /// <summary>"750 de 2.000 ml"</summary>
    public string Agua { get => _agua; private set => SetProperty(ref _agua, value); }
    public double ProgresoAgua { get => _progresoAgua; private set => SetProperty(ref _progresoAgua, value); }

    // Semana
    public ObservableCollection<BarraProgreso> Semana { get; } = [];
    /// <summary>"3 de 5 días dentro de tu meta (60 %)"</summary>
    public string Cumplimiento { get => _cumplimiento; private set => SetProperty(ref _cumplimiento, value); }
    /// <summary>"Promedio: 1.395 kcal al día"</summary>
    public string Promedio { get => _promedio; private set => SetProperty(ref _promedio, value); }

    // Peso
    /// <summary>"69,4 kg"</summary>
    public string PesoActual { get => _pesoActual; private set => SetProperty(ref _pesoActual, value); }
    public ObservableCollection<string> Pesos { get; } = [];

    public ICommand AnotarPesoComando { get; }
    public ICommand ReintentarComando { get; }

    public override Task AlAparecerAsync() => CargarAsync();

    public async Task CargarAsync()
    {
        Cargando = true;
        MensajeError = "";
        try
        {
            var dia = await _api.ObtenerProgresoDiaAsync();
            if (dia.Estado == 401)
                return;
            if (dia.Estado == 404)
            {
                SinPerfil = true;
                HayDatos = false;
                return;
            }
            if (!dia.Exito)
            {
                MensajeError = dia.Mensaje;
                return;
            }
            MostrarDia(dia.Datos!);

            var semana = await _api.ObtenerProgresoSemanaAsync();
            if (semana.Exito) MostrarSemana(semana.Datos!);
            var agua = await _api.ObtenerAguaAsync();
            if (agua.Exito) MostrarAgua(agua.Datos!);
            if (PesoActual.Length == 0)
            {
                // sin pesos en la semana: el del perfil (el último registrado)
                var perfil = await _api.ObtenerPerfilAsync();
                if (perfil.Exito) PesoActual = Kg(perfil.Datos!.PesoKg);
            }

            SinPerfil = false;
            HayDatos = true;
        }
        finally
        {
            Cargando = false;
        }
    }

    public static string TextoEstado(string estado, double restantes) => estado switch
    {
        "sin_registros" => "Aún no registras comidas hoy.",
        "por_debajo" => $"Te faltan {TextosMenu.Kcal(restantes)} para tu meta.",
        "dentro" => "¡Vas dentro de tu meta de hoy!",
        "por_encima" => $"Pasaste tu meta por {TextosMenu.Kcal(-restantes)}.",
        _ => "",
    };

    public void MostrarDia(ProgresoDiaRespuesta p)
    {
        KcalConsumidas = TextosMenu.Entero(p.KcalConsumidas).ToString("#,0", TextosMenu.Ec);
        KcalObjetivo = "de " + TextosMenu.Kcal(p.KcalObjetivo);
        Porcentaje = TextosMenu.Entero(p.Porcentaje).ToString("0", TextosMenu.Ec) + " %";
        ProgresoKcal = Math.Clamp(p.Porcentaje / 100, 0, 1);
        Pasado = p.Estado == "por_encima";
        Estado = TextoEstado(p.Estado, p.KcalRestantes);

        Macros.Clear();
        Macros.Add(Barra("Proteína", p.MacrosConsumidos.ProteinaG, p.MacrosObjetivo.ProteinaG, "g"));
        Macros.Add(Barra("Carbohidratos", p.MacrosConsumidos.CarbohidratosG, p.MacrosObjetivo.CarbohidratosG, "g"));
        Macros.Add(Barra("Grasa", p.MacrosConsumidos.GrasaG, p.MacrosObjetivo.GrasaG, "g"));

        Comidas.Clear();
        foreach (var c in p.Comidas)
            Comidas.Add(new BarraProgreso(TextosMenu.Titulo(c.Comida),
                $"{Num(c.KcalConsumidas)} de {TextosMenu.Kcal(c.MetaKcal)}",
                c.MetaKcal <= 0 ? 0 : Math.Clamp(c.KcalConsumidas / c.MetaKcal, 0, 1), c.Estado == "por_encima"));

        // ACT-19.1: textos más cortos (sin «referencia de azúcares libres»)
        Sodio = $"Sodio: {Num(p.SodioMg)} mg · máximo al día {Num(p.SodioMaxMg)} mg" + (p.SodioCompleto ? "" : " (falta el dato de algún alimento)");
        Azucares = $"Azúcares: {Num(p.AzucaresG)} g · azúcar añadido recomendado: menos de {Num(p.AzucaresLibresMaxG)} g";

        Avisos.Clear();
        foreach (var a in p.AvisosSalud) Avisos.Add(a.Texto);
        OnPropertyChanged(nameof(HayAvisos));
    }

    public void MostrarSemana(ProgresoPeriodoRespuesta s)
    {
        Semana.Clear();
        foreach (var d in s.Dias)
        {
            var nombre = TextosMenu.Titulo(d.Fecha.ToString("ddd d", TextosMenu.Ec).Replace(".", ""));
            Semana.Add(new BarraProgreso(nombre, d.KcalConsumidas <= 0 ? "—" : TextosMenu.Kcal(d.KcalConsumidas),
                Math.Clamp(d.Porcentaje / 100, 0, 1), d.Estado == "por_encima"));
        }
        Cumplimiento = s.DiasConRegistros == 0
            ? "Aún no hay días con registros esta semana."
            : $"{s.DiasDentroMeta} de {s.DiasConRegistros} días dentro de tu meta ({TextosMenu.Entero(s.PorcentajeCumplimiento ?? 0):0} %)";
        Promedio = s.PromedioKcal is double p ? $"Promedio: {TextosMenu.Kcal(p)} al día" : "";

        Pesos.Clear();
        foreach (var x in s.Pesos.OrderByDescending(x => x.Fecha).Take(4))   // ACT-19.2: solo los últimos
            Pesos.Add($"{x.Fecha.ToString("d 'de' MMMM", TextosMenu.Ec)}: {Kg(x.PesoKg)}");
        if (s.Pesos.Count > 0)
            PesoActual = Kg(s.Pesos.MaxBy(x => x.Fecha)!.PesoKg);
    }

    public void MostrarAgua(AguaDiaRespuesta a)
    {
        // ACT-18: en vasos verificados, sin ml
        Agua = $"{VerificacionAgua.Vasos(a.ConsumidoMl)} de {VerificacionAgua.TextoVasos(VerificacionAgua.MetaVasos(a.Meta.Ml))}";
        ProgresoAgua = a.Meta.Ml <= 0 ? 0 : Math.Clamp((double)a.ConsumidoMl / a.Meta.Ml, 0, 1);
    }

    private static BarraProgreso Barra(string titulo, double valor, double meta, string unidad) =>
        new(titulo, $"{Num(valor)} de {Num(meta)} {unidad}", meta <= 0 ? 0 : Math.Clamp(valor / meta, 0, 1), valor > meta * 1.1);

    private static string Num(double x) => TextosMenu.Entero(x).ToString("#,0", TextosMenu.Ec);

    private static string Kg(decimal kg) => kg.ToString("0.0", TextosMenu.Ec) + " kg";
}
