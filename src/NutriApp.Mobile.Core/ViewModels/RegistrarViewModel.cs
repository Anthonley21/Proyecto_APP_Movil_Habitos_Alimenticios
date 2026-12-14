using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using NutriApp.Mobile.Core.Agua;
using NutriApp.Mobile.Core.Api;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Un botón de opción (comida del día o número de porciones) que se marca al tocarlo.</summary>
public sealed class Chip(string clave, string texto, double valor = 0) : ObservableObject
{
    private bool _elegido;
    public string Clave { get; } = clave;
    public string Texto { get; } = texto;
    public double Valor { get; } = valor;
    public bool Elegido { get => _elegido; set => SetProperty(ref _elegido, value); }
}

/// <summary>Un resultado del buscador.</summary>
public sealed class ResultadoItem(ResultadoBusquedaRespuesta r)
{
    public ResultadoBusquedaRespuesta Datos { get; } = r;
    public string Nombre => Datos.Nombre;
    /// <summary>"1 taza (240 g) · 150 kcal"</summary>
    public string Detalle => $"{Porcion} · {TextosMenu.Kcal(Datos.KcalPorcion)}";
    public string Porcion => TextosMenu.Porcion(Datos.Porcion, Datos.PorcionGramos).Replace(" g)", " " + Datos.Unidad + ")");
    public string Icono => TextosMenu.Icono(Datos.Imagen);
    public string? FotoUrl => Datos.Imagen.Url;
    public bool TieneFoto => !string.IsNullOrEmpty(FotoUrl);
    /// <summary>Lo que no cumple de tu perfil ("Contiene lácteos…"); "" si nada.</summary>
    public string Advertencia => string.Join(" ", Datos.Advertencias.Select(a => a.Texto));
    public bool HayAdvertencia => Advertencia.Length > 0;
}

/// <summary>
/// ACT-22 · Un vaso de la pestaña Agua. Se dibuja vacío o lleno; los que pasan de la meta salen como «extra».
/// </summary>
public sealed record VasoAgua(int Numero, bool Lleno, bool Extra)
{
    public bool Vacio => !Lleno;

    /// <summary>Los vasos de la meta (llenos los ya tomados) y, si pasó la meta, los extra (hasta 6 más).</summary>
    public static IReadOnlyList<VasoAgua> Armar(int llenos, int meta)
    {
        llenos = Math.Max(0, llenos);
        meta = Math.Max(0, meta);
        var total = Math.Max(meta, Math.Min(llenos, meta + MaxExtra));
        return Enumerable.Range(1, total).Select(n => new VasoAgua(n, n <= llenos, n > meta)).ToList();
    }

    /// <summary>Vasos extra que se dibujan como máximo (para no llenar la pantalla).</summary>
    public const int MaxExtra = 6;

    /// <summary>"Te faltan 5 vasos.", "¡Cumpliste tu meta de hoy! 💧"…</summary>
    public static string Estado(int llenos, int meta) =>
        meta <= 0 ? (llenos == 0 ? "Toma tu primer vaso y regístralo con una foto." : "")
        : llenos == 0 ? "Toma tu primer vaso y regístralo con una foto."
        : llenos < meta ? (meta - llenos == 1 ? "Te falta 1 vaso." : $"Te faltan {meta - llenos} vasos.")
        : llenos == meta ? "¡Cumpliste tu meta de hoy! 💧"
        : $"¡Meta cumplida! Llevas {VerificacionAgua.TextoVasos(llenos - meta)} más.";
}

/// <summary>Un registro del día (comida o agua) con su botón de borrar.</summary>
public sealed record RegistroItem(int Id, string Titulo, string Detalle, string Valor, ICommand BorrarComando);

/// <summary>
/// ACT-16 · Pestaña Registrar (pantalla 11 del prototipo). Dos partes:
///  • Comida: elige la comida del día, busca el alimento o plato (GET /api/alimentos), elige cuántas porciones y lo
///    registra (POST /api/registros). Abajo, lo registrado hoy, con borrar.
///  • Agua (ACT-18): toma una foto del vaso, taza o botella. Un modelo ya entrenado que corre en el teléfono (ML Kit)
///    verifica que hay un envase y se registra la cantidad estándar de un vaso (250 ml, ver <see cref="VerificacionAgua"/>).
///    No se escribe ni se muestra cuánta agua: solo que se verificó que la tomó, y cuántos vasos lleva de su meta.
///  • Peso: el peso de hoy (POST /api/peso). Uno por día; con él se calibra la meta (ACT-12 - 08.1). El historial se ve
///    en Progreso.
/// </summary>
public sealed class RegistrarViewModel : VistaModeloBase
{
    public const int MinLetras = 2;
    public static readonly TimeSpan PausaBusqueda = TimeSpan.FromMilliseconds(400);

