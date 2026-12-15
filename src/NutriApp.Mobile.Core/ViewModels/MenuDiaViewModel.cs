using System.Collections.ObjectModel;
using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una tarjeta de la pantalla Hoy: la comida con lo elegido o, si aún no elige, la primera sugerencia.</summary>
public sealed record TarjetaComida(
    string Comida, string Titulo, string Meta, string Plato, string Detalle, string Kcal, string Ajuste,
    bool Elegida, string Estado, string Icono, string? FotoUrl)
{
    public bool TieneFoto => !string.IsNullOrEmpty(FotoUrl);
    public bool Pendiente => !Elegida;
    /// <summary>
    /// ACT-19.1 · Etiqueta arriba a la derecha: deja claro si el plato ya es lo que vas a comer o solo la primera
    /// sugerencia (antes podía parecer que ya estaba elegido).
    /// </summary>
    public string Insignia => Elegida ? "✓ Elegida" : Estado == "Sin opciones" ? "" : "Sugerencia";
    public bool HayInsignia => Insignia.Length > 0;
    /// <summary>Última línea de la tarjeta, como un enlace: "Ver las 5 opciones ›" o "Cambiar mi elección ›".</summary>
    public string Pie => Elegida ? "Cambiar mi elección ›"
                       : Estado == "Sin opciones" ? "Sin opciones por ahora"
                       : Estado == "1 opción" ? "Ver la opción ›"
                       : $"Ver las {Estado} ›";
    /// <summary>Lo que lee el lector de pantalla al tocar la tarjeta.</summary>
    public string Descripcion => $"{Titulo}: {Plato}, {Kcal}. {Estado}. Ver opciones";
}

