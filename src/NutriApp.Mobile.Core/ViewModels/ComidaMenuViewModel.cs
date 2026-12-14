using System.Collections.ObjectModel;
using System.Windows.Input;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// ACT-15 · Una tarjeta de alternativa: qué comer, cuánto y cuánta energía. «¿Por qué?» muestra la explicación del
/// motor y «Elegir» la registra en la comida.
/// </summary>
public sealed class OpcionMenuItem : ObservableObject
{
    private bool _mostrarPorque, _esElegida;
    private readonly string _comida;

    public OpcionMenuItem(OpcionMenuRespuesta o, string comida, bool esElegida, Func<OpcionMenuItem, Task> elegir,
        Action<Exception> alFallar)
    {
        Datos = o;
        _comida = comida;
        Nombre = o.Nombre;
        Porcion = TextosMenu.Detalle(o);
        Kcal = TextosMenu.Kcal(o.Kcal);
        Ajuste = TextosMenu.Ajuste(o.PorcentajeMeta, comida);
        Macros = TextosMenu.Macros(o.ProteinaG, o.CarbohidratosG, o.GrasaG);
        Grupo = o.NombreGrupo;
        Icono = TextosMenu.Icono(o.Imagen);
        FotoUrl = o.Imagen.Url;
        CreditoFoto = o.Imagen.Url is not null && !string.IsNullOrWhiteSpace(o.Imagen.Fuente) ? "Foto: " + o.Imagen.Fuente : "";
        Partes = o.Componentes is { Count: > 0 } c
            ? string.Join("\n", c.Select(x => $"• {x.Nombre}: {TextosMenu.Porcion(x.Cantidad, x.Gramos)}"))
            : "";
        Rotacion = o.ElegidaHaceDias is int d ? TextosMenu.HaceDias(d) : "";
        Resumen = o.Explicacion.Resumen;
        Puntos = o.Explicacion.Puntos;
        _esElegida = esElegida;

        PorqueComando = new Comando(() => MostrarPorque = !MostrarPorque);
        ElegirComando = new ComandoAsync(() => elegir(this), () => !EsElegida, alFallar);
    }

    public OpcionMenuRespuesta Datos { get; }
    public string Nombre { get; }
    public string Porcion { get; }
    public string Kcal { get; }
    public string Ajuste { get; }
    public string Macros { get; }
    public string Grupo { get; }
    public string Icono { get; }
    public string? FotoUrl { get; }
    public bool TieneFoto => !string.IsNullOrEmpty(FotoUrl);
    public string CreditoFoto { get; }
    public bool HayCredito => CreditoFoto.Length > 0;
    /// <summary>Solo en combinaciones, una parte por línea: "• Avena: 1/2 taza (40 g)"</summary>
    public string Partes { get; }
    public bool EsCombinacion => Partes.Length > 0;
    /// <summary>ACT-15 · "La elegiste hace 3 días" ("" si no la eligió en la última semana).</summary>
    public string Rotacion { get; }
    public bool HayRotacion => Rotacion.Length > 0;
    public string Resumen { get; }
    public IReadOnlyList<string> Puntos { get; }

    public bool MostrarPorque
    {
        get => _mostrarPorque;
        set { if (SetProperty(ref _mostrarPorque, value)) OnPropertyChanged(nameof(TextoPorque)); }
    }

    /// <summary>Texto del botón: «¿Por qué?» / «Ocultar».</summary>
    public string TextoPorque => MostrarPorque ? "Ocultar" : "¿Por qué?";

    public bool EsElegida
    {
        get => _esElegida;
        set
        {
            if (!SetProperty(ref _esElegida, value)) return;
            OnPropertyChanged(nameof(TextoElegir));
            OnPropertyChanged(nameof(MensajeElegida));
            ((ComandoAsync)ElegirComando).NotificarCambio();
        }
    }

    public string TextoElegir => EsElegida ? "Elegida" : "Elegir";

