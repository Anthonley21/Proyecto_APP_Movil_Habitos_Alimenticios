using System.Globalization;

namespace NutriApp.Mobile.Core.Comidas;

/// <summary>La hora del aviso de una comida y si está encendido.</summary>
public sealed record HorarioComida(string Comida, TimeOnly Hora, bool Activa);

/// <summary>Lo guardado en el celular: si los avisos de comidas están encendidos y la hora de cada comida.</summary>
public sealed record ConfiguracionAvisosComida(bool Activo, IReadOnlyList<HorarioComida> Horarios);

/// <summary>
/// ACT-21 · Avisos del celular para las comidas («¿Ya elegiste tu almuerzo?»). Ayudan a la constancia: en la revisión
/// el abandono de estas apps iba del 20 al 77 %. Android los programa (AlarmManager) y llegan con la app cerrada y sin
/// internet; la configuración se guarda solo en el celular. En Windows y en las pruebas no hay avisos.
/// </summary>
public interface IAvisosComida
{
    bool Disponible { get; }

    /// <summary>Pide el permiso de notificaciones (Android 13 o más). true si se puede avisar.</summary>
    Task<bool> PedirPermisoAsync();

    /// <summary>Lo que está guardado en este celular (o lo predeterminado, apagado).</summary>
    ConfiguracionAvisosComida Leer();

    /// <summary>Guarda los horarios y programa el próximo aviso.</summary>
    void Programar(IReadOnlyList<HorarioComida> horarios);

    /// <summary>Apaga los avisos (los horarios se conservan para la próxima vez).</summary>
    void Cancelar();
}

/// <summary>ACT-21 · Cuándo toca el próximo aviso de comida y qué dice (se prueba sin teléfono).</summary>
public static class RecordatorioComida
{
    public static readonly IReadOnlyList<string> Comidas = ["desayuno", "almuerzo", "merienda", "cena"];

    /// <summary>Horas propuestas: 07:30, 12:30, 16:00 y 19:00.</summary>
    public static readonly IReadOnlyList<HorarioComida> Predeterminados =
    [
        new("desayuno", new TimeOnly(7, 30), true),
        new("almuerzo", new TimeOnly(12, 30), true),
        new("merienda", new TimeOnly(16, 0), true),
        new("cena", new TimeOnly(19, 0), true),
    ];

    public static string Titulo(string comida) => $"¿Ya elegiste tu {comida}? 🍽";

    public static string Texto(string comida) => $"Abre NutriApp: tienes opciones listas para tu {comida}.";

    /// <summary>"Desayuno"</summary>
    public static string Nombre(string comida) =>
        comida.Length == 0 ? comida : char.ToUpper(comida[0], CultureInfo.CurrentCulture) + comida[1..];

    /// <summary>El próximo aviso después de <paramref name="ahora"/> (hoy o mañana); null si no hay ninguno encendido.</summary>
    public static (DateTime Cuando, string Comida)? ProximoAviso(DateTime ahora, IReadOnlyList<HorarioComida> horarios)
    {
        var activos = horarios.Where(h => h.Activa).OrderBy(h => h.Hora).ToList();
        if (activos.Count == 0)
            return null;
        foreach (var h in activos)
        {
            var cuando = ahora.Date + h.Hora.ToTimeSpan();
            if (cuando > ahora)
                return (cuando, h.Comida);
        }
        return (ahora.Date.AddDays(1) + activos[0].Hora.ToTimeSpan(), activos[0].Comida);
    }

    /// <summary>Para guardarlo en el celular: "desayuno=450:1;almuerzo=750:1;…" (minutos desde medianoche, encendido).</summary>
    public static string Codificar(IReadOnlyList<HorarioComida> horarios) =>
        string.Join(';', horarios.Select(h =>
            $"{h.Comida}={(int)h.Hora.ToTimeSpan().TotalMinutes}:{(h.Activa ? 1 : 0)}"));

    /// <summary>Lo contrario de <see cref="Codificar"/>; lo que falte o esté dañado toma el valor predeterminado.</summary>
    public static IReadOnlyList<HorarioComida> Decodificar(string? texto)
    {
        var leidos = new Dictionary<string, HorarioComida>();
        foreach (var parte in (texto ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = parte.Split('=');
            if (kv.Length != 2)
                continue;
            var valores = kv[1].Split(':');
            if (valores.Length == 2 && int.TryParse(valores[0], CultureInfo.InvariantCulture, out var min)
                && min is >= 0 and < 24 * 60)
                leidos[kv[0]] = new HorarioComida(kv[0], TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(min)), valores[1] == "1");
        }
        return Predeterminados.Select(p => leidos.GetValueOrDefault(p.Comida, p)).ToList();
    }
}
