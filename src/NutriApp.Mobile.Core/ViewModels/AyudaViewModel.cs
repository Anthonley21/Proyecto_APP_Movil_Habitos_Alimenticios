using System.Windows.Input;
using NutriApp.Mobile.Core.Mvvm;
using NutriApp.Mobile.Core.Navegacion;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>Una sección de la ayuda: se abre y se cierra al tocar su título.</summary>
public sealed class SeccionAyuda : ObservableObject
{
    private bool _abierta;

    public SeccionAyuda(string icono, string titulo, string resumen, IReadOnlyList<string> puntos)
    {
        Icono = icono;
        Titulo = titulo;
        Resumen = resumen;
        Puntos = puntos;
        AlternarComando = new Comando(() => Abierta = !Abierta);
    }

    public string Icono { get; }
    public string Titulo { get; }
    /// <summary>Una línea que se ve siempre, debajo del título.</summary>
    public string Resumen { get; }
    public IReadOnlyList<string> Puntos { get; }

    public bool Abierta
    {
        get => _abierta;
        set
        {
            if (!SetProperty(ref _abierta, value))
                return;
            OnPropertyChanged(nameof(Signo));
            OnPropertyChanged(nameof(Estado));
        }
    }

    /// <summary>"+" cerrada, "−" abierta.</summary>
    public string Signo => Abierta ? "−" : "+";
    /// <summary>Para el lector de pantalla.</summary>
    public string Estado => Abierta ? "Abierta" : "Cerrada. Toca para ver más";

    public ICommand AlternarComando { get; }
}

/// <summary>
/// ACT-20 · Ayuda (Perfil › Ayuda): cómo se usa cada pantalla, con más detalle que la guía de la primera vez, y el botón
/// para ver la guía otra vez. Los textos son fijos; no hace falta conexión.
/// </summary>
public sealed class AyudaViewModel : VistaModeloBase
{
    private readonly INavegacion _navegacion;
    private readonly GuiaViewModel _guia;

    public AyudaViewModel(INavegacion navegacion, GuiaViewModel guia)
    {
        _navegacion = navegacion;
        _guia = guia;
        VerGuiaComando = new ComandoAsync(VerGuiaAsync, alFallar: MostrarFalla);
    }

    public IReadOnlyList<SeccionAyuda> Secciones { get; } =
    [
        new("📅", "Hoy", "Tu menú del día y cuánto llevas.",
        [
            "Arriba ves lo que llevas del día, tu meta y cuánto te falta.",
            "Abajo están tus 4 comidas: desayuno, almuerzo, merienda y cena.",
            "«Sugerencia» es la primera opción que te proponemos; «✓ Elegida» es lo que ya registraste.",
            "Toca una comida para ver todas sus opciones.",
            "Desliza la pantalla hacia abajo para actualizar el menú.",
        ]),
        new("🍽", "Opciones de una comida", "Elige qué comer y entiende por qué.",
        [
            "Cada comida tiene de 3 a 5 opciones con su porción y sus calorías.",
            "La etiqueta verde te dice cómo encaja esa opción en la meta de esa comida.",
            "«¿Por qué?» explica por qué te la recomendamos: tu meta, tus alergias y tus condiciones de salud.",
            "«Elegir» la registra en tu día y te lleva de vuelta a Hoy.",
            "Si cambias de idea, toca la comida otra vez y elige otra: reemplaza a la anterior.",
            "Lo que elegiste en los últimos días aparece al final, para que varíes.",
        ]),
        new("➕", "Registrar", "Lo que comiste fuera del menú y tu peso.",
        [
            "Arriba eliges si vas a registrar una comida o tu peso.",
            "Para una comida: elige cuál (desayuno, almuerzo…), busca el alimento o plato y toca la porción.",
            "Abajo ves lo que registraste hoy; «Quitar» lo borra si te equivocaste.",
            "Para el peso: escríbelo en kilos, con coma o con punto (por ejemplo 69,5).",
        ]),
        new("📷", "Agua", "Cada foto de tu vaso suma un vaso.",
        [
            "Toca «Tomar foto» y fotografía tu vaso, taza o botella. También puedes elegir una foto de la galería.",
            "El celular revisa la foto: si encuentra un vaso, taza o botella, se suma un vaso a tu día.",
            "La foto no sale de tu celular, y la misma foto no cuenta dos veces.",
            "En «Vasos de hoy» puedes quitar uno si te equivocaste.",
            "Activa «Recordarme tomar agua» y elige desde qué hora, hasta qué hora y cada cuánto (solo en Android).",
        ]),
        new("📊", "Progreso", "Cómo te fue hoy y en la semana.",
        [
            "«Hoy» compara lo que llevas con tu meta del día.",
            "«Nutrientes» muestra tus proteínas, carbohidratos y grasas.",
            "«Esta semana» muestra cada día de la semana.",
            "Abajo está tu peso; «Anotar mi peso» te lleva a registrarlo.",
        ]),
        new("👤", "Perfil", "Tus datos, tu meta y tu cuenta.",
        [
            "Ves tu edad, estatura, peso y tu meta diaria de calorías.",
            "«Editar perfil» abre el formulario de 3 pasos: tus datos, tu actividad y objetivo, y tu salud.",
            "Si cambias tu peso, tu actividad o tus condiciones, tu menú se calcula otra vez.",
            "«Recordarme mis comidas» te avisa a la hora de cada comida; eliges cuáles y a qué hora.",
            "«Cerrar sesión» sale de tu cuenta en este celular.",
            "«Eliminar mi cuenta» borra todos tus datos y no se puede deshacer.",
        ]),
        new("❓", "Preguntas frecuentes", "Dudas comunes.",
        [
            "¿NutriApp reemplaza a mi médico? No. Da sugerencias generales; ante una enfermedad, consulta a tu médico o nutricionista.",
            "¿Por qué no me aparece un alimento? Respetamos tus alergias y tus condiciones de salud, así que algunos no se proponen.",
            "¿De dónde salen los alimentos? De la tabla de composición de alimentos para la población ecuatoriana.",
            "¿Qué pasa con mis datos? Se usan solo para tus recomendaciones y puedes borrarlos cuando quieras.",
            "¿Por qué me pide iniciar sesión otra vez? Si no marcaste «Mantener mi sesión iniciada», la sesión dura 30 minutos. Márcala la próxima vez que ingreses.",
        ]),
    ];

    public ICommand VerGuiaComando { get; }

    /// <summary>Cierra la ayuda y empieza la guía desde el primer paso, en Hoy.</summary>
    private async Task VerGuiaAsync()
    {
        await _navegacion.IrAAsync(Rutas.Atras);
        await _guia.VerOtraVezAsync();
    }
}