    /// <summary>
    /// ACT-19.1 · Confirmación dentro de la misma tarjeta: el botón «Elegir» suele estar abajo de la pantalla y el
    /// aviso de arriba quedaba fuera de la vista.
    /// </summary>
    public string MensajeElegida => EsElegida ? $"✓ Es tu {_comida} de hoy: ya quedó registrada." : "";

    public ICommand PorqueComando { get; }
    public ICommand ElegirComando { get; }
}

/// <summary>
/// ACT-15 · Las alternativas de una comida (ruta "comida?comida=almuerzo"): de 3 a 5 tarjetas con porción, kcal,
/// «¿Por qué?» y «Elegir». Lo elegido en los días anteriores ya viene al final (rotación, lo hace la API).
/// </summary>
public sealed class ComidaMenuViewModel : VistaModeloBase
{
    private readonly ClienteNutriApp _api;
    private readonly INavegacion _navegacion;

    private string _comida = "", _titulo = "", _meta = "", _metaMacros = "", _registrado = "", _aviso = "", _confirmacion = "";
    private string _avisoGeneral = "";

    public ComidaMenuViewModel(ClienteNutriApp api, INavegacion navegacion)
    {
        _api = api;
        _navegacion = navegacion;
        ReintentarComando = new ComandoAsync(CargarAsync, alFallar: MostrarFalla);
        VolverComando = new ComandoAsync(() => _navegacion.IrAAsync(Rutas.Atras), alFallar: MostrarFalla);
    }

    /// <summary>"desayuno", "almuerzo", "merienda" o "cena".</summary>
    public string Comida
    {
        get => _comida;
        private set { if (SetProperty(ref _comida, value)) OnPropertiesChanged(nameof(Encabezado), nameof(Instruccion)); }
    }
    public string Titulo { get => _titulo; private set => SetProperty(ref _titulo, value); }
    /// <summary>"Meta 494 kcal"</summary>
    public string Meta { get => _meta; private set => SetProperty(ref _meta, value); }
    public string MetaMacros { get => _metaMacros; private set => SetProperty(ref _metaMacros, value); }
    /// <summary>"Ya registraste 485 kcal en tu almuerzo." ("" si nada)</summary>
    public string Registrado { get => _registrado; private set { if (SetProperty(ref _registrado, value)) OnPropertyChanged(nameof(HayRegistrado)); } }
    public bool HayRegistrado => Registrado.Length > 0;
    /// <summary>Aviso del motor (pocas opciones, se repite grupo o algo elegido hace poco).</summary>
    public string Aviso { get => _aviso; private set { if (SetProperty(ref _aviso, value)) OnPropertyChanged(nameof(HayAviso)); } }
    public bool HayAviso => Aviso.Length > 0;
    /// <summary>Mensaje tras elegir: "Listo: … quedó registrado en tu almuerzo."</summary>
    public string Confirmacion { get => _confirmacion; private set { if (SetProperty(ref _confirmacion, value)) OnPropertyChanged(nameof(HayConfirmacion)); } }
    public bool HayConfirmacion => Confirmacion.Length > 0;
    public string AvisoGeneral { get => _avisoGeneral; private set => SetProperty(ref _avisoGeneral, value); }

    /// <summary>ACT-19.1 · Encabezado: "Elige tu almuerzo".</summary>
    public string Encabezado => Comida.Length == 0 ? "" : "Elige tu " + Comida;

    /// <summary>ACT-19.1 · Qué hacer en esta pantalla, en una línea.</summary>
    public string Instruccion => Comida.Length == 0 ? ""
        : $"Toca «Elegir» en lo que vas a comer y se registra en tu {Comida}. «¿Por qué?» te dice por qué te lo recomendamos.";

    public ObservableCollection<OpcionMenuItem> Opciones { get; } = [];

    public ICommand ReintentarComando { get; }
    public ICommand VolverComando { get; }