/// <summary>
/// ACT-15 · Pantalla 9 del prototipo · Hoy. Primera pestaña con sesión iniciada: cuánto lleva del día, las 4 comidas
/// del menú (GET /api/recomendaciones/menu) y, al tocar una, sus alternativas (<see cref="ComidaMenuViewModel"/>).
/// Si la persona todavía no tiene perfil, la lleva una vez al formulario.
/// </summary>
public sealed class MenuDiaViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;
    private readonly Func<DateOnly> _hoy;
    private readonly GuiaViewModel? _guia;
    private readonly Avisos.CentroAvisos? _avisos;
    private bool _yaEnvioAlFormulario;
    private bool _conservarConfirmacion;
    private string _confirmacion = "";

    private bool _hayMenu, _sinPerfil;
    private string _fecha = "", _consumido = "", _meta = "", _restricciones = "", _avisoGeneral = "", _restante = "";
    private double _progreso;

    public MenuDiaViewModel(ClienteNutriApp api, INavegacion navegacion, Func<DateOnly>? hoy = null, GuiaViewModel? guia = null,
        Avisos.CentroAvisos? avisos = null)
    {
        _api = api;
        _navegacion = navegacion;
        _hoy = hoy ?? (() => DateOnly.FromDateTime(DateTime.Now));
        _guia = guia;
        _avisos = avisos;
        AbrirComidaComando = new ComandoAsync(p => AbrirAsync(p as TarjetaComida), alFallar: MostrarFalla);
        CompletarPerfilComando = new ComandoAsync(() => _navegacion.IrAAsync(Rutas.Perfil), alFallar: MostrarFalla);
        ReintentarComando = new ComandoAsync(CargarAsync, alFallar: MostrarFalla);
    }

    public bool HayMenu { get => _hayMenu; private set => SetProperty(ref _hayMenu, value); }
    public bool SinPerfil { get => _sinPerfil; private set => SetProperty(ref _sinPerfil, value); }

    /// <summary>"Miércoles 9 de diciembre"</summary>
    public string Fecha { get => _fecha; private set => SetProperty(ref _fecha, value); }
    /// <summary>Lo ya registrado hoy, por ejemplo "520".</summary>
    public string Consumido { get => _consumido; private set => SetProperty(ref _consumido, value); }
    /// <summary>"de 1.410 kcal"</summary>
    public string Meta { get => _meta; private set => SetProperty(ref _meta, value); }
    /// <summary>ACT-19.1 · "Te faltan 925 kcal" o "Ya llegaste a tu meta de hoy".</summary>
    public string Restante { get => _restante; private set => SetProperty(ref _restante, value); }
    /// <summary>0 a 1, para la barra.</summary>
    public double Progreso { get => _progreso; private set => SetProperty(ref _progreso, value); }
    public string Restricciones { get => _restricciones; private set { if (SetProperty(ref _restricciones, value)) OnPropertyChanged(nameof(HayRestricciones)); } }
    public bool HayRestricciones => Restricciones.Length > 0;
    public string AvisoGeneral { get => _avisoGeneral; private set => SetProperty(ref _avisoGeneral, value); }

    /// <summary>
    /// ACT-20 · «Listo: Encebollado quedó registrado en tu almuerzo.» Llega al volver de las opciones después de
    /// «Elegir» y se ve arriba de Hoy hasta la siguiente vez que se abre la pantalla.
    /// </summary>
    public string Confirmacion { get => _confirmacion; private set { if (SetProperty(ref _confirmacion, value)) OnPropertyChanged(nameof(HayConfirmacion)); } }
    public bool HayConfirmacion => Confirmacion.Length > 0;

    public ObservableCollection<TarjetaComida> Comidas { get; } = [];
    public ObservableCollection<string> AvisosSalud { get; } = [];
    public bool HayAvisosSalud => AvisosSalud.Count > 0;

    public ICommand AbrirComidaComando { get; }
    public ICommand CompletarPerfilComando { get; }
    public ICommand ReintentarComando { get; }

    public override Task AlAparecerAsync() => CargarAsync();

    public override void AplicarParametros(IDictionary<string, object> parametros)
    {
        var elegida = Texto(parametros, Rutas.ParamElegida);
        if (elegida.Length == 0)
            return;
        Confirmacion = elegida;
        _conservarConfirmacion = true;
    }

    public async Task CargarAsync()
    {
        Cargando = true;
        MensajeError = "";
        if (_conservarConfirmacion)
            _conservarConfirmacion = false;   // se ve en esta carga; en la siguiente ya no
        else
            Confirmacion = "";
        try
        {
            Fecha = TextosMenu.Fecha(_hoy());
            var r = await _api.ObtenerMenuAsync();
            if (r.Estado == 401)
                return;   // la app ya volvió al inicio de sesión
            if (r.Estado == 404)
            {
                HayMenu = false;
                SinPerfil = true;
                if (!_yaEnvioAlFormulario)
                {
                    _yaEnvioAlFormulario = true;   // solo una vez: si vuelve atrás, ve el botón «Completar mi perfil»
                    await _navegacion.IrAAsync(Rutas.Perfil);
                }
                return;
            }
            if (!r.Exito)
            {
                MensajeError = r.Mensaje;
                return;
            }
            Mostrar(r.Datos!);
            SinPerfil = false;
            HayMenu = true;
            if (_guia is not null)
                await _guia.IniciarSiCorrespondeAsync();   // ACT-20: la primera vez, la guía
            if (_avisos is not null)
                await _avisos.RevisarAsync();              // ACT-23: avisos del equipo (nunca encima de la guía)
        }
        finally
        {
            Cargando = false;
        }
    }

    /// <summary>Convierte el menú en textos y tarjetas.</summary>
    public void Mostrar(MenuRespuesta m)
    {
        Fecha = TextosMenu.Fecha(m.Fecha);
        var consumido = m.Comidas.Sum(c => c.KcalRegistradas);
        Consumido = TextosMenu.Entero(consumido).ToString("#,0", TextosMenu.Ec);
        Meta = "de " + TextosMenu.Kcal(m.KcalDia);
        Progreso = m.KcalDia <= 0 ? 0 : Math.Clamp(consumido / m.KcalDia, 0, 1);
        var faltan = TextosMenu.Entero(m.KcalDia) - TextosMenu.Entero(consumido);
        Restante = consumido <= 0 ? "Elige qué comer en cada comida."
                 : faltan > 0 ? $"Te faltan {TextosMenu.Kcal(faltan)}."
                 : "¡Llegaste a tu meta de hoy!";
        Restricciones = TextosMenu.Restricciones(m.Restricciones);
        AvisoGeneral = m.AvisoGeneral;

        AvisosSalud.Clear();
        foreach (var a in m.AvisosSalud)
            AvisosSalud.Add(a.Texto);
        OnPropertyChanged(nameof(HayAvisosSalud));

        Comidas.Clear();
        foreach (var c in m.Comidas)
            Comidas.Add(Tarjeta(c));
    }

    public static TarjetaComida Tarjeta(MenuComidaRespuesta c)
    {
        var titulo = TextosMenu.Titulo(c.Comida);
        var meta = "Meta " + TextosMenu.Kcal(c.MetaKcal);
        var opciones = c.Alternativas.Count == 1 ? "1 opción" : $"{c.Alternativas.Count} opciones";

        // Ya eligió: se muestra lo elegido (con los datos de su tarjeta si sigue en el menú)
        if (c.Elegida is { } e)
        {
            var misma = c.Alternativas.FirstOrDefault(a => a.Tipo == e.Tipo && a.Id == e.Id);
            return new TarjetaComida(c.Comida, titulo, meta, e.Nombre,
                misma is null ? "Registrada en tu día" : TextosMenu.Detalle(misma),
                TextosMenu.Kcal(e.Kcal),
                TextosMenu.Ajuste(c.MetaKcal <= 0 ? 0 : e.Kcal / c.MetaKcal * 100, c.Comida),
                Elegida: true, Estado: "Elegida", TextosMenu.Icono(misma?.Imagen), misma?.Imagen.Url);
        }

        var primera = c.Alternativas.FirstOrDefault();
        if (primera is null)
            return new TarjetaComida(c.Comida, titulo, meta, "Sin opciones por ahora", c.Aviso ?? "", "", "",
                Elegida: false, Estado: "Sin opciones", TextosMenu.Icono(null), null);

        return new TarjetaComida(c.Comida, titulo, meta, primera.Nombre,
            TextosMenu.Detalle(primera), TextosMenu.Kcal(primera.Kcal),
            TextosMenu.Ajuste(primera.PorcentajeMeta, c.Comida),
            Elegida: false, Estado: opciones, TextosMenu.Icono(primera.Imagen), primera.Imagen.Url);
    }

    private Task AbrirAsync(TarjetaComida? t) => t is null
        ? Task.CompletedTask
        : _navegacion.IrAAsync(Rutas.Comida, new Dictionary<string, object> { [Rutas.ParamComida] = t.Comida });
}