    private readonly ClienteNutriApp _api;
    private readonly Func<DateTime> _ahora;
    private CancellationTokenSource? _busqueda;

    public const string ModoComida = "comida", ModoAgua = "agua", ModoPeso = "peso";

    private string _modo = ModoComida;
    private bool _sinPerfil;
    private string _pesoTexto = "", _pesoActual = "", _mensajePeso = "", _errorPeso = "";
    private string _texto = "", _mensajeBusqueda = "", _confirmacion = "", _kcalHoy = "", _kcalASumar = "";
    private string _aguaConsumida = "", _aguaMeta = "", _aguaExplicacion = "", _errorAgua = "";
    private double _progresoAgua;
    private int _vasosLlenos, _vasosMeta;
    private string _estadoVasos = "";
    private bool _verificando;
    private readonly IReconocedorEnvase? _reconocedor;
    private readonly ICamaraAgua? _camara;
    private readonly IHuellaFoto _huellas;
    private ResultadoItem? _seleccionado;

    public RegistrarViewModel(ClienteNutriApp api, Func<DateTime>? ahora = null,
        IReconocedorEnvase? reconocedor = null, ICamaraAgua? camara = null, IHuellaFoto? huellas = null)
    {
        _api = api;
        _huellas = huellas ?? new HuellaBasica();
        _reconocedor = reconocedor;
        _camara = camara;
        _ahora = ahora ?? (() => DateTime.Now);

        foreach (var (c, t) in new[] { ("desayuno", "Desayuno"), ("almuerzo", "Almuerzo"), ("merienda", "Merienda"), ("cena", "Cena") })
            Comidas.Add(new Chip(c, t));
        foreach (var (v, t) in new[] { (0.5, "½"), (1.0, "1"), (1.5, "1½"), (2.0, "2"), (3.0, "3") })
            Porciones.Add(new Chip(v.ToString(CultureInfo.InvariantCulture), t, v));
        ElegirChip(Comidas, Comidas.Single(c => c.Clave == ComidaSegunHora(_ahora())));
        ElegirChip(Porciones, Porciones.Single(p => p.Valor == 1));

        VerComidaComando = new Comando(() => Modo = ModoComida);
        VerAguaComando = new Comando(() => Modo = ModoAgua);
        VerPesoComando = new Comando(() => Modo = ModoPeso);
        RegistrarPesoComando = new ComandoAsync(RegistrarPesoAsync, alFallar: MostrarFalla);
        ElegirComidaComando = new Comando(p => { if (p is Chip c) { ElegirChip(Comidas, c); _ = BuscarAsync(); } });
        ElegirPorcionComando = new Comando(p => { if (p is Chip c) { ElegirChip(Porciones, c); ActualizarKcal(); } });
        BuscarComando = new ComandoAsync(BuscarAsync, alFallar: MostrarFalla);
        SeleccionarComando = new Comando(p => Seleccionado = p as ResultadoItem);
        CancelarComando = new Comando(() => Seleccionado = null);
        RegistrarComando = new ComandoAsync(RegistrarAsync, () => Seleccionado is not null, MostrarFalla);
        TomarFotoAguaComando = new ComandoAsync(TomarFotoAguaAsync, () => !Verificando, MostrarFalla);
        ElegirFotoAguaComando = new ComandoAsync(() => VerificarAguaAsync(c => c.ElegirFotoAsync(), desdeGaleria: true), () => !Verificando, MostrarFalla);
        ReintentarComando = new ComandoAsync(CargarAsync, alFallar: MostrarFalla);
    }

    // ---------------------------------------------------------------- estado general