    public override void AplicarParametros(IDictionary<string, object> parametros)
    {
        var c = Texto(parametros, Rutas.ParamComida).Trim().ToLowerInvariant();
        if (c.Length > 0)
        {
            Comida = c;
            Titulo = TextosMenu.Titulo(c);
        }
    }

    public override Task AlAparecerAsync() => CargarAsync();

    public async Task CargarAsync()
    {
        if (Comida.Length == 0)
            return;
        Cargando = true;
        MensajeError = "";
        try
        {
            var r = await _api.ObtenerMenuAsync();
            if (r.Estado == 401)
                return;
            if (!r.Exito)
            {
                MensajeError = r.Mensaje;
                return;
            }
            var comida = r.Datos!.Comidas.FirstOrDefault(x => x.Comida == Comida);
            if (comida is null)
            {
                MensajeError = "No encontramos esa comida en tu menú.";
                return;
            }
            AvisoGeneral = r.Datos.AvisoGeneral;
            Mostrar(comida);
        }
        finally
        {
            Cargando = false;
        }
    }

    public void Mostrar(MenuComidaRespuesta c)
    {
        Titulo = TextosMenu.Titulo(c.Comida);
        Meta = "Meta " + TextosMenu.Kcal(c.MetaKcal);
        MetaMacros = "Tu " + c.Comida + " pide " + TextosMenu.Macros(c.MetaMacros.ProteinaG, c.MetaMacros.CarbohidratosG, c.MetaMacros.GrasaG).ToLower(TextosMenu.Ec);
        Registrado = c.KcalRegistradas > 0 ? $"Ya registraste {TextosMenu.Kcal(c.KcalRegistradas)} en tu {c.Comida}." : "";
        Aviso = c.Aviso ?? "";

        Opciones.Clear();
        foreach (var o in c.Alternativas)
        {
            bool elegida = c.Elegida is { } e && e.Tipo == o.Tipo && e.Id == o.Id;
            Opciones.Add(new OpcionMenuItem(o, c.Comida, elegida, ElegirAsync, MostrarFalla));
        }
    }

    /// <summary>Botón «Elegir»: la registra en la comida (si ya había otra elegida hoy, la reemplaza).</summary>
    public async Task ElegirAsync(OpcionMenuItem o)
    {
        Cargando = true;
        MensajeError = "";
        Confirmacion = "";
        try
        {
            var r = await _api.ElegirAsync(new ElegirSolicitud(null, Comida, o.Datos.Tipo, o.Datos.Id));
            if (r.Estado == 401)
                return;
            if (!r.Exito)
            {
                MensajeError = r.Mensaje;
                if (r.Estado == 409)
                    await RecargarSinIndicadorAsync();   // el menú cambió (por ejemplo, editó su perfil)
                return;
            }
            foreach (var x in Opciones)
                x.EsElegida = ReferenceEquals(x, o);
            Confirmacion = $"Listo: {o.Nombre} quedó registrado en tu {Comida}.";
            await RecargarSinIndicadorAsync();
            // ACT-20: vuelve a Hoy, que muestra arriba lo que quedó registrado
            await _navegacion.IrAAsync(Rutas.Atras, new Dictionary<string, object> { [Rutas.ParamElegida] = Confirmacion });
        }
        finally
        {
            Cargando = false;
        }
    }

    private async Task RecargarSinIndicadorAsync()
    {
        var r = await _api.ObtenerMenuAsync();
        var comida = r.Exito ? r.Datos!.Comidas.FirstOrDefault(x => x.Comida == Comida) : null;
        if (comida is null)
            return;
        // Se conserva lo abierto en «¿Por qué?»
        var abiertas = Opciones.Where(x => x.MostrarPorque).Select(x => (x.Datos.Tipo, x.Datos.Id)).ToHashSet();
        Mostrar(comida);
        foreach (var x in Opciones)
            x.MostrarPorque = abiertas.Contains((x.Datos.Tipo, x.Datos.Id));
    }
}
