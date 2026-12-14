using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Core.App;
using Microsoft.Maui.ApplicationModel;
using NutriApp.Mobile.Core.Comidas;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-21 · Recordatorios de comidas en Android, igual que los de agua (ACT-19): UNA alarma para el próximo aviso;
/// cuando suena, <see cref="ReceptorAvisoComida"/> muestra «¿Ya elegiste tu almuerzo?» y programa el siguiente.
/// La configuración vive en las preferencias del celular (funciona con la app cerrada, sin internet y tras reiniciar el
/// teléfono). Al tocar el aviso se abre la app en Hoy.
/// </summary>
public sealed class AvisosComidaAndroid : IAvisosComida
{
    private const string Canal = "recordatorios_comida";
    private const string Preferencias = "nutriapp_avisos_comida";
    private const string ExtraComida = "nutriapp_comida";
    private const int CodigoAlarma = 7101, IdAviso = 7102;

    private static Context Contexto => global::Android.App.Application.Context;

    public bool Disponible => true;

    public async Task<bool> PedirPermisoAsync()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            var estado = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
            if (estado != PermissionStatus.Granted)
                estado = await Permissions.RequestAsync<Permissions.PostNotifications>();
            if (estado != PermissionStatus.Granted)
                return false;
        }
        return NotificationManagerCompat.From(Contexto).AreNotificationsEnabled();
    }

    public ConfiguracionAvisosComida Leer()
    {
        var p = Contexto.GetSharedPreferences(Preferencias, FileCreationMode.Private)!;
        return new ConfiguracionAvisosComida(p.GetBoolean("activo", false), RecordatorioComida.Decodificar(p.GetString("horarios", null)));
    }

    public void Programar(IReadOnlyList<HorarioComida> horarios)
    {
        var p = Contexto.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.Edit()!;
        p.PutBoolean("activo", true);
        p.PutString("horarios", RecordatorioComida.Codificar(horarios));
        p.Apply();
        CrearCanal(Contexto);
        ProgramarSiguiente(Contexto);
    }

    public void Cancelar()
    {
        var p = Contexto.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.Edit()!;
        p.PutBoolean("activo", false);
        p.Apply();
        Alarmas(Contexto).Cancel(Alarma(Contexto, null));
        NotificationManagerCompat.From(Contexto).Cancel(IdAviso);
    }

    /// <summary>Programa la alarma del próximo aviso (si están encendidos).</summary>
    internal static void ProgramarSiguiente(Context ctx)
    {
        var p = ctx.GetSharedPreferences(Preferencias, FileCreationMode.Private)!;
        if (!p.GetBoolean("activo", false))
            return;
        var proximo = RecordatorioComida.ProximoAviso(DateTime.Now, RecordatorioComida.Decodificar(p.GetString("horarios", null)));
        if (proximo is not { } siguiente)
            return;   // ninguna comida marcada
        var (cuando, comida) = siguiente;
        var milisegundos = new DateTimeOffset(cuando).ToUnixTimeMilliseconds();
        // No exacta (no pide el permiso de alarmas exactas): Android puede retrasarla unos minutos para ahorrar batería
        Alarmas(ctx).SetAndAllowWhileIdle(AlarmType.RtcWakeup, milisegundos, Alarma(ctx, comida));
    }

    internal static bool Activo(Context ctx) =>
        ctx.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.GetBoolean("activo", false);

    /// <summary>Muestra «¿Ya elegiste tu almuerzo?».</summary>
    internal static void Mostrar(Context ctx, string comida)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
            ctx.CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) != Permission.Granted)
            return;
        CrearCanal(ctx);

        var abrir = ctx.PackageManager!.GetLaunchIntentForPackage(ctx.PackageName!)!;
        abrir.SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        var alTocar = PendingIntent.GetActivity(ctx, IdAviso, abrir, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var aviso = new NotificationCompat.Builder(ctx, Canal)
            .SetSmallIcon(NutriApp.Mobile.Resource.Drawable.ic_aviso_comida)
            .SetColor(unchecked((int)0xFF2E6B3C))
            .SetContentTitle(RecordatorioComida.Titulo(comida))
            .SetContentText(RecordatorioComida.Texto(comida))
            .SetPriority(NotificationCompat.PriorityDefault)
            .SetAutoCancel(true)
            .SetContentIntent(alTocar)
            .Build();
        NotificationManagerCompat.From(ctx).Notify(IdAviso, aviso);
    }

    internal static string? ComidaDe(Intent? intent) => intent?.GetStringExtra(ExtraComida);

    private static void CrearCanal(Context ctx)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;
        var canal = new NotificationChannel(Canal, "Recordatorios de comidas", NotificationImportance.Default)
        {
            Description = "Te recuerda elegir qué comer a la hora de cada comida.",
        };
        ((NotificationManager)ctx.GetSystemService(Context.NotificationService)!).CreateNotificationChannel(canal);
    }

    private static AlarmManager Alarmas(Context ctx) => (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;

    private static PendingIntent Alarma(Context ctx, string? comida)
    {
        var intent = new Intent(ctx, typeof(ReceptorAvisoComida));
        if (comida is not null)
            intent.PutExtra(ExtraComida, comida);
        return PendingIntent.GetBroadcast(ctx, CodigoAlarma, intent, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
    }
}

/// <summary>ACT-21 · Suena la alarma de una comida: muestra el aviso y programa el siguiente.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class ReceptorAvisoComida : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || !AvisosComidaAndroid.Activo(context))
            return;
        try
        {
            if (AvisosComidaAndroid.ComidaDe(intent) is { Length: > 0 } comida)
                AvisosComidaAndroid.Mostrar(context, comida);
        }
        catch (Exception ex) { global::Android.Util.Log.Warn("NutriApp", $"No se pudo mostrar el aviso de comida: {ex}"); }
        AvisosComidaAndroid.ProgramarSiguiente(context);
    }
}