    /// <summary>Qué se está registrando: "comida", "agua" o "peso".</summary>
    public string Modo
    {
        get => _modo;
        set
        {
            if (!SetProperty(ref _modo, value)) return;
            Confirmacion = "";   // ACT-18: el aviso de una pestaña no se queda en otra
            OnPropertyChanged(nameof(EsComida));
            OnPropertyChanged(nameof(EsAgua));
            OnPropertyChanged(nameof(EsPeso));
        }
    }
    /// <summary>ACT-19.1 · "registrar?modo=peso" abre la pestaña en Peso (botón «Anotar mi peso» de Progreso).</summary>
    public override void AplicarParametros(IDictionary<string, object> parametros)
    {
        var modo = Texto(parametros, Rutas.ParamModo).Trim().ToLowerInvariant();
        if (modo is ModoComida or ModoPeso)
            Modo = modo;
    }

    public bool EsComida => Modo == ModoComida;
    public bool EsAgua => Modo == ModoAgua;
    public bool EsPeso => Modo == ModoPeso;
    public bool SinPerfil { get => _sinPerfil; private set => SetProperty(ref _sinPerfil, value); }
    /// <summary>"Listo: Arroz quedó registrado en tu almuerzo (+ 200 kcal)."</summary>
    public string Confirmacion { get => _confirmacion; private set { if (SetProperty(ref _confirmacion, value)) OnPropertyChanged(nameof(HayConfirmacion)); } }
    public bool HayConfirmacion => Confirmacion.Length > 0;

    // ---------------------------------------------------------------- comida

    public ObservableCollection<Chip> Comidas { get; } = [];
    public ObservableCollection<Chip> Porciones { get; } = [];
    public ObservableCollection<ResultadoItem> Resultados { get; } = [];
    public ObservableCollection<RegistroItem> RegistrosHoy { get; } = [];
    public bool HayRegistrosHoy => RegistrosHoy.Count > 0;

    public string ComidaElegida => Comidas.FirstOrDefault(c => c.Elegido)?.Clave ?? "almuerzo";
    public double PorcionesElegidas => Porciones.FirstOrDefault(p => p.Elegido)?.Valor ?? 1;

    /// <summary>Lo que escribe en el buscador. Con 2 letras o más busca solo, tras una pausa corta.</summary>
    public string TextoBusqueda
    {
        get => _texto;
        set
        {
            if (!SetProperty(ref _texto, value ?? "")) return;
            _busqueda?.Cancel();
            if (_texto.Trim().Length >= MinLetras)
            {
                _busqueda = new CancellationTokenSource();
                _ = BuscarConPausaAsync(_busqueda.Token);
            }
            else
            {
                Resultados.Clear();
                MensajeBusqueda = "";
            }
        }
    }

    /// <summary>"Sin resultados para «…»", o vacío.</summary>
    public string MensajeBusqueda { get => _mensajeBusqueda; private set => SetProperty(ref _mensajeBusqueda, value); }

    public ResultadoItem? Seleccionado
    {
        get => _seleccionado;
        set
        {
            if (!SetProperty(ref _seleccionado, value)) return;
            OnPropertyChanged(nameof(HaySeleccionado));
            OnPropertyChanged(nameof(MostrarResultados));
            ElegirChip(Porciones, Porciones.Single(p => p.Valor == 1));
            ActualizarKcal();
            ((ComandoAsync)RegistrarComando).NotificarCambio();
        }
    }
    public bool HaySeleccionado => Seleccionado is not null;
    /// <summary>
    /// ACT-19.1 · Mientras se elige la porción, la lista de resultados se oculta: la tarjeta de la porción queda
    /// arriba y, con la lista debajo, al tocar un resultado de abajo la tarjeta quedaba fuera de la vista.
    /// </summary>
    public bool MostrarResultados => !HaySeleccionado;
    /// <summary>"Se sumarán 225 kcal"</summary>
    public string KcalASumar { get => _kcalASumar; private set => SetProperty(ref _kcalASumar, value); }
    /// <summary>"Hoy llevas 1.050 kcal"</summary>
    public string KcalHoy { get => _kcalHoy; private set => SetProperty(ref _kcalHoy, value); }

    // ---------------------------------------------------------------- agua

