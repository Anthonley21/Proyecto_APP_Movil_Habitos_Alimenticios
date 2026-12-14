using System.Windows.Input;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;
using NutriApp.Mobile.Core.Sesion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>
/// Un paso de la guía: en qué pestaña se muestra (0 = Hoy … 4 = Perfil), qué dice y qué se ilumina
/// (<see cref="Foco"/>): <see cref="GuiaViewModel.FocoPestana"/> = el ícono de la pestaña abajo; un nombre = ese
/// elemento de la pantalla (x:Name); "Lista>Clase" = dentro del primer elemento de esa lista, el que tiene ese ClassId;
/// "" = nada, solo la tarjeta.
/// </summary>
public sealed record PasoGuia(int Pestana, string Ruta, string Icono, string Titulo, string Texto, string Foco);

/// <summary>
/// ACT-20 · Guía de la primera vez. Recorre las pestañas reales una por una: toda la pantalla se oscurece, se ilumina
/// con un contorno lo que se explica y una tarjeta dice para qué sirve. Se puede saltar en cualquier momento y volver
/// a ver desde Perfil › Ayuda. Mientras está abierta no se puede tocar nada de atrás (ni las pestañas): la guía
/// lleva a cada pantalla, incluidas las opciones del desayuno. Se recuerda por persona (correo) para no mostrarla otra vez.
/// Es una sola instancia para toda la app.
/// </summary>
public sealed class GuiaViewModel : ObservableObject
{
    public const string PrefijoClave = "nutriapp_guia_";
    /// <summary>Se ilumina el ícono de la pestaña del paso, en la barra de abajo.</summary>
    public const string FocoPestana = "pestana";
    private const string Vista = "vista";

    /// <summary>La comida que la guía abre para mostrar las opciones, «¿Por qué?» y «Elegir».</summary>
    public const string ComidaDeEjemplo = "desayuno";

    public static readonly IReadOnlyList<PasoGuia> Pasos =
    [
        new(0, Rutas.PestanaHoy, "👋", "¡Bienvenido a NutriApp!",
            "Te mostramos en un minuto cómo funciona, pantalla por pantalla. Puedes saltar la guía cuando quieras y verla otra vez desde Perfil › Ayuda.",
            ""),
        new(0, Rutas.PestanaHoy, "📅", "Tu día",
            "Aquí ves cuánto llevas del día y cuánto te falta para tu meta.", "GuiaResumen"),
        new(0, Rutas.PestanaHoy, "🍽", "Tus comidas",
            "Cada tarjeta es una comida del día. Al tocarla ves sus opciones. Vamos a abrir tu desayuno.", "GuiaComidas"),
        new(0, Rutas.Comida, "❓", "¿Por qué?",
            "Cada opción trae su porción y sus calorías. «¿Por qué?» te explica por qué te la recomendamos: tu meta, tus alergias y tu salud.",
            "GuiaOpciones>GuiaPorque"),
        new(0, Rutas.Comida, "✔", "Elegir",
            "«Elegir» registra esa opción en tu desayuno y te regresa a Hoy. Si cambias de idea, eliges otra y la reemplaza.",
            "GuiaOpciones>GuiaElegir"),
        new(1, Rutas.PestanaRegistrar, "➕", "Registrar",
            "¿Comiste algo que no estaba en tu menú? En esta pestaña lo buscas y eliges la porción. También anotas tu peso.",
            FocoPestana),
        new(2, Rutas.PestanaAgua, "📷", "Agua",
            "Toma una foto de tu vaso, taza o botella y se suma un vaso a tu día. Aquí también activas recordatorios.",
            FocoPestana),
        new(3, Rutas.PestanaProgreso, "📊", "Progreso",
            "Cómo te fue en la semana: tus proteínas, carbohidratos y grasas, y cómo cambia tu peso.", FocoPestana),
        new(4, Rutas.PestanaPerfil, "👤", "Perfil",
            "Tus datos y tu meta del día. Aquí activas los recordatorios de tus comidas y está «Ayuda», que explica cada pantalla.",
            FocoPestana),
        new(0, Rutas.PestanaHoy, "✅", "¡Listo!",
            "Empieza eligiendo tu desayuno. Si te pierdes, entra a Perfil › Ayuda.", ""),
    ];

    private readonly IAlmacenSeguro _almacen;
    private readonly SesionUsuario _sesion;
    private readonly INavegacion _navegacion;
    private bool _activa;
    private int _indice;

