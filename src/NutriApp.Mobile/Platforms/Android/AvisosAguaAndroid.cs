using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Core.App;
using Microsoft.Maui.ApplicationModel;
using NutriApp.Mobile.Core.Agua;

namespace NutriApp.Mobile.Servicios;

/// <summary>
/// ACT-19 · Recordatorios de agua en Android. Se programa UNA alarma (AlarmManager) para el próximo aviso; cuando
/// suena, <see cref="ReceptorAvisoAgua"/> muestra la notificación y programa la siguiente. La configuración se guarda en
/// las preferencias del celular para que funcione con la app cerrada, sin internet y tras reiniciar el teléfono
/// (<see cref="ReceptorArranque"/>). Al tocar el aviso se abre la pestaña Agua (con la cámara).
/// </summary>
public sealed class AvisosAguaAndroid : IAvisosAgua
{
    internal const string Canal = "recordatorios_agua";
    internal const string ExtraAbrir = "nutriapp_abrir";
    private const string Preferencias = "nutriapp_avisos_agua";
    private const int CodigoAlarma = 7001, IdAviso = 7002;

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

    public void Programar(TimeOnly inicio, TimeOnly fin, int intervaloMin)
    {
        var p = Contexto.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.Edit()!;
        p.PutBoolean("activo", true);
        p.PutInt("inicio", (int)inicio.ToTimeSpan().TotalMinutes);
        p.PutInt("fin", (int)fin.ToTimeSpan().TotalMinutes);
        p.PutInt("intervalo", intervaloMin);
        p.Apply();
        CrearCanal(Contexto);
        ProgramarSiguiente(Contexto);
    }

    public void Cancelar()
    {
        var p = Contexto.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.Edit()!;
        p.PutBoolean("activo", false);
        p.Apply();
        Alarmas(Contexto).Cancel(Alarma(Contexto));
        NotificationManagerCompat.From(Contexto).Cancel(IdAviso);
    }

    /// <summary>Programa la alarma del próximo aviso (si los recordatorios están encendidos).</summary>
    internal static void ProgramarSiguiente(Context ctx)
    {
        var p = ctx.GetSharedPreferences(Preferencias, FileCreationMode.Private)!;
        if (!p.GetBoolean("activo", false))
            return;
        var inicio = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(p.GetInt("inicio", 8 * 60)));
        var fin = TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(p.GetInt("fin", 20 * 60)));
        var intervalo = p.GetInt("intervalo", 120);
        var cuando = RecordatorioAgua.ProximoAviso(DateTime.Now, inicio, fin, intervalo);
        var milisegundos = new DateTimeOffset(cuando).ToUnixTimeMilliseconds();
        // No exacta (no pide el permiso de alarmas exactas): Android puede retrasarla unos minutos para ahorrar batería
        Alarmas(ctx).SetAndAllowWhileIdle(AlarmType.RtcWakeup, milisegundos, Alarma(ctx));
    }

    internal static bool Activo(Context ctx) =>
        ctx.GetSharedPreferences(Preferencias, FileCreationMode.Private)!.GetBoolean("activo", false);

    /// <summary>Muestra la notificación «Es hora de un vaso de agua».</summary>
    internal static void Mostrar(Context ctx)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
            ctx.CheckSelfPermission(global::Android.Manifest.Permission.PostNotifications) != Permission.Granted)
            return;
        CrearCanal(ctx);

        var abrir = ctx.PackageManager!.GetLaunchIntentForPackage(ctx.PackageName!)!;
        abrir.SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        abrir.PutExtra(ExtraAbrir, "agua");
        var alTocar = PendingIntent.GetActivity(ctx, IdAviso, abrir, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);

        var aviso = new NotificationCompat.Builder(ctx, Canal)
            .SetSmallIcon(NutriApp.Mobile.Resource.Drawable.ic_aviso_agua)
            .SetColor(unchecked((int)0xFF2E6B3C))
            .SetContentTitle(RecordatorioAgua.TituloAviso)
            .SetContentText(RecordatorioAgua.TextoAviso)
            .SetPriority(NotificationCompat.PriorityDefault)
            .SetAutoCancel(true)
            .SetContentIntent(alTocar)
            .Build();
        NotificationManagerCompat.From(ctx).Notify(IdAviso, aviso);
    }

    private static void CrearCanal(Context ctx)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;
        var canal = new NotificationChannel(Canal, "Recordatorios de agua", NotificationImportance.Default)
        {
            Description = "Te recuerda tomar un vaso de agua en el horario que elegiste.",
        };
        ((NotificationManager)ctx.GetSystemService(Context.NotificationService)!).CreateNotificationChannel(canal);
    }

    private static AlarmManager Alarmas(Context ctx) => (AlarmManager)ctx.GetSystemService(Context.AlarmService)!;

    private static PendingIntent Alarma(Context ctx) =>
        PendingIntent.GetBroadcast(ctx, CodigoAlarma, new Intent(ctx, typeof(ReceptorAvisoAgua)),
            PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable)!;
}

/// <summary>ACT-19 · Suena la alarma: muestra el aviso y programa el siguiente.</summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class ReceptorAvisoAgua : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || !AvisosAguaAndroid.Activo(context))
            return;
        try { AvisosAguaAndroid.Mostrar(context); }
        catch (Exception ex) { global::Android.Util.Log.Warn("NutriApp", $"No se pudo mostrar el aviso de agua: {ex}"); }
        AvisosAguaAndroid.ProgramarSiguiente(context);
    }
}

/// <summary>
/// ACT-19 · Al reiniciar el teléfono las alarmas se borran: se vuelve a programar el próximo aviso de agua y, desde
/// ACT-21, también el de comidas.
/// </summary>
[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter(new[] { Intent.ActionBootCompleted })]
public sealed class ReceptorArranque : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent?.Action != Intent.ActionBootCompleted)
            return;
        AvisosAguaAndroid.ProgramarSiguiente(context);
        AvisosComidaAndroid.ProgramarSiguiente(context);   // ACT-21
    }
}