    /// <summary>"3 vasos" (verificados hoy)</summary>
    public string AguaConsumida { get => _aguaConsumida; private set => SetProperty(ref _aguaConsumida, value); }
    /// <summary>"de 7 vasos"</summary>
    public string AguaMeta { get => _aguaMeta; private set => SetProperty(ref _aguaMeta, value); }
    public double ProgresoAgua { get => _progresoAgua; private set => SetProperty(ref _progresoAgua, value); }

    /// <summary>ACT-22 · Los vasos dibujados: se llenan uno a uno con cada foto.</summary>
    public ObservableCollection<VasoAgua> Vasos { get; } = [];
    public int VasosLlenos { get => _vasosLlenos; private set => SetProperty(ref _vasosLlenos, value); }
    public int VasosMeta { get => _vasosMeta; private set => SetProperty(ref _vasosMeta, value); }
    /// <summary>"Te faltan 5 vasos." / "¡Cumpliste tu meta de hoy! 💧"</summary>
    public string EstadoVasos { get => _estadoVasos; private set => SetProperty(ref _estadoVasos, value); }
    public bool MetaAguaCumplida => VasosMeta > 0 && VasosLlenos >= VasosMeta;
    /// <summary>Lo que lee el lector de pantalla en lugar de cada dibujo: "3 de 8 vasos de agua. Te faltan 5 vasos."</summary>
    public string DescripcionVasos => $"{VasosLlenos} de {VasosMeta} vasos de agua. {EstadoVasos}";

    /// <summary>De dónde sale la meta (EFSA, actividad o el médico).</summary>
    public string AguaExplicacion { get => _aguaExplicacion; private set => SetProperty(ref _aguaExplicacion, value); }
    public ObservableCollection<string> AvisosAgua { get; } = [];
    public bool HayAvisosAgua => AvisosAgua.Count > 0;
    /// <summary>Con el objetivo «bajar»: el vaso de agua antes de cada comida.</summary>
    public ObservableCollection<string> TomasAntesDeComer { get; } = [];
    public bool HayTomas => TomasAntesDeComer.Count > 0;
    public ObservableCollection<RegistroItem> AguaHoy { get; } = [];
    public bool HayAguaHoy => AguaHoy.Count > 0;
    public string ErrorAgua { get => _errorAgua; private set => SetProperty(ref _errorAgua, value); }

    // ---------------------------------------------------------------- peso

    /// <summary>Lo que escribe en «Peso de hoy (kg)»; acepta coma o punto.</summary>
    public string PesoTexto { get => _pesoTexto; set => SetProperty(ref _pesoTexto, value ?? ""); }
    /// <summary>"69,5 kg" (el que usa el cálculo de tu meta); "" si aún no se sabe.</summary>
    public string PesoActual { get => _pesoActual; private set { if (SetProperty(ref _pesoActual, value)) OnPropertyChanged(nameof(HayPesoActual)); } }
    public bool HayPesoActual => PesoActual.Length > 0;
    public string MensajePeso { get => _mensajePeso; private set { if (SetProperty(ref _mensajePeso, value)) OnPropertyChanged(nameof(HayMensajePeso)); } }
    public bool HayMensajePeso => MensajePeso.Length > 0;
    public string ErrorPeso { get => _errorPeso; private set => SetProperty(ref _errorPeso, value); }

    /// <summary>Mientras se analiza la foto.</summary>
    public bool Verificando
    {
        get => _verificando;
        private set
        {
            if (!SetProperty(ref _verificando, value)) return;
            (TomarFotoAguaComando as ComandoAsync)?.NotificarCambio();
            (ElegirFotoAguaComando as ComandoAsync)?.NotificarCambio();
        }
    }
    /// <summary>En el teléfono hay cámara; si no (Windows), solo se puede elegir una foto.</summary>
    public bool PuedeTomarFoto => _camara?.PuedeTomarFoto ?? false;

    // ---------------------------------------------------------------- comandos

    public ICommand VerComidaComando { get; }
    public ICommand VerAguaComando { get; }
    public ICommand VerPesoComando { get; }
    public ICommand RegistrarPesoComando { get; }
    public ICommand ElegirComidaComando { get; }
    public ICommand ElegirPorcionComando { get; }
    public ICommand BuscarComando { get; }
    public ICommand SeleccionarComando { get; }
    public ICommand CancelarComando { get; }
    public ICommand RegistrarComando { get; }
    public ICommand TomarFotoAguaComando { get; }
    public ICommand ElegirFotoAguaComando { get; }
    public ICommand ReintentarComando { get; }