    public GuiaViewModel(IAlmacenSeguro almacen, SesionUsuario sesion, INavegacion navegacion)
    {
        _almacen = almacen;
        _sesion = sesion;
        _navegacion = navegacion;
        SiguienteComando = new ComandoAsync(SiguienteAsync);
        SaltarComando = new ComandoAsync(TerminarAsync);
        VerOtraVezComando = new ComandoAsync(VerOtraVezAsync);
    }

    /// <summary>Si la capa de la guía se ve.</summary>
    public bool Activa { get => _activa; private set => SetProperty(ref _activa, value); }

    public int Indice
    {
        get => _indice;
        private set
        {
            if (!SetProperty(ref _indice, value))
                return;
            OnPropertyChanged(nameof(Paso));
            OnPropertyChanged(nameof(Pestana));
            OnPropertyChanged(nameof(Icono));
            OnPropertyChanged(nameof(Titulo));
            OnPropertyChanged(nameof(Texto));
            OnPropertyChanged(nameof(Foco));
            OnPropertyChanged(nameof(Contador));
            OnPropertyChanged(nameof(EsUltimo));
            OnPropertyChanged(nameof(NoEsUltimo));
            OnPropertyChanged(nameof(TextoSiguiente));
        }
    }

    public PasoGuia Paso => Pasos[Indice];
    /// <summary>Columna de la flecha que apunta a la pestaña (0 = Hoy … 4 = Perfil).</summary>
    public int Pestana => Paso.Pestana;
    public string Icono => Paso.Icono;
    public string Titulo => Paso.Titulo;
    public string Texto => Paso.Texto;
    /// <summary>Qué se ilumina en este paso (ver <see cref="PasoGuia"/>).</summary>
    public string Foco => Paso.Foco;
    /// <summary>"Paso 2 de 7" (Nielsen 1: estado del sistema).</summary>
    public string Contador => $"Paso {Indice + 1} de {Pasos.Count}";
    public bool EsUltimo => Indice == Pasos.Count - 1;
    public bool NoEsUltimo => !EsUltimo;
    public string TextoSiguiente => Indice == 0 ? "Comenzar" : EsUltimo ? "Listo" : "Siguiente";

    public ICommand SiguienteComando { get; }
    public ICommand SaltarComando { get; }
    public ICommand VerOtraVezComando { get; }

    /// <summary>Hoy la llama cuando ya hay menú: la primera vez de esta persona empieza la guía.</summary>
    public async Task IniciarSiCorrespondeAsync()
    {
        if (Activa)
            return;
        var clave = Clave();
        if (clave is null || await _almacen.LeerAsync(clave) == Vista)
            return;
        Indice = 0;
        Activa = true;
    }

    /// <summary>Desde Ayuda: la guía desde el primer paso, en la pestaña Hoy.</summary>
    public async Task VerOtraVezAsync()
    {
        Indice = 0;
        Activa = true;
        await _navegacion.IrAAsync(Pasos[0].Ruta);
    }

    public async Task SiguienteAsync()
    {
        if (!Activa)
            return;
        if (EsUltimo)
        {
            await TerminarAsync();
            return;
        }
        var antes = Paso.Ruta;
        Indice++;
        var ahora = Paso.Ruta;
        if (ahora == antes)
            return;
        // Las opciones se apilan encima de Hoy: al salir de ellas primero se vuelve atrás
        if (antes == Rutas.Comida)
            await _navegacion.IrAAsync(Rutas.Atras);
        if (ahora == Rutas.Comida)
            await _navegacion.IrAAsync(Rutas.Comida, new Dictionary<string, object> { [Rutas.ParamComida] = ComidaDeEjemplo });
        else if (!(antes == Rutas.Comida && ahora == Rutas.PestanaHoy))
            await _navegacion.IrAAsync(ahora);
    }

    /// <summary>«Saltar guía» o «Listo»: se cierra y no vuelve a salir sola para esta persona.</summary>
    public async Task TerminarAsync()
    {
        Activa = false;
        var clave = Clave();
        if (clave is not null)
            await _almacen.GuardarAsync(clave, Vista);
    }

    private string? Clave() =>
        string.IsNullOrWhiteSpace(_sesion.Correo) ? null : PrefijoClave + _sesion.Correo.Trim().ToLowerInvariant();
}
