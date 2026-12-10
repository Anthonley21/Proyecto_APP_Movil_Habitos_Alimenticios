namespace NutriApp.Mobile.Core.Agua;

/// <summary>
/// ACT-19 · Avisos del celular para tomar agua. Android los programa (AlarmManager) y los muestra aunque la app esté
/// cerrada y sin internet; en Windows y en las pruebas no hay avisos.
/// </summary>
public interface IAvisosAgua
{
    /// <summary>false donde no hay avisos (Windows): la pantalla lo dice y no ofrece el interruptor.</summary>
    bool Disponible { get; }

    /// <summary>Pide el permiso de notificaciones (Android 13 o más). true si se puede avisar.</summary>
    Task<bool> PedirPermisoAsync();

    /// <summary>Programa los avisos todos los días, de <paramref name="inicio"/> a <paramref name="fin"/>.</summary>
    void Programar(TimeOnly inicio, TimeOnly fin, int intervaloMin);

    void Cancelar();
}

/// <summary>ACT-19 · Cuándo toca el próximo aviso de agua (se prueba sin teléfono).</summary>
public static class RecordatorioAgua
{
    /// <summary>Opciones del intervalo (la API acepta de 30 a 240 minutos).</summary>
    public static readonly IReadOnlyList<int> Intervalos = [30, 60, 90, 120, 180, 240];

    public static string TextoIntervalo(int minutos) => minutos switch
    {
        < 60 => $"Cada {minutos} minutos",
        60 => "Cada hora",
        _ when minutos % 60 == 0 => $"Cada {minutos / 60} horas",
        _ => $"Cada {minutos / 60} h {minutos % 60} min",
    };

    /// <summary>
    /// El próximo aviso después de <paramref name="ahora"/>: inicio, inicio + intervalo, … hasta el fin (incluido).
    /// Si hoy ya no quedan, mañana a la hora de inicio.
    /// </summary>
    public static DateTime ProximoAviso(DateTime ahora, TimeOnly inicio, TimeOnly fin, int intervaloMin)
    {
        if (intervaloMin <= 0) throw new ArgumentOutOfRangeException(nameof(intervaloMin));
        var hoy = ahora.Date;
        for (var t = hoy + inicio.ToTimeSpan(); t <= hoy + fin.ToTimeSpan(); t = t.AddMinutes(intervaloMin))
            if (t > ahora)
                return t;
        return hoy.AddDays(1) + inicio.ToTimeSpan();
    }

    /// <summary>Cuántos avisos hay al día (para el resumen).</summary>
    public static int AvisosPorDia(TimeOnly inicio, TimeOnly fin, int intervaloMin) =>
        fin <= inicio || intervaloMin <= 0 ? 0 : (int)((fin - inicio).TotalMinutes / intervaloMin) + 1;

    public const string TituloAviso = "Es hora de un vaso de agua 💧";
    public const string TextoAviso = "Toma tu vaso y regístralo con una foto en NutriApp.";
}