    public override Task AlAparecerAsync() => CargarAsync();

    /// <summary>Desayuno hasta las 10, almuerzo hasta las 15, merienda hasta las 18 y luego cena.</summary>
    public static string ComidaSegunHora(DateTime t) => t.Hour switch
    {
        < 10 => "desayuno",
        < 15 => "almuerzo",
        < 18 => "merienda",
        _ => "cena",
    };

    public async Task CargarAsync()
    {
        Cargando = true;
        MensajeError = "";
        try
        {
            await CargarRegistrosAsync();
            await CargarAguaAsync();
            await CargarPesoAsync();
        }
        finally
        {
            Cargando = false;
        }
    }

    // ---------------------------------------------------------------- buscador

    private async Task BuscarConPausaAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(PausaBusqueda, ct);
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // siguió escribiendo: cuenta la búsqueda nueva
        }
    }

    public Task BuscarAsync() => BuscarAsync(CancellationToken.None);

    private async Task BuscarAsync(CancellationToken ct)
    {
        var texto = TextoBusqueda.Trim();
        if (texto.Length < MinLetras)
            return;
        var r = await _api.BuscarAsync(texto, ComidaElegida, ct: ct);
        if (ct.IsCancellationRequested || r.Estado == 401)
            return;
        Resultados.Clear();
        if (!r.Exito)
        {
            MensajeBusqueda = r.Mensaje;
            return;
        }
        foreach (var x in r.Datos!.Resultados)
            Resultados.Add(new ResultadoItem(x));
        MensajeBusqueda = Resultados.Count == 0 ? $"No encontramos «{texto}» para {ComidaElegida}. Prueba con otra palabra." : "";
    }

    private void ActualizarKcal() =>
        KcalASumar = Seleccionado is null ? "" : "Se sumarán " + TextosMenu.Kcal(Seleccionado.Datos.KcalPorcion * PorcionesElegidas);

    // ---------------------------------------------------------------- registrar comida

    public async Task RegistrarAsync()
    {
        if (Seleccionado is not { } s)
            return;
        Cargando = true;
        MensajeError = "";
        Confirmacion = "";
        try
        {
            var r = await _api.RegistrarComidaAsync(new RegistroComidaSolicitud(null, ComidaElegida, s.Datos.Tipo, s.Datos.Id,
                null, PorcionesElegidas));
            if (r.Estado == 401)
                return;
            if (!r.Exito)
            {
                MensajeError = r.Errores.Count > 0 ? string.Join(" ", r.Errores.Values) : r.Mensaje;
                return;
            }
            var reg = r.Datos!;
            Confirmacion = $"Listo: {reg.Nombre} quedó registrado en tu {reg.Comida} (+ {TextosMenu.Kcal(reg.Kcal)}).";
            Seleccionado = null;
            TextoBusqueda = "";
            await CargarRegistrosAsync();
        }
        finally
        {
            Cargando = false;
        }
    }

    private async Task CargarRegistrosAsync()
    {
        var r = await _api.ObtenerRegistrosAsync();
        if (r.Estado == 401)
            return;
        if (r.Estado == 404)
        {
            SinPerfil = true;
            return;
        }
        if (!r.Exito)
        {
            MensajeError = r.Mensaje;
            return;
        }
        SinPerfil = false;
        var d = r.Datos!;
        KcalHoy = "Hoy llevas " + TextosMenu.Kcal(d.KcalTotal);
        RegistrosHoy.Clear();
        foreach (var x in d.Registros.OrderBy(x => x.TipoComidaId).ThenBy(x => x.CreadoEn))
        {
            var id = x.Id;
            RegistrosHoy.Add(new RegistroItem(id, $"{TextosMenu.Titulo(x.Comida)} · {x.Nombre}",
                TextosMenu.Porcion(x.Cantidad, x.Gramos), TextosMenu.Kcal(x.Kcal),
                new ComandoAsync(() => BorrarRegistroAsync(id), alFallar: MostrarFalla)));
        }
        OnPropertyChanged(nameof(HayRegistrosHoy));
    }

    public async Task BorrarRegistroAsync(int id)
    {
        var r = await _api.BorrarRegistroAsync(id);
        if (!r.Exito && r.Estado != 401)
        {
            MensajeError = r.Mensaje;
            return;
        }
        Confirmacion = "";
        await CargarRegistrosAsync();
    }

    // ---------------------------------------------------------------- agua

    /// <summary>Las dos opciones siempre están: si el dispositivo no tiene cámara (algunos emuladores), se avisa.</summary>
    private Task TomarFotoAguaAsync()
    {
        if (_camara is not null && !_camara.PuedeTomarFoto)
        {
            ErrorAgua = "Este dispositivo no tiene una cámara disponible. Elige una foto de la galería.";
            Confirmacion = "";
            return Task.CompletedTask;
        }
        return VerificarAguaAsync(c => c.TomarFotoAsync());
    }

    /// <summary>
    /// ACT-18 · Foto → ¿hay un vaso, taza o botella? → se suma un vaso estándar. A la persona solo se le dice que se
    /// verificó que tomó agua, nunca una cantidad.
    /// </summary>
    public async Task VerificarAguaAsync(Func<ICamaraAgua, Task<Stream?>> obtenerFoto, bool desdeGaleria = false)
    {
        ErrorAgua = "";
        Confirmacion = "";
        if (_camara is null || _reconocedor is null || !_reconocedor.Disponible)
        {
            ErrorAgua = "En este dispositivo no se puede verificar el agua con foto. Usa la app en tu celular Android.";
            return;
        }
        var foto = await obtenerFoto(_camara);
        if (foto is null)
            return;   // canceló

        Verificando = true;
        try
        {
            byte[] archivo;
            await using (foto)
            {
                using var copia = new MemoryStream();
                await foto.CopyToAsync(copia);
                archivo = copia.ToArray();
            }

            // ACT-19: la misma foto no cuenta dos veces y una foto vieja de la galería no cuenta
            var huella = await _huellas.CalcularAsync(archivo);
            if (huella.FechaToma is { } tomada && DateOnly.FromDateTime(tomada.LocalDateTime) != DateOnly.FromDateTime(_ahora()))
            {
                ErrorAgua = desdeGaleria
                    ? "Esa foto no es de hoy. Elige una foto que hayas tomado hoy o toma una nueva."
                    : "La fecha de la foto no es la de hoy. Revisa la fecha y hora del celular.";
                return;
            }

            IReadOnlyList<EtiquetaImagen> etiquetas;
            using (var imagen = new MemoryStream(archivo))
                etiquetas = await _reconocedor.EtiquetarAsync(imagen);
            var resultado = VerificacionAgua.Evaluar(etiquetas);
            if (!resultado.Reconocido)
            {
                ErrorAgua = resultado.OtraBebida is { } otra
                    ? $"Parece que en la foto hay {otra}, no agua. Solo se cuenta el agua: toma la foto de tu vaso con agua."
                    : "No pudimos reconocer un vaso, taza o botella en la foto. Toma otra con el envase solo, más cerca y bien iluminado.";
                return;
            }

            var r = await _api.RegistrarAguaVerificadaAsync(VerificacionAgua.MlPorVaso, new HuellaFotoSolicitud(
                huella.Sha256, huella.HashPerceptual, huella.FechaToma, huella.Marca, huella.Modelo,
                huella.AnchoPx, huella.AltoPx, huella.TamanoBytes,
                Math.Round((decimal)resultado.Confianza, 2), VerificacionAgua.ModeloAnalisis));
            if (r.Estado == 401)
                return;
            if (!r.Exito)
            {
                ErrorAgua = r.Errores.Count > 0 ? string.Join(" ", r.Errores.Values) : r.Mensaje;
                return;
            }
            Confirmacion = $"Listo: verificamos que tomaste agua (se reconoció {resultado.Envase}).";
            await CargarAguaAsync();
        }
        finally
        {
            Verificando = false;
        }
    }

    private async Task CargarAguaAsync()
    {
        var r = await _api.ObtenerAguaAsync();
        if (r.Estado is 401 or 404)
            return;
        if (!r.Exito)
        {
            ErrorAgua = r.Mensaje;
            return;
        }
        var a = r.Datos!;
        // ACT-18: en vasos, sin ml (la cantidad es el promedio estándar de un vaso, no lo que midió la persona)
        AguaConsumida = VerificacionAgua.TextoVasos(VerificacionAgua.Vasos(a.ConsumidoMl));
        AguaMeta = "de " + VerificacionAgua.TextoVasos(VerificacionAgua.MetaVasos(a.Meta.Ml));
        ProgresoAgua = a.Meta.Ml <= 0 ? 0 : Math.Clamp((double)a.ConsumidoMl / a.Meta.Ml, 0, 1);
        // ACT-22: los vasos dibujados (primero la meta, para que la página sepa cuál se acaba de llenar)
        var llenos = VerificacionAgua.Vasos(a.ConsumidoMl);
        var meta = VerificacionAgua.MetaVasos(a.Meta.Ml);
        Vasos.Clear();
        foreach (var v in VasoAgua.Armar(llenos, meta))
            Vasos.Add(v);
        EstadoVasos = VasoAgua.Estado(llenos, meta);
        VasosMeta = meta;
        VasosLlenos = llenos;
        OnPropertyChanged(nameof(MetaAguaCumplida));
        OnPropertyChanged(nameof(DescripcionVasos));
        AguaExplicacion = "Cada foto en la que se reconoce tu vaso, taza o botella cuenta como un vaso de agua.";

        AvisosAgua.Clear();
        foreach (var x in a.Avisos) AvisosAgua.Add(VerificacionAgua.SinMl(x.Texto));
        OnPropertyChanged(nameof(HayAvisosAgua));
        TomasAntesDeComer.Clear();
        foreach (var t in a.TomasAntesDeComer) TomasAntesDeComer.Add(VerificacionAgua.SinMl(t.Texto));
        OnPropertyChanged(nameof(HayTomas));

        AguaHoy.Clear();
        foreach (var x in a.Registros.Where(x => x.Estado == "confirmado").OrderByDescending(x => x.FechaHoraConsumo))
        {
            var id = x.Id;
            var hora = x.FechaHoraConsumo.ToLocalTime().ToString("HH:mm", TextosMenu.Ec);
            AguaHoy.Add(new RegistroItem(id, "Agua", hora, x.Origen == "foto" ? "✓ verificada con foto" : "✓ registrada",
                new ComandoAsync(() => BorrarAguaAsync(id), alFallar: MostrarFalla)));
        }
        OnPropertyChanged(nameof(HayAguaHoy));
    }

    public async Task BorrarAguaAsync(int id)
    {
        var r = await _api.BorrarAguaAsync(id);
        if (!r.Exito && r.Estado != 401)
        {
            ErrorAgua = r.Mensaje;
            return;
        }
        Confirmacion = "";
        await CargarAguaAsync();
    }

    // ---------------------------------------------------------------- peso

    private async Task CargarPesoAsync()
    {
        var r = await _api.ObtenerPerfilAsync();
        if (r.Exito)
            PesoActual = Kg(r.Datos!.PesoKg);
    }

    public async Task RegistrarPesoAsync()
    {
        ErrorPeso = "";
        MensajePeso = "";
        Confirmacion = "";
        var texto = PesoTexto.Trim().Replace(',', '.');
        if (!decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var kg) || kg < 25 || kg > 300)
        {
            ErrorPeso = "Escribe tu peso en kg, entre 25 y 300 (por ejemplo 69,5).";
            return;
        }
        var r = await _api.RegistrarPesoAsync(kg);
        if (r.Estado == 401)
            return;
        if (!r.Exito)
        {
            ErrorPeso = r.Errores.Count > 0 ? string.Join(" ", r.Errores.Values) : r.Mensaje;
            return;
        }
        PesoTexto = "";
        PesoActual = Kg(r.Datos!.PesoActualKg);
        Confirmacion = $"Listo: tu peso de hoy ({Kg(kg)}) quedó guardado.";
        MensajePeso = r.Datos.Mensaje ?? "";
    }

    private static string Kg(decimal kg) => kg.ToString("0.0", TextosMenu.Ec) + " kg";

    private static void ElegirChip(IEnumerable<Chip> chips, Chip elegido)
    {
        foreach (var c in chips) c.Elegido = ReferenceEquals(c, elegido);
    }
}
