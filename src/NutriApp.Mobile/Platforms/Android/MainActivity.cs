using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using NutriApp.Mobile.Servicios;

namespace NutriApp.Mobile
{
    // ACT-16 · Arranca directo con el tema de la app (Material). Con Maui.SplashTheme, Android a veces creaba la barra de
    // pestañas (BottomNavigationView) antes de que MAUI cambiara al tema normal y la app se cerraba con
    // «This component requires that you specify a valid TextAppearance attribute». En Android 12 o más, el sistema igual
    // muestra el ícono de la app al abrirla.
    [Activity(Theme = "@style/Maui.MainTheme.NoActionBar", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        // ACT-19: al tocar el aviso de agua se abre la pestaña Agua (que abre la cámara)
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            RevisarAviso(Intent);
        }

        protected override void OnNewIntent(Intent? intent)
        {
            base.OnNewIntent(intent);
            RevisarAviso(intent);
        }

        private static void RevisarAviso(Intent? intent)
        {
            if (intent?.GetStringExtra(AvisosAguaAndroid.ExtraAbrir) != "agua")
                return;
            intent.RemoveExtra(AvisosAguaAndroid.ExtraAbrir);
            _ = AbrirAguaAsync();
        }

        /// <summary>Espera a que la app termine de abrir y, si hay sesión, va a la pestaña Agua.</summary>
        private static async Task AbrirAguaAsync()
        {
            try
            {
                for (var i = 0; i < 40; i++)   // hasta ~12 s (la sesión se revisa al abrir)
                {
                    await Task.Delay(300);
                    var shell = Microsoft.Maui.Controls.Shell.Current;
                    var ruta = shell?.CurrentState?.Location?.OriginalString ?? "";
                    if (ruta.StartsWith("//inicio", StringComparison.OrdinalIgnoreCase))
                    {
                        // ACT-19.1: la pestaña Agua ya no abre la cámara sola; desde el recordatorio sí
                        await Microsoft.Maui.ApplicationModel.MainThread.InvokeOnMainThreadAsync(async () =>
                        {
                            NutriApp.Mobile.Vistas.AguaPage.AbrirCamaraDesdeRecordatorio();
                            if (!ruta.StartsWith("//inicio/agua", StringComparison.OrdinalIgnoreCase))
                                await shell!.GoToAsync("//inicio/agua");
                        });
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo abrir la pestaña Agua desde el aviso: {ex}");
            }
        }
    }
}
